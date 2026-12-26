using System.Collections.Concurrent;
using System.Runtime;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

public sealed partial class BuildArtifactParserEngine : IBuildArtifactParser, IDisposable
{
    private readonly ParameterStore _params;
    private readonly string _cacheDir;
    private readonly ConcurrentDictionary<int, ArtifactSummary> _summaries = new();
    private readonly ConcurrentDictionary<int, List<ArtifactSymbol>> _symbolsByCore = new();
    // 代码符号（STT_FUNC，TypeName="code"）单独建索引：变量监控列表必须剔除函数，
    // 但按地址反查指令依赖它们，否则只能在数据符号里猜，结果全是噪声。
    private readonly ConcurrentDictionary<int, List<ArtifactSymbol>> _codeSymbolsByCore = new();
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
            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            long fileSize = new FileInfo(filePath).Length;
            // 流式计算 SHA-256，不再为哈希把整个镜像一次性读入 LOH
            var sha = ComputeFileSha256(filePath);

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
                (summary, symbols) = ParseElf(filePath, sha);
            }
            else if (ext == ".map")
            {
                (summary, symbols) = ParseMapFile(filePath, File.ReadAllText(filePath, Encoding.UTF8), sha);
            }
            else if (ext is ".hex" or ".ihex")
            {
                (summary, symbols) = ParseIntelHex(filePath, File.ReadAllText(filePath, Encoding.UTF8), sha);
            }
            else if (ext is ".s19" or ".s28" or ".s37" or ".srec" or ".mot")
            {
                (summary, symbols) = ParseSrec(filePath, File.ReadAllText(filePath, Encoding.UTF8), sha);
            }
            else if (ext == ".bin")
            {
                ulong addr = baseAddress ?? 0x08000000UL;
                var seg = new ArtifactSegment(".bin", addr, addr, (ulong)fileSize, "AX", ComputeFileCrc32(filePath), RouteAddress(addr));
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

            // 合并 .map 后可能又带回 code 函数符号，这里统一清理，保证变量解析结果不含 code 类型。
            // 但地址反查（addr2line）必须依赖函数符号及其 st_size，故先留存独立索引再剔除。
            int beforeCodeFilter = symbols.Count;
            var codeSymbols = symbols.Where(s => IsCodeType(s.TypeName)).ToList();
            if (codeSymbols.Count > 0) _codeSymbolsByCore[coreIndex] = codeSymbols;
            else _codeSymbolsByCore.TryRemove(coreIndex, out _);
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
            CompactLargeObjectHeapAfterLargeParse(fileSize);
            return (true, summary, null, null);
        }
        catch (Exception ex)
        {
            return (false, null, Models.ErrorCodes.ArtifactParseFailed, ex.Message);
        }
    }

    public ArtifactSummary? GetSummary(int coreIndex = 0) =>
        _summaries.TryGetValue(coreIndex, out var s) ? s : null;

    public IReadOnlyList<ArtifactSymbol> SearchSymbols(
        string? query, int coreIndex = 0, string source = "all", bool onlyAddressable = true, bool onlyRam = false, int limit = 100, bool includeCode = false)
    {
        // 函数符号（TypeName="code"）在加载时被单独存放在 _codeSymbolsByCore，
        // 只有显式 includeCode 时才并入候选，否则变量搜索会被成百上千个函数名淹没。
        _symbolsByCore.TryGetValue(coreIndex, out var list);
        IEnumerable<ArtifactSymbol> seq =
            list is null ? Enumerable.Empty<ArtifactSymbol>() : list;
        if (includeCode && _codeSymbolsByCore.TryGetValue(coreIndex, out var codeList))
            seq = seq.Concat(codeList);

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
        // 只有地址真正落在符号 [Address, Address+Size) 区间内才算命中。
        // 旧实现在匹配失败时返回写死的 Motor::FOC::Update(float) / foc_loop.c:184，
        // 会把相距数百 KB 的任意未知地址都伪装成同一个函数，排查时会严重误导。
        //
        // 函数符号在加载时被 IsCodeType 过滤掉（不参与变量搜索），因此必须先查独立的
        // 代码符号索引，否则指令地址永远无法解析，只能在数据符号里猜出噪声。
        if (_codeSymbolsByCore.TryGetValue(coreIndex, out var codeList))
        {
            var fn = FindContainingSymbol(codeList, address);
            if (fn is not null) return DescribeAddr(address, fn);
        }

        if (_symbolsByCore.TryGetValue(coreIndex, out var list))
        {
            var sym = FindContainingSymbol(list, address);
            if (sym is not null) return DescribeAddr(address, sym);
        }

        return new
        {
            address = $"0x{address:X8}",
            found = false,
            symbol = (string?)null,
            typeName = (string?)null,
            file = (string?)null,
            line = (int?)null,
            offset = (long?)null,
            size = (int?)null
        };
    }

    // 取覆盖该地址且范围最窄（起始地址最大）的符号，用于处理结构体与其成员的区间嵌套
    private static ArtifactSymbol? FindContainingSymbol(List<ArtifactSymbol> symbols, ulong address)
    {
        ArtifactSymbol? hit = null;
        foreach (var s in symbols)
        {
            if (s.Size <= 0) continue;
            ulong start = SymbolStart(s);
            if (address < start || address >= start + (ulong)s.Size) continue;
            if (hit is null || start > SymbolStart(hit)) hit = s;
        }
        return hit;
    }

    // Thumb 函数符号的 st_value 带 bit0（例如 0x90008E59 实际入口是 0x90008E58）。
    // 不掩掉会导致函数首字节无法命中，且偏移恒多 1；数据符号不能掩，byte 变量可以落在奇地址。
    private static ulong SymbolStart(ArtifactSymbol s)
        => IsCodeType(s.TypeName) ? s.Address & ~1UL : s.Address;

    // ArtifactSymbol 不携带 DWARF 行号表，line 只能返回 null；
    // 旧实现固定填 184，会把任意符号都显示成「第 184 行」。
    private static object DescribeAddr(ulong address, ArtifactSymbol s) => new
    {
        address = $"0x{address:X8}",
        found = true,
        symbol = s.Name,
        typeName = s.TypeName,
        file = IsSourceFilePath(s.SourceFile) ? s.SourceFile : null,
        line = (int?)null,
        offset = (long)(address - SymbolStart(s)),
        size = s.Size
    };

    // 符号表里的 SourceFile 常见值是产物名（如 STM32H7R7.axf）而非源码路径，不能冒充源文件返回
    private static bool IsSourceFilePath(string? path)
        => !string.IsNullOrWhiteSpace(path)
           && (path!.EndsWith(".c", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".h", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".cpp", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".cc", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".s", StringComparison.OrdinalIgnoreCase));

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

    private static string ComputeFileSha256(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.SequentialScan);
        return Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
    }

    private static uint ComputeFileCrc32(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.SequentialScan);
        uint crc = 0xFFFFFFFFu;
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
            crc = UpdateCrc32(crc, buffer.AsSpan(0, read));
        return ~crc;
    }

    private static uint UpdateCrc32(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var b in bytes)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return crc;
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> bytes) => ~UpdateCrc32(0xFFFFFFFFu, bytes);

    /// <summary>大镜像解析完成后释放临时 LOH 对象并压缩大对象堆，避免峰值内存长期滞留。</summary>
    private static void CompactLargeObjectHeapAfterLargeParse(long fileSize)
    {
        if (fileSize <= 8 * 1024 * 1024) return;
        try
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
        catch { /* 压缩失败不影响解析结果 */ }
    }

    public void Dispose() => _watcher?.Dispose();
}
