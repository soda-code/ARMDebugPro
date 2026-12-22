using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

public sealed partial class BuildArtifactParserEngine
{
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
}
