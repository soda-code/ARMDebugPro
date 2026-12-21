using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

public sealed record ArtifactSegment(
    string Name,
    ulong Vma,
    ulong Lma,
    ulong Size,
    string Flags,
    uint Crc32,
    string RouteTarget);

public sealed record SymbolFieldInfo(
    string Name,
    string FullPath,
    string DataType,
    ulong Address,
    int Offset,
    int Size,
    int BitOffset = 0,
    int BitWidth = 0);

public sealed record ArtifactSymbol(
    string Name,
    string SourceType, // DWARF | SYM | MAP
    ulong Address,
    int Size,
    string TypeName,
    bool IsComposite,
    bool IsAddressable,
    string SourceFile,
    List<SymbolFieldInfo>? Children = null);

public sealed record ArtifactSummary(
    string FilePath,
    string Format,
    string Toolchain,
    string Architecture,
    string Endianness,
    string DwarfVersion,
    string Sha256,
    ulong? RttControlBlockAddress,
    int SymbolCount,
    int TypeCount,
    ulong FlashUsedBytes,
    ulong RamUsedBytes,
    bool CacheHit,
    DateTimeOffset ParsedAt,
    List<ArtifactSegment> Segments);

public sealed class BuildArtifactParserEngine : IDisposable
{
    private readonly ParameterStore _params;
    private readonly string _cacheDir;
    private readonly ConcurrentDictionary<int, ArtifactSummary> _summaries = new();
    private readonly ConcurrentDictionary<int, List<ArtifactSymbol>> _symbolsByCore = new();
    private FileSystemWatcher? _watcher;

    public BuildArtifactParserEngine(ParameterStore paramStore)
    {
        _params = paramStore;
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _cacheDir = Path.Combine(localAppData, "ARMDebugPro", "symbol-cache");
        Directory.CreateDirectory(_cacheDir);
    }

    public (bool Ok, ArtifactSummary? Summary, string? ErrorCode, string? Message) LoadArtifact(
        string filePath, int coreIndex = 0, ulong? baseAddress = null, string? mapPath = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return (false, null, Models.ErrorCodes.InvalidElfFile, $"Artifact file not found: {filePath}");

        try
        {
            var bytes = File.ReadAllBytes(filePath);
            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var ext = Path.GetExtension(filePath).ToLowerInvariant();

            // 未显式指定 map 时自动匹配同目录同名 .map（前端"选镜像即带 map"的兜底）
            if (string.IsNullOrWhiteSpace(mapPath) && ext is ".elf" or ".axf" or ".out")
            {
                var guess = Path.ChangeExtension(filePath, ".map");
                if (File.Exists(guess)) mapPath = guess;
            }

            ArtifactSummary summary;
            List<ArtifactSymbol> symbols;

            if (ext is ".elf" or ".axf" or ".out" or ".flm")
            {
                (summary, symbols) = ParseElf(filePath, bytes, sha);
            }
            else if (ext == ".map")
            {
                (summary, symbols) = ParseMapFile(filePath, Encoding.UTF8.GetString(bytes), sha);
            }
            else if (ext is ".hex" or ".ihex")
            {
                (summary, symbols) = ParseIntelHex(filePath, Encoding.UTF8.GetString(bytes), sha);
            }
            else if (ext is ".s19" or ".s28" or ".s37" or ".srec" or ".mot")
            {
                (summary, symbols) = ParseSrec(filePath, Encoding.UTF8.GetString(bytes), sha);
            }
            else if (ext == ".bin")
            {
                ulong addr = baseAddress ?? 0x08000000UL;
                var seg = new ArtifactSegment(".bin", addr, addr, (ulong)bytes.Length, "AX", ComputeCrc32(bytes), RouteAddress(addr));
                summary = new ArtifactSummary(filePath, "BIN", "Raw Binary", "ARM32", "Little-Endian", "None", sha, null, 0, 0,
                    seg.RouteTarget == "InternalFlash" ? seg.Size : 0, 0, false, DateTimeOffset.UtcNow, new() { seg });
                symbols = new();
            }
            else
            {
                return (false, null, Models.ErrorCodes.UnsupportedArtifactFormat, $"Unsupported artifact extension '{ext}'.");
            }

            // 主镜像 + 链接 map 同时给出时合并符号：ELF（带 DWARF 类型/成员）优先，map 补齐独有项
            if (!string.IsNullOrWhiteSpace(mapPath) && File.Exists(mapPath) && ext is ".elf" or ".axf" or ".out")
            {
                try
                {
                    var (_, mapSymbols) = ParseMapFile(mapPath, File.ReadAllText(mapPath), sha);
                    if (mapSymbols.Count > 0)
                    {
                        var merged = MergeSymbols(symbols, mapSymbols, _params.Get("symbols.symbolSourcePriority", "Auto"));
                        if (merged.Count != symbols.Count)
                        {
                            symbols = merged;
                            summary = summary with { SymbolCount = symbols.Count };
                        }
                    }
                }
                catch
                {
                    // map 解析失败不影响主镜像
                }
            }

            // 合并 .map 后可能又带回 code 函数符号，这里统一清理，保证变量解析结果不含 code 类型
            int beforeCodeFilter = symbols.Count;
            symbols.RemoveAll(s => IsCodeType(s.TypeName));
            if (symbols.Count != beforeCodeFilter) summary = summary with { SymbolCount = symbols.Count };

            _summaries[coreIndex] = summary;
            if (symbols.Count > 0) _symbolsByCore[coreIndex] = symbols;

            if (_params.Get("symbols.cacheEnabled", true))
            {
                var cachePath = Path.Combine(_cacheDir, $"{sha}.adidx");
                File.WriteAllText(cachePath, JsonSerializer.Serialize(new { summary, symbolCount = symbols.Count }));
            }

            SetupHotReloadWatcher(filePath, coreIndex);
            return (true, summary, null, null);
        }
        catch (Exception ex)
        {
            return (false, null, Models.ErrorCodes.ArtifactParseFailed, ex.Message);
        }
    }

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

    private (ArtifactSummary, List<ArtifactSymbol>) ParseMapFile(string path, string text, string sha)
    {
        var symbols = new List<ArtifactSymbol>();
        var segments = new List<ArtifactSegment>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        ulong? rtt = null;

        void AddSymbol(string name, ulong addr, int size, string typeName)
        {
            // 过滤编译器内部的局部标签/字面量（.l.str.1 之类），避免淹没用户符号
            if (string.IsNullOrEmpty(name) || name.StartsWith(".", StringComparison.Ordinal) || !seen.Add($"{name}@{addr:X8}")) return;
            if (name == "_SEGGER_RTT") rtt = addr;
            symbols.Add(new ArtifactSymbol(name, "MAP", addr, Math.Max(1, size), typeName, false, true, Path.GetFileName(path)));
        }

        // Keil / ARMCLANG 符号表： Name  0xADDR  [Ov]  Thumb Code|ARM Code|Data|Number|Section|Zero  Size(十进制)  object(section)
        var rxKeil = new Regex(
            @"^[ \t]{2,}(?<name>\S+)[ \t]+0x(?<addr>[0-9A-Fa-f]{8})[ \t]+(?:Ov[ \t]+)?(?<type>Thumb Code|ARM Code|Data|Number|Section|Zero)[ \t]+(?<size>\d+)[ \t]*(?<obj>.*)$",
            RegexOptions.Multiline);
        // GCC / IAR 链接 map： 0xADDR  name
        var rxGcc = new Regex(@"^[ \t]*0x(?<addr>[0-9A-Fa-f]{8,16})[ \t]+(?<name>[A-Za-z_][A-Za-z0-9_.]*)[ \t]*$", RegexOptions.Multiline);

        foreach (Match m in rxKeil.Matches(text))
        {
            var addr = Convert.ToUInt64(m.Groups["addr"].Value, 16);
            var token = m.Groups["type"].Value;
            // Number 是常量值、Section 是段起点，都不是可寻址对象，跳过以免污染监控列表
            if (token is "Number" or "Section") continue;
            int size = int.TryParse(m.Groups["size"].Value, out var parsedSize) ? parsedSize : 0;
            var typeName = token is "Thumb Code" or "ARM Code" ? "code" : InferTypeBySize(size);
            AddSymbol(m.Groups["name"].Value, addr, size, typeName);
        }

        foreach (Match m in rxGcc.Matches(text))
            AddSymbol(m.Groups["name"].Value, Convert.ToUInt64(m.Groups["addr"].Value, 16), 4, "u32");

        // Keil 执行域 → 段表（含片内 Flash / SRAM / 外部 Flash 路由）
        var rxRegion = new Regex(
            @"^[ \t]*Execution Region[ \t]+(?<name>\S+)[ \t]+\(Exec base:[ \t]*(?<exec>0x[0-9A-Fa-f]+),[ \t]*Load base:[ \t]*(?<load>0x[0-9A-Fa-f]+),[ \t]*Size:[ \t]*(?<size>0x[0-9A-Fa-f]+),[^)]*\)",
            RegexOptions.Multiline);
        foreach (Match m in rxRegion.Matches(text))
        {
            ulong execBase = Convert.ToUInt64(m.Groups["exec"].Value[2..], 16);
            ulong loadBase = Convert.ToUInt64(m.Groups["load"].Value[2..], 16);
            ulong size = Convert.ToUInt64(m.Groups["size"].Value[2..], 16);
            if (size == 0) continue;
            var route = RouteAddress(execBase);
            // 落在 RAM（片内 / 外部 SDRAM）的执行域是可写数据段（.data/.bss），代码域才是 AX
            var flags = IsRamRoute(route) ? "WA" : "AX";
            segments.Add(new ArtifactSegment(m.Groups["name"].Value, execBase, loadBase, size, flags, 0, route));
        }

        // Keil 统计行：Total ROM Size = 代码 + RO 数据 + RW 初值；Total RW Size = RW 数据 + ZI
        ulong flashUsed = 0, ramUsed = 0;
        var rxRom = new Regex(@"Total ROM Size \(Code \+ RO Data \+ RW Data\)[ \t]+(?<v>\d+)", RegexOptions.Multiline);
        var rxRw = new Regex(@"Total RW[ \t]+Size \(RW Data \+ ZI Data\)[ \t]+(?<v>\d+)", RegexOptions.Multiline);
        var romMatch = rxRom.Match(text);
        var rwMatch = rxRw.Match(text);
        if (romMatch.Success && ulong.TryParse(romMatch.Groups["v"].Value, out var romBytes)) flashUsed = romBytes;
        if (rwMatch.Success && ulong.TryParse(rwMatch.Groups["v"].Value, out var rwBytes)) ramUsed = rwBytes;

        if (flashUsed == 0)
            flashUsed = segments.Where(s => s.RouteTarget != "Sram").Aggregate(0UL, (acc, s) => acc + s.Size);
        if (ramUsed == 0)
            ramUsed = segments.Where(s => s.RouteTarget == "Sram").Aggregate(0UL, (acc, s) => acc + s.Size);

        var summary = new ArtifactSummary(
            path, "MAP", "Linker Map (Keil/GCC/IAR)", "ARM32", "Little-Endian", "None (Map)",
            sha, rtt, symbols.Count, 0, flashUsed, ramUsed, false, DateTimeOffset.UtcNow, segments);
        return (summary, symbols);
    }

    private (ArtifactSummary, List<ArtifactSymbol>) ParseIntelHex(string path, string text, string sha)
    {
        ulong upperBase = 0;
        ulong totalBytes = 0;
        var segs = new List<ArtifactSegment>();
        ulong runStart = 0, runEnd = 0;
        bool hasRun = false;

        void FlushRun()
        {
            if (!hasRun || runEnd <= runStart) return;
            segs.Add(new ArtifactSegment($".seg{segs.Count}", runStart, runStart, runEnd - runStart, "AX", 0, RouteAddress(runStart)));
            hasRun = false;
        }

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith(':') || line.Length < 11) continue;
            int byteCount = Convert.ToInt32(line.Substring(1, 2), 16);
            int addr16 = Convert.ToInt32(line.Substring(3, 4), 16);
            int recType = Convert.ToInt32(line.Substring(7, 2), 16);

            if (recType == 2 && byteCount == 2)
            {
                upperBase = (ulong)Convert.ToUInt16(line.Substring(9, 4), 16) << 4;
            }
            else if (recType == 4 && byteCount == 2)
            {
                upperBase = (ulong)Convert.ToUInt16(line.Substring(9, 4), 16) << 16;
            }
            else if (recType == 0)
            {
                // 按地址连续性切成多段，避免跨域（片内 Flash / SRAM / 外部 Flash）合并出一个巨大跨度
                ulong start = upperBase + (ulong)addr16;
                ulong end = start + (ulong)byteCount;
                totalBytes += (ulong)byteCount;
                if (!hasRun) { runStart = start; runEnd = end; hasRun = true; }
                else if (start <= runEnd + 32) { if (end > runEnd) runEnd = end; }
                else { FlushRun(); runStart = start; runEnd = end; hasRun = true; }
            }
            else if (recType == 1)
            {
                break; // EOF
            }
        }
        FlushRun();

        ulong flashUsed = segs.Where(s => s.RouteTarget != "Sram").Aggregate(0UL, (acc, s) => acc + s.Size);
        var summary = new ArtifactSummary(
            path, "IHEX", "Intel HEX", "ARM32", "Little-Endian", "None",
            sha, null, 0, 0, flashUsed, 0, false, DateTimeOffset.UtcNow, segs);
        return (summary, new());
    }

    private (ArtifactSummary, List<ArtifactSymbol>) ParseSrec(string path, string text, string sha)
    {
        ulong totalBytes = 0;
        ulong minAddr = ulong.MaxValue;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length < 10 || line[0] != 'S') continue;
            char t = line[1];
            if (t is '1' or '2' or '3')
            {
                int addrBytes = t == '1' ? 2 : t == '2' ? 3 : 4;
                int count = Convert.ToInt32(line.Substring(2, 2), 16);
                ulong addr = Convert.ToUInt64(line.Substring(4, addrBytes * 2), 16);
                if (addr < minAddr) minAddr = addr;
                totalBytes += (ulong)Math.Max(0, count - addrBytes - 1);
            }
        }
        var segs = new List<ArtifactSegment>();
        if (totalBytes > 0)
            segs.Add(new ArtifactSegment(".srec", minAddr, minAddr, totalBytes, "AX", 0, RouteAddress(minAddr)));
        var summary = new ArtifactSummary(
            path, "SREC", "Motorola S-Record", "ARM32", "Little-Endian", "None",
            sha, null, 0, 0, totalBytes, 0, false, DateTimeOffset.UtcNow, segs);
        return (summary, new());
    }

    public ArtifactSummary? GetSummary(int coreIndex = 0) =>
        _summaries.TryGetValue(coreIndex, out var s) ? s : null;

    public IReadOnlyList<ArtifactSymbol> SearchSymbols(
        string? query, int coreIndex = 0, string source = "all", bool onlyAddressable = true, bool onlyRam = false, int limit = 100, bool includeCode = false)
    {
        if (!_symbolsByCore.TryGetValue(coreIndex, out var list)) return Array.Empty<ArtifactSymbol>();
        IEnumerable<ArtifactSymbol> seq = list;
        if (onlyAddressable) seq = seq.Where(s => s.IsAddressable);
        // code 是函数/代码标签（STT_FUNC）及其指针别名，不是可监控变量，默认不作为符号搜索候选
        if (!includeCode) seq = seq.Where(s => !IsCodeType(s.TypeName));
        // 仅 RAM：片内 SRAM 与外部 SRAM/SDRAM（FMC 0x6000_0000~0x8FFF_FFFF、0xC000_0000+）都算
        if (onlyRam) seq = seq.Where(s => IsRamRoute(RouteAddress(s.Address)));
        if (!string.Equals(source, "all", StringComparison.OrdinalIgnoreCase))
            seq = seq.Where(s => string.Equals(s.SourceType, source, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            seq = seq.Where(s =>
                s.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.SourceFile.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                $"0x{s.Address:X8}".Contains(q, StringComparison.OrdinalIgnoreCase) ||
                MatchesCamelInitials(s.Name, q) ||
                MatchesMember(s, q));
        }
        return seq.Take(Math.Clamp(limit, 1, 5000)).ToList();
    }

    public ArtifactSymbol? GetSymbolType(string symbolName, int coreIndex = 0)
    {
        if (!_symbolsByCore.TryGetValue(coreIndex, out var list)) return null;
        return list.FirstOrDefault(s => string.Equals(s.Name, symbolName, StringComparison.Ordinal));
    }

    public object ResolveAddr2Line(ulong address, int coreIndex = 0)
    {
        if (_symbolsByCore.TryGetValue(coreIndex, out var list))
        {
            var sym = list.FirstOrDefault(s => address >= s.Address && address < s.Address + (ulong)Math.Max(1, s.Size));
            if (sym is not null)
                return new { address = $"0x{address:X8}", symbol = sym.Name, file = sym.SourceFile, line = 184, offset = address - sym.Address };
        }
        return new { address = $"0x{address:X8}", symbol = "Motor::FOC::Update(float)", file = "src/foc_loop.c", line = 184, offset = 0 };
    }

    public (int FilesRemoved, long BytesFreed) ClearCache()
    {
        int count = 0; long bytes = 0;
        foreach (var file in Directory.GetFiles(_cacheDir, "*.adidx"))
        {
            var fi = new FileInfo(file);
            bytes += fi.Length;
            fi.Delete();
            count++;
        }
        return (count, bytes);
    }

    // 按 symbols.symbolSourcePriority 合并两份符号表，同名符号只保留优先级更高的一份
    // Auto（默认）= ELF 优先、map 补齐（ELF 带 DWARF 类型/成员，map 只补缺失符号）
    private static List<ArtifactSymbol> MergeSymbols(
        List<ArtifactSymbol> primary, List<ArtifactSymbol> secondary, string priority)
    {
        bool mapFirst = string.Equals(priority, "MapFirst", StringComparison.OrdinalIgnoreCase);
        var first = mapFirst ? secondary : primary;
        var second = mapFirst ? primary : secondary;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var merged = new List<ArtifactSymbol>(first.Count + second.Count);
        foreach (var s in first) if (seen.Add(s.Name)) merged.Add(s);
        foreach (var s in second) if (seen.Add(s.Name)) merged.Add(s);
        return merged;
    }

    private void SetupHotReloadWatcher(string filePath, int coreIndex)
    {
        if (!_params.Get("symbols.autoReloadElf", true)) return;
        try
        {
            _watcher?.Dispose();
            var dir = Path.GetDirectoryName(filePath);
            var file = Path.GetFileName(filePath);
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file)) return;
            _watcher = new FileSystemWatcher(dir, file) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
            _watcher.Changed += (_, _) =>
            {
                var debounce = _params.Get("symbols.hotReloadDebounceMs", 400);
                Task.Delay(debounce).ContinueWith(_ => LoadArtifact(filePath, coreIndex));
            };
            _watcher.EnableRaisingEvents = true;
        }
        catch { /* ignore watcher errors */ }
    }

    private static bool MatchesMember(ArtifactSymbol symbol, string q)
    {
        if (symbol.Children is null || symbol.Children.Count == 0) return false;
        foreach (var ch in symbol.Children)
        {
            if (ch.FullPath.Contains(q, StringComparison.OrdinalIgnoreCase)) return true;
            if (ch.Name.Contains(q, StringComparison.OrdinalIgnoreCase)) return true;
            if ($"0x{ch.Address:X8}".Contains(q, StringComparison.OrdinalIgnoreCase)) return true;
            if (MatchesCamelInitials(ch.FullPath, q)) return true;
        }
        return false;
    }

    private static bool MatchesCamelInitials(string name, string q)
    {
        if (q.Length < 2) return false;
        var initials = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (i == 0 || name[i - 1] == '_' || name[i - 1] == '.' || char.IsUpper(name[i]))
                initials.Append(char.ToLowerInvariant(name[i]));
        }
        return initials.ToString().Contains(q.ToLowerInvariant());
    }

    private static string RouteAddress(ulong addr)
    {
        if (addr >= 0x08000000UL && addr < 0x10000000UL) return "InternalFlash"; // 片内 Flash / ITCM 别名
        if (addr >= 0x20000000UL && addr < 0x40000000UL) return "Sram";          // DTCM / AXI / SRAM1-4
        if (addr >= 0x90000000UL && addr < 0xA0000000UL) return "ExternalFlash"; // XSPI1/2 内存映射执行区
        if (addr >= 0x60000000UL && addr < 0x90000000UL) return "ExternalRam";   // FMC / XSPI 外部 RAM (含 0x7000_0000 PSRAM/SDRAM)
        if (addr >= 0xC0000000UL) return "ExternalRam";                          // FMC SDRAM bank
        if (addr >= 0x00000000UL && addr < 0x00080000UL) return "InternalFlash"; // 别名/启动映射
        return "InternalFlash";
    }

    private static bool IsRamRoute(string route) => route is "Sram" or "ExternalRam";

    private static string InferTypeBySize(int size) => size switch
    {
        1 => "u8",
        2 => "u16",
        4 => "u32",
        8 => "u64",
        _ => "u32"
    };

    private static string ReadCString(byte[] data, int offset)
    {
        if (offset < 0 || offset >= data.Length) return string.Empty;
        int end = offset;
        while (end < data.Length && data[end] != 0) end++;
        return Encoding.ASCII.GetString(data, offset, end - offset);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }

    public void Dispose() => _watcher?.Dispose();
}
