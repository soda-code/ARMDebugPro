using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

public sealed partial class BuildArtifactParserEngine
{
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
}
