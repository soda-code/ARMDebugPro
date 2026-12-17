using System.Security.Cryptography;
using System.Text;
using ArmDebugPro.Core.Models;

namespace ArmDebugPro.Core.Services;

/// <summary>CMSIS Flash 算法入口点（相对 RAM 载入地址换算后的绝对地址）。</summary>
public sealed record FlashAlgoEntryPoint(string Name, ulong Address)
{
    public string AddressHex => $"0x{Address:X8}";
}

/// <summary>已解析并（可选）载入目标 RAM 的 CMSIS .FLM 下载算法。</summary>
public sealed record LoadedFlashAlgorithm(
    string FilePath,
    string FileName,
    long FileSizeBytes,
    string Sha256,
    string DeviceName,
    int DeviceType,
    string DeviceTypeName,
    ulong BaseAddress,
    ulong DeviceSizeBytes,
    ulong PageSizeBytes,
    uint BlankValue,
    uint ProgramTimeoutMs,
    uint EraseTimeoutMs,
    ulong RamStart,
    int ImageSizeBytes,
    bool LoadedToTarget,
    string LoadMessage,
    IReadOnlyList<FlashAlgoEntryPoint> EntryPoints)
{
    /// <summary>J-Flash 风格的容量标签：64k / 32M。</summary>
    public string SizeLabel => FormatSize(DeviceSizeBytes);

    /// <summary>J-Flash 风格的地址区间：08000000H - 0800FFFFH。</summary>
    public string AddressRange =>
        DeviceSizeBytes > 0
            ? $"{BaseAddress:X8}H - {(BaseAddress + DeviceSizeBytes - 1):X8}H"
            : $"{BaseAddress:X8}H - ?";

    public static string FormatSize(ulong bytes)
    {
        if (bytes == 0) return "0";
        if (bytes % (1024UL * 1024) == 0) return $"{bytes / (1024UL * 1024)}M";
        if (bytes % 1024UL == 0 && bytes < 1024UL * 1024) return $"{bytes / 1024}k";
        return $"{bytes / 1024.0:0.#}k";
    }
}

/// <summary>
/// 解析 CMSIS-Pack 的 Flash 下载算法（*.FLM 本质是 ELF32），提取 FlashDevice 描述符、
/// 代码/数据段镜像与 Init/EraseSector/ProgramPage 等入口点；探针在线时可把算法镜像
/// 真实写入目标 SRAM。所有信息都来自文件本身，不做任何猜测或兜底。
/// </summary>
public sealed class FlashAlgorithmLoader
{
    private const uint ShtProgBits = 1;
    private const uint ShfAlloc = 0x2;
    private const ushort ShnUndef = 0;

    private static readonly string[] EntryNames =
    {
        "Init", "UnInit", "EraseChip", "EraseSector", "ProgramPage", "Verify"
    };

    private readonly List<LoadedFlashAlgorithm> _algorithms = new();

    /// <summary>已加载的下载算法列表，按地址升序（与 J-Flash 的 Programming Algorithm 表一致）。</summary>
    public IReadOnlyList<LoadedFlashAlgorithm> Algorithms =>
        _algorithms.OrderBy(a => a.BaseAddress).ToArray();

    public string? LastError { get; private set; }

    public bool Remove(int index)
    {
        var ordered = Algorithms;
        if (index < 0 || index >= ordered.Count) return false;
        return _algorithms.Remove(ordered[index]);
    }

    public void Clear() => _algorithms.Clear();

    public (bool Ok, string? ErrorCode, string Message, LoadedFlashAlgorithm? Algo) Load(
        string flmPath, bool loadToTarget, JLinkBusArbiter arbiter, ParameterStore parameters)
    {
        LastError = null;

        if (string.IsNullOrWhiteSpace(flmPath))
            return Fail(ErrorCodes.InvalidFlmAlgo, "未指定下载算法文件路径");

        if (!File.Exists(flmPath))
            return Fail(ErrorCodes.InvalidFlmAlgo, $"下载算法文件不存在：{flmPath}");

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(flmPath);
        }
        catch (Exception ex)
        {
            return Fail(ErrorCodes.InvalidFlmAlgo, $"读取下载算法失败：{ex.Message}");
        }

        if (bytes.Length < 0x34 || bytes[0] != 0x7F || bytes[1] != (byte)'E' || bytes[2] != (byte)'L' || bytes[3] != (byte)'F')
            return Fail(ErrorCodes.InvalidFlmAlgo, "文件不是 ELF 格式，无法作为 CMSIS 下载算法使用");

        if (bytes[4] != 1)
            return Fail(ErrorCodes.InvalidFlmAlgo, "仅支持 ELF32 格式的 .FLM（该文件为 ELF64）");

        if (bytes[5] != 1)
            return Fail(ErrorCodes.InvalidFlmAlgo, "仅支持小端序 .FLM 算法文件");

        try
        {
            ElfInfo info = ParseElf(bytes);
            if (info.FlashDeviceBytes is null)
                return Fail(ErrorCodes.InvalidFlmAlgo, "ELF 中找不到 .FlashDevice 段，不是可用的 Flash 下载算法");

            var fd = ParseFlashDevice(info.FlashDeviceBytes);

            if (fd.DeviceSize == 0 || fd.PageSize == 0)
                return Fail(ErrorCodes.InvalidFlmAlgo, "FlashDevice 描述符非法：器件容量或页大小为 0");

            ulong ramStart = ReadRamStart(parameters);

            // 算法镜像整体搬到 ramStart，入口点按镜像内偏移换算为运行期绝对地址
            var entries = info.Symbols
                .Where(s => EntryNames.Contains(s.Name, StringComparer.Ordinal) && s.SectionIndex != ShnUndef)
                .Select(s => new FlashAlgoEntryPoint(s.Name, ramStart + ((ulong)s.Value - info.ImageStart)))
                .ToArray();

            if (entries.Length == 0)
                return Fail(ErrorCodes.InvalidFlmAlgo, "算法未提供 Init / EraseSector / ProgramPage 等入口符号");

            int imageSize = info.Image.Length;

            if (imageSize == 0)
                return Fail(ErrorCodes.InvalidFlmAlgo, "算法代码/数据段为空，无法载入");

            bool loaded = false;
            string loadMsg = "未载入目标（探针未连接）";

            if (loadToTarget)
            {
                if (arbiter.Backend.State is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
                    return Fail(ErrorCodes.TargetDisconnected, "探针未连接：可以先解析算法，连接后再载入目标 SRAM");

                var (ok, err) = arbiter.Backend.WriteMemory(ramStart, info.Image, 0);
                if (!ok)
                    return Fail(ErrorCodes.InvalidFlmAlgo, $"算法镜像写入目标 SRAM 0x{ramStart:X8} 失败：{err}");

                var (rbOk, rbData, rbErr) = arbiter.Backend.ReadMemory(ramStart, Math.Min(imageSize, 256), 0);
                if (!rbOk)
                    return Fail(ErrorCodes.InvalidFlmAlgo, $"算法镜像回读校验失败：{rbErr}");

                for (int i = 0; i < rbData.Length; i++)
                {
                    if (rbData[i] != info.Image[i])
                        return Fail(ErrorCodes.InvalidFlmAlgo, $"算法镜像回读不一致（偏移 0x{i:X}）");
                }

                loaded = true;
                loadMsg = $"已写入目标 SRAM 0x{ramStart:X8}（{imageSize} B，回读校验通过）";
            }

            var algo = new LoadedFlashAlgorithm(
                FilePath: Path.GetFullPath(flmPath),
                FileName: Path.GetFileName(flmPath),
                FileSizeBytes: bytes.Length,
                Sha256: Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
                DeviceName: fd.DeviceName,
                DeviceType: fd.DeviceType,
                DeviceTypeName: DeviceTypeName(fd.DeviceType),
                BaseAddress: fd.DeviceAddress,
                DeviceSizeBytes: fd.DeviceSize,
                PageSizeBytes: fd.PageSize,
                BlankValue: fd.BlankValue,
                ProgramTimeoutMs: fd.ProgramTimeout,
                EraseTimeoutMs: fd.EraseTimeout,
                RamStart: ramStart,
                ImageSizeBytes: imageSize,
                LoadedToTarget: loaded,
                LoadMessage: loadMsg,
                EntryPoints: entries);

            // 同一文件或同一地址区间视为替换，避免表里出现重复条目
            _algorithms.RemoveAll(a =>
                string.Equals(a.FilePath, algo.FilePath, StringComparison.OrdinalIgnoreCase) ||
                (a.BaseAddress == algo.BaseAddress && a.DeviceSizeBytes == algo.DeviceSizeBytes));

            _algorithms.Add(algo);
            return (true, null, loaded ? $"✓ 已加载 {algo.DeviceName} 下载算法并写入目标 RAM" : $"✓ 已解析 {algo.DeviceName} 下载算法", algo);
        }
        catch (Exception ex)
        {
            return Fail(ErrorCodes.InvalidFlmAlgo, $"解析下载算法失败：{ex.Message}");
        }
    }

    private (bool, string?, string, LoadedFlashAlgorithm?) Fail(string code, string message)
    {
        LastError = message;
        return (false, code, message, null);
    }

    private static ulong ReadRamStart(ParameterStore parameters)
    {
        var raw = parameters.Get("flash.external.algoRamStart", "0x20000000");
        var hex = raw.Replace("0x", "", StringComparison.OrdinalIgnoreCase).Replace("_", "");
        return ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var v) ? v : 0x20000000UL;
    }

    private sealed record ElfSection(string Name, uint Type, uint Flags, uint Address, uint Offset, uint Size, uint Link, uint EntSize);

    private sealed record ElfSymbol(string Name, uint Value, ushort SectionIndex);

    private sealed class ElfInfo
    {
        public byte[]? FlashDeviceBytes { get; set; }
        public List<ElfSymbol> Symbols { get; } = new();
        public byte[] Image { get; set; } = Array.Empty<byte>();
        public ulong ImageStart { get; set; }
    }

    private static ElfInfo ParseElf(byte[] b)
    {
        uint U32(int off) => BitConverter.ToUInt32(b, off);
        ushort U16(int off) => BitConverter.ToUInt16(b, off);

        uint shoff = U32(0x20);
        ushort shentsize = U16(0x2E);
        ushort shnum = U16(0x30);
        ushort shstrndx = U16(0x32);

        if (shoff == 0 || shnum == 0 || shentsize < 40)
            throw new InvalidDataException("缺少节头表（不是可加载的 ELF）");

        var sections = new List<ElfSection>();
        for (int i = 0; i < shnum; i++)
        {
            int o = (int)shoff + i * shentsize;
            sections.Add(new ElfSection(
                Name: "",
                Type: U32(o + 4),
                Flags: U32(o + 8),
                Address: U32(o + 12),
                Offset: U32(o + 16),
                Size: U32(o + 20),
                Link: U32(o + 24),
                EntSize: U32(o + 36)));
        }

        if (shstrndx < sections.Count)
        {
            var strSec = sections[shstrndx];
            string ReadName(uint nameOff)
            {
                int start = (int)strSec.Offset + (int)nameOff;
                int end = start;
                while (end < b.Length && b[end] != 0) end++;
                return Encoding.ASCII.GetString(b, start, end - start);
            }
            for (int i = 0; i < sections.Count; i++)
            {
                int o = (int)shoff + i * shentsize;
                sections[i] = sections[i] with { Name = ReadName(U32(o)) };
            }
        }

        var info = new ElfInfo();

        var fdSec = sections.FirstOrDefault(s => s.Name is ".FlashDevice" or "FlashDevice");
        if (fdSec is not null && fdSec.Size > 0 && fdSec.Offset + fdSec.Size <= b.Length)
            info.FlashDeviceBytes = b.Skip((int)fdSec.Offset).Take((int)fdSec.Size).ToArray();

        // 代码/数据镜像：所有可分配 PROGBITS 段按 sh_addr 相对排布
        var alloc = sections
            .Where(s => (s.Flags & ShfAlloc) != 0 && s.Type == ShtProgBits && s.Size > 0 && s.Offset + s.Size <= b.Length)
            .OrderBy(s => s.Address)
            .ToList();

        if (alloc.Count > 0)
        {
            ulong start = alloc.Min(s => (ulong)s.Address);
            ulong end = alloc.Max(s => (ulong)s.Address + s.Size);
            info.ImageStart = start;
            var image = new byte[end - start];
            foreach (var s in alloc)
            {
                Buffer.BlockCopy(b, (int)s.Offset, image, (int)(s.Address - start), (int)s.Size);
            }
            info.Image = image;
        }

        var symtab = sections.FirstOrDefault(s => s.Name == ".symtab" || s.Type == 2);
        if (symtab is not null && symtab.Link < sections.Count && symtab.EntSize >= 16)
        {
            var strtab = sections[(int)symtab.Link];
            string SymName(uint nameOff)
            {
                int start = (int)strtab.Offset + (int)nameOff;
                if (start < 0 || start >= b.Length) return "";
                int end = start;
                while (end < b.Length && b[end] != 0) end++;
                return Encoding.ASCII.GetString(b, start, end - start);
            }

            int count = (int)(symtab.Size / symtab.EntSize);
            for (int i = 0; i < count; i++)
            {
                int o = (int)symtab.Offset + i * (int)symtab.EntSize;
                uint nameOff = U32(o);
                uint value = U32(o + 4);
                ushort shndx = U16(o + 14);
                var name = SymName(nameOff);
                if (string.IsNullOrEmpty(name)) continue;
                info.Symbols.Add(new ElfSymbol(name, value, shndx));
            }
        }

        return info;
    }

    private sealed record FlashDeviceInfo(
        string DeviceName, int DeviceType, ulong DeviceAddress, ulong DeviceSize,
        ulong PageSize, uint BlankValue, uint ProgramTimeout, uint EraseTimeout);

    /// <summary>按 CMSIS FlashOS.h 的 FlashDevice 布局解析描述符。</summary>
    private static FlashDeviceInfo ParseFlashDevice(byte[] d)
    {
        if (d.Length < 0x2 + 128 + 2 + 4 * 5 + 8)
            throw new InvalidDataException("FlashDevice 结构长度不足");

        int pos = 2; // vers (u16)
        int nameEnd = pos;
        while (nameEnd < pos + 128 && d[nameEnd] != 0) nameEnd++;
        var name = Encoding.ASCII.GetString(d, pos, nameEnd - pos);
        pos += 128;

        int devType = BitConverter.ToUInt16(d, pos); pos += 2;
        uint devAddr = BitConverter.ToUInt32(d, pos); pos += 4;
        uint devSize = BitConverter.ToUInt32(d, pos); pos += 4;
        uint pageSize = BitConverter.ToUInt32(d, pos); pos += 4;
        pos += 4; // Res
        byte blank = d[pos]; pos += 1;
        pos += 3; // 对齐填充（FlashOS.h 中 valEmpty 为 u8 后接 4 字节对齐）
        uint toProg = BitConverter.ToUInt32(d, pos); pos += 4;
        uint toErase = BitConverter.ToUInt32(d, pos);

        return new FlashDeviceInfo(
            name, devType, devAddr, devSize, pageSize, blank, toProg, toErase);
    }

    private static string DeviceTypeName(int t) => t switch
    {
        1 => "On-chip Flash",
        2 => "Ext. Flash 8-bit",
        3 => "Ext. Flash 16-bit",
        4 => "Ext. Flash 32-bit",
        5 => "Ext. Flash SPI",
        _ => $"Unknown ({t})"
    };
}
