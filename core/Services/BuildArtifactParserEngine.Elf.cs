using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

public sealed partial class BuildArtifactParserEngine
{
    private (ArtifactSummary, List<ArtifactSymbol>) ParseElf(string path, byte[] data, string sha)
    {
        if (data.Length < 52 || data[0] != 0x7F || data[1] != (byte)'E' || data[2] != (byte)'L' || data[3] != (byte)'F')
            throw new InvalidDataException("Invalid ELF magic header.");

        bool is64 = data[4] == 2;
        bool isLe = data[5] == 1;
        string arch = is64 ? "AArch64" : "ARM32";
        string endian = isLe ? "Little-Endian" : "Big-Endian";

        ushort ReadU16(int off) => isLe ? BitConverter.ToUInt16(data, off) : (ushort)((data[off] << 8) | data[off + 1]);
        uint ReadU32(int off) => isLe ? BitConverter.ToUInt32(data, off) : (uint)((data[off] << 24) | (data[off + 1] << 16) | (data[off + 2] << 8) | data[off + 3]);

        var segments = new List<ArtifactSegment>();
        var symbols = new List<ArtifactSymbol>();
        ulong flashBytes = 0, ramBytes = 0;
        ulong? rttAddr = null;
        string dwarfVersion = "None (Symtab Only)";
        int typeCount = 0;

        if (!is64)
        {
            uint phoff = ReadU32(28);
            uint shoff = ReadU32(32);
            ushort phentsize = ReadU16(42);
            ushort phnum = ReadU16(44);
            ushort shentsize = ReadU16(46);
            ushort shnum = ReadU16(48);
            ushort shstrndx = ReadU16(50);

            for (int i = 0; i < phnum; i++)
            {
                int off = (int)(phoff + i * phentsize);
                if (off + 32 > data.Length) break;
                uint pType = ReadU32(off);
                if (pType != 1) continue; // PT_LOAD
                uint pOffset = ReadU32(off + 4);
                uint pVaddr = ReadU32(off + 8);
                uint pPaddr = ReadU32(off + 12);
                uint pFilesz = ReadU32(off + 16);
                uint pMemsz = ReadU32(off + 20);
                uint pFlags = ReadU32(off + 24);
                var slice = (pOffset + pFilesz <= data.Length) ? data.AsSpan((int)pOffset, (int)pFilesz) : ReadOnlySpan<byte>.Empty;
                var route = RouteAddress(pPaddr);
                // Flash 占用 = 所有 PT_LOAD 的文件载入字节（含片内 + 片外 XIP）
                flashBytes += pFilesz;
                // RAM 占用 = 所有可写段的运行期内存（含片内 SRAM 与 0x7000_0000 片外 RAM 的 ZI）
                if ((pFlags & 2) != 0) ramBytes += pMemsz;
                segments.Add(new ArtifactSegment($"PT_LOAD[{i}]", pVaddr, pPaddr, pMemsz,
                    $"{((pFlags & 4) != 0 ? "R" : "")}{((pFlags & 2) != 0 ? "W" : "")}{((pFlags & 1) != 0 ? "X" : "")}",
                    ComputeCrc32(slice), route));
            }

            // Section header string table & .symtab / .debug_info detection
            if (shoff > 0 && shnum > 0 && shstrndx < shnum)
            {
                int strSecOff = (int)(shoff + shstrndx * shentsize);
                uint strTabFileOff = ReadU32(strSecOff + 16);
                uint symTabOff = 0, symTabSize = 0, symStrOff = 0;

                for (int i = 0; i < shnum; i++)
                {
                    int off = (int)(shoff + i * shentsize);
                    if (off + 40 > data.Length) break;
                    uint nameIdx = ReadU32(off);
                    uint shType = ReadU32(off + 4);
                    uint shFileOff = ReadU32(off + 16);
                    uint shSize = ReadU32(off + 20);
                    uint shLink = ReadU32(off + 24);
                    var secName = ReadCString(data, (int)(strTabFileOff + nameIdx));

                    if (secName == ".debug_info" && shFileOff + 6 <= data.Length)
                    {
                        ushort ver = ReadU16((int)shFileOff + 4);
                        dwarfVersion = $"DWARF v{ver}";
                    }
                    if (shType == 2) // SHT_SYMTAB
                    {
                        symTabOff = shFileOff;
                        symTabSize = shSize;
                        int linkOff = (int)(shoff + shLink * shentsize);
                        symStrOff = ReadU32(linkOff + 16);
                    }
                }

                if (symTabOff > 0 && symStrOff > 0)
                {
                    int count = (int)(symTabSize / 16);
                    for (int i = 0; i < count; i++)
                    {
                        int entry = (int)(symTabOff + i * 16);
                        if (entry + 16 > data.Length) break;
                        uint stName = ReadU32(entry);
                        uint stValue = ReadU32(entry + 4);
                        uint stSize = ReadU32(entry + 8);
                        byte stInfo = data[entry + 12];
                        int stType = stInfo & 0x0F;
                        // STT_NOTYPE(0) / STT_OBJECT(1) / STT_FUNC(2)：函数符号同样需要可检索（addr2line / RTT 定位）
                        if (stType != 0 && stType != 1 && stType != 2) continue;
                        var symName = ReadCString(data, (int)(symStrOff + stName));
                        // 过滤 Keil/GCC 内部临时符号（$ 开头、.l.str 等本地标签）
                        if (string.IsNullOrEmpty(symName) || symName.StartsWith("$") || symName.StartsWith(".", StringComparison.Ordinal)) continue;
                        if (symName == "_SEGGER_RTT") rttAddr = stValue;
                        if (stValue != 0)
                        {
                            symbols.Add(new ArtifactSymbol(
                                symName, "SYM",
                                stValue, (int)Math.Max(1, stSize), stType == 2 ? "code" : InferTypeBySize((int)stSize),
                                false, true, Path.GetFileName(path)));
                        }
                    }
                }
            }
        }

        // DWARF 类型树：为结构体/联合体成员展开提供类型名、成员偏移、位域与绝对地址
        try
        {
            if (DwarfDebugInfoParser.HasDebugInfo(data, is64, isLe))
            {
                var dwarf = new DwarfDebugInfoParser(data, is64, isLe).Parse();
                if (dwarf.TypeCount > 0 || dwarf.Variables.Count > 0)
                {
                    dwarfVersion = dwarf.Version;
                    typeCount = dwarf.TypeCount;
                    rttAddr = ApplyDwarfInfo(symbols, dwarf, Path.GetFileName(path)) ?? rttAddr;
                }
            }
        }
        catch
        {
            // DWARF 结构异常时退回仅 symtab 符号，不影响镜像加载
        }

        // code 类型（函数/代码标签，以及 code * 等函数指针别名）不是可监控变量，不进入变量解析结果
        symbols.RemoveAll(s => IsCodeType(s.TypeName));

        var summary = new ArtifactSummary(
            path, is64 ? "ELF64" : "ELF32", "ARM-ELF Toolchain", arch, endian, dwarfVersion,
            sha, rttAddr, symbols.Count, typeCount, flashBytes, ramBytes, false, DateTimeOffset.UtcNow, segments);
        return (summary, symbols);
    }

    // 判断是否为代码类型：code / code * / code[] 等，避免混入变量解析结果
    private static bool IsCodeType(string? typeName)
    {
        if (string.IsNullOrWhiteSpace(typeName)) return false;
        var t = typeName.Trim();
        if (!t.StartsWith("code", StringComparison.OrdinalIgnoreCase)) return false;
        if (t.Length == 4) return true;
        char c = t[4];
        return c == ' ' || c == '*' || c == '[' || c == '&';
    }

    // 把 DWARF 类型树合并进符号表：同名符号补齐类型/尺寸/成员，缺失的 DWARF 变量单独补入
    private static ulong? ApplyDwarfInfo(
        List<ArtifactSymbol> symbols, DwarfDebugInfoParser.ParseResult dwarf, string sourceFile)
    {
        ulong? rtt = null;
        var byName = new Dictionary<string, DwarfDebugInfoParser.VariableInfo>(StringComparer.Ordinal);
        foreach (var v in dwarf.Variables) byName.TryAdd(v.Name, v);

        var present = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < symbols.Count; i++)
        {
            var s = symbols[i];
            present.Add(s.Name);
            if (IsCodeType(s.TypeName)) continue;
            if (!byName.TryGetValue(s.Name, out var vi) || vi.Address == 0) continue;

            symbols[i] = s with
            {
                Address = s.Address != 0 ? s.Address : vi.Address,
                Size = vi.ByteSize > 0 ? vi.ByteSize : s.Size,
                TypeName = string.IsNullOrEmpty(vi.TypeName) ? s.TypeName : vi.TypeName,
                IsComposite = vi.IsComposite,
                Children = vi.Fields.Count > 0 ? vi.Fields : null
            };
            if (s.Name == "_SEGGER_RTT") rtt = vi.Address;
        }

        foreach (var v in byName.Values)
        {
            if (v.Address == 0 || present.Contains(v.Name)) continue;
            symbols.Add(new ArtifactSymbol(
                v.Name, "DWARF", v.Address, v.ByteSize > 0 ? v.ByteSize : 4, v.TypeName,
                v.IsComposite, true, sourceFile, v.Fields.Count > 0 ? v.Fields : null));
            if (v.Name == "_SEGGER_RTT") rtt = v.Address;
        }
        return rtt;
    }
}
