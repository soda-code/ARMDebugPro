using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

public sealed partial class BuildArtifactParserEngine
{
    private const int CopyBufferSize = 64 * 1024;
    private const uint MaxStringTableBytes = 16 * 1024 * 1024;

    private (ArtifactSummary, List<ArtifactSymbol>) ParseElf(string path, string sha)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            CopyBufferSize, FileOptions.RandomAccess);
        long fileLen = fs.Length;
        if (fileLen < 52) throw new InvalidDataException("Invalid ELF magic header.");

        var header = new byte[64];
        int headerRead = (int)Math.Min(header.Length, fileLen);
        ReadAtExact(fs, 0, header.AsSpan(0, headerRead));
        if (header[0] != 0x7F || header[1] != (byte)'E' || header[2] != (byte)'L' || header[3] != (byte)'F')
            throw new InvalidDataException("Invalid ELF magic header.");

        bool is64 = header[4] == 2;
        bool isLe = header[5] == 1;
        string arch = is64 ? "AArch64" : "ARM32";
        string endian = isLe ? "Little-Endian" : "Big-Endian";

        var segments = new List<ArtifactSegment>();
        var symbols = new List<ArtifactSymbol>();
        ulong flashBytes = 0, ramBytes = 0;
        ulong? rttAddr = null;
        string dwarfVersion = "None (Symtab Only)";
        int typeCount = 0;

        string dwarfMode = _params.Get("symbols.dwarfParseMode", "FullDwarf");
        bool parseDwarf = !string.Equals(dwarfMode, "SymtabOnly", StringComparison.OrdinalIgnoreCase);

        if (!is64)
        {
            uint phoff = ReadU32(header, 28, isLe);
            uint shoff = ReadU32(header, 32, isLe);
            ushort phentsize = ReadU16(header, 42, isLe);
            ushort phnum = ReadU16(header, 44, isLe);
            ushort shentsize = ReadU16(header, 46, isLe);
            ushort shnum = ReadU16(header, 48, isLe);
            ushort shstrndx = ReadU16(header, 50, isLe);

            var ph = new byte[32];
            for (int i = 0; i < phnum; i++)
            {
                long off = (long)phoff + (long)i * phentsize;
                if (phentsize < 32 || off < 0 || off > fileLen || fileLen - off < 32) break;
                ReadAtExact(fs, off, ph);
                uint pType = ReadU32(ph, 0, isLe);
                if (pType != 1) continue; // PT_LOAD
                uint pOffset = ReadU32(ph, 4, isLe);
                uint pVaddr = ReadU32(ph, 8, isLe);
                uint pPaddr = ReadU32(ph, 12, isLe);
                uint pFilesz = ReadU32(ph, 16, isLe);
                uint pMemsz = ReadU32(ph, 20, isLe);
                uint pFlags = ReadU32(ph, 24, isLe);
                uint crc = 0;
                if (pFilesz > 0 && pOffset <= fileLen && pFilesz <= fileLen - pOffset)
                    crc = ComputeRangeCrc32(fs, pOffset, pFilesz);
                var route = RouteAddress(pPaddr);
                // Flash 占用 = 所有 PT_LOAD 的文件载入字节（含片内 + 片外 XIP）
                flashBytes += pFilesz;
                // RAM 占用 = 所有可写段的运行期内存（含片内 SRAM 与 0x7000_0000 片外 RAM 的 ZI）
                if ((pFlags & 2) != 0) ramBytes += pMemsz;
                segments.Add(new ArtifactSegment($"PT_LOAD[{i}]", pVaddr, pPaddr, pMemsz,
                    $"{((pFlags & 4) != 0 ? "R" : "")}{((pFlags & 2) != 0 ? "W" : "")}{((pFlags & 1) != 0 ? "X" : "")}",
                    crc, route));
            }

            // Section header string table & .symtab / .debug_info detection
            if (shoff > 0 && shnum > 0 && shstrndx < shnum && shentsize >= 40)
            {
                long strSecOff = (long)shoff + (long)shstrndx * shentsize;
                uint shstrFileOff = 0, shstrSize = 0;
                if (strSecOff >= 0 && strSecOff <= fileLen && fileLen - strSecOff >= 40)
                {
                    var sh = new byte[40];
                    ReadAtExact(fs, strSecOff, sh);
                    shstrFileOff = ReadU32(sh, 16, isLe);
                    shstrSize = ReadU32(sh, 20, isLe);
                }
                byte[] shstr = shstrSize > 0 && shstrSize <= MaxStringTableBytes
                    && shstrFileOff <= fileLen && shstrSize <= fileLen - shstrFileOff
                    ? ReadBlock(fs, shstrFileOff, (int)shstrSize)
                    : Array.Empty<byte>();

                uint symTabOff = 0, symTabSize = 0, symStrOff = 0, symStrSize = 0;
                var shdr = new byte[40];
                var verBuf = new byte[2];
                for (int i = 0; i < shnum; i++)
                {
                    long off = (long)shoff + (long)i * shentsize;
                    if (off < 0 || off > fileLen || fileLen - off < 40) break;
                    ReadAtExact(fs, off, shdr);
                    uint nameIdx = ReadU32(shdr, 0, isLe);
                    uint shType = ReadU32(shdr, 4, isLe);
                    uint shFileOff = ReadU32(shdr, 16, isLe);
                    uint shSize = ReadU32(shdr, 20, isLe);
                    uint shLink = ReadU32(shdr, 24, isLe);
                    string secName = nameIdx <= int.MaxValue ? ReadCString(shstr, (int)nameIdx) : string.Empty;

                    if (parseDwarf && secName == ".debug_info" && shFileOff <= fileLen && fileLen - shFileOff >= 6)
                    {
                        ReadAtExact(fs, (long)shFileOff + 4, verBuf);
                        dwarfVersion = $"DWARF v{ReadU16(verBuf, 0, isLe)}";
                    }
                    if (shType == 2) // SHT_SYMTAB
                    {
                        symTabOff = shFileOff;
                        symTabSize = shSize;
                        long linkOff = (long)shoff + (long)shLink * shentsize;
                        if (linkOff >= 0 && linkOff <= fileLen && fileLen - linkOff >= 40)
                        {
                            ReadAtExact(fs, linkOff, shdr);
                            symStrOff = ReadU32(shdr, 16, isLe);
                            symStrSize = ReadU32(shdr, 20, isLe);
                        }
                    }
                }

                if (symTabOff > 0 && symStrOff > 0
                    && symTabSize >= 16 && symTabSize <= int.MaxValue
                    && symStrSize > 0 && symStrSize <= int.MaxValue
                    && symTabOff <= fileLen && symTabSize <= fileLen - symTabOff
                    && symStrOff <= fileLen && symStrSize <= fileLen - symStrOff)
                {
                    var symTab = ReadBlock(fs, symTabOff, (int)symTabSize);
                    var strTab = ReadBlock(fs, symStrOff, (int)symStrSize);
                    int count = (int)(symTabSize / 16);
                    for (int i = 0; i < count; i++)
                    {
                        int entry = i * 16;
                        uint stName = ReadU32(symTab, entry, isLe);
                        uint stValue = ReadU32(symTab, entry + 4, isLe);
                        uint stSize = ReadU32(symTab, entry + 8, isLe);
                        byte stInfo = symTab[entry + 12];
                        int stType = stInfo & 0x0F;
                        // STT_NOTYPE(0) / STT_OBJECT(1) / STT_FUNC(2)：函数符号同样需要可检索（addr2line / RTT 定位）
                        if (stType != 0 && stType != 1 && stType != 2) continue;
                        if (stName > int.MaxValue) continue;
                        var symName = ReadCString(strTab, (int)stName);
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

        // DWARF 类型树：仅按需读取调试节；SymtabOnly 模式完全跳过 .debug_* 解析
        try
        {
            if (parseDwarf && DwarfDebugInfoParser.HasDebugInfo(path, is64, isLe))
            {
                var dwarf = new DwarfDebugInfoParser(path, is64, isLe).Parse();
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

    private static void ReadAtExact(FileStream fs, long offset, Span<byte> buffer)
    {
        if (offset < 0 || offset > fs.Length || buffer.Length > fs.Length - offset)
            throw new EndOfStreamException();
        fs.Position = offset;
        fs.ReadExactly(buffer);
    }

    private static byte[] ReadBlock(FileStream fs, long offset, int size)
    {
        var buffer = new byte[size];
        ReadAtExact(fs, offset, buffer);
        return buffer;
    }

    private static uint ComputeRangeCrc32(FileStream fs, long offset, uint length)
    {
        uint crc = 0xFFFFFFFFu;
        var buffer = new byte[(int)Math.Min(CopyBufferSize, Math.Max(1, length))];
        fs.Position = offset;
        long remaining = length;
        while (remaining > 0)
        {
            int want = (int)Math.Min(buffer.Length, remaining);
            int read = fs.Read(buffer, 0, want);
            if (read <= 0) break;
            crc = UpdateCrc32(crc, buffer.AsSpan(0, read));
            remaining -= read;
        }
        return ~crc;
    }

    private static ushort ReadU16(ReadOnlySpan<byte> d, int off, bool le)
    {
        if (off < 0 || off + 2 > d.Length) return 0;
        return le ? BinaryPrimitives.ReadUInt16LittleEndian(d[off..]) : BinaryPrimitives.ReadUInt16BigEndian(d[off..]);
    }

    private static uint ReadU32(ReadOnlySpan<byte> d, int off, bool le)
    {
        if (off < 0 || off + 4 > d.Length) return 0;
        return le ? BinaryPrimitives.ReadUInt32LittleEndian(d[off..]) : BinaryPrimitives.ReadUInt32BigEndian(d[off..]);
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
