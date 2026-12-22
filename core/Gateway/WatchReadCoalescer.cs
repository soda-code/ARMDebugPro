using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Gateway;

public sealed record WatchReadSpan(ulong Start, ulong End, WatchedSymbolItem Item);

public sealed record WatchReadBatch(ulong Start, ulong End, IReadOnlyList<WatchReadSpan> Spans);

/// <summary>
/// 将监控变量按地址排序并合并相邻区间，减少 JLINKARM_ReadMem 的 USB/主机往返次数。
/// 仅做纯地址计算，不访问探针，便于单元测试。
/// </summary>
public static class WatchReadCoalescer
{
    /// <summary>单次合并读取块的最大字节数，避免一次分配/读取过大内存块。</summary>
    public const int DefaultMaxChunkBytes = 4096;

    /// <summary>允许的最大地址间隙上限，与 symbols.coalesceGapBytes 的参数范围一致。</summary>
    public const int MaxGapBytes = 1024;

    private const int MaxAllowedChunkBytes = 1 << 20;
    private const int MemoryRegionShift = 29; // 按 512 MB 划分内存区域，避免把 SRAM 与外设寄存器合并读取

    public static int ItemExtent(WatchedSymbolItem item)
        => Math.Clamp(item.ByteSize > 0 ? item.ByteSize : MemoryValueDecoder.TotalSize(item.DataType, 4), 1, 65536);

    public static (ulong Start, ulong End) ItemRange(WatchedSymbolItem item)
    {
        ulong start = item.Address;
        ulong end = start + (uint)ItemExtent(item);

        if (item.Fields is { Count: > 0 })
        {
            foreach (var field in item.Fields)
            {
                ulong fieldStart = field.Address;
                ulong fieldEnd = fieldStart + (uint)Math.Clamp(field.ByteSize > 0 ? field.ByteSize : MemoryValueDecoder.TotalSize(field.DataType, 4), 1, 65536);
                if (fieldStart < start) start = fieldStart;
                if (fieldEnd > end) end = fieldEnd;
            }
        }

        return (start, end);
    }

    public static List<WatchReadBatch> Coalesce(
        IEnumerable<WatchReadSpan> spans,
        int gapBytes,
        int maxChunkBytes = DefaultMaxChunkBytes)
    {
        int gap = Math.Clamp(gapBytes, 0, MaxGapBytes);
        int maxLen = Math.Clamp(maxChunkBytes, 1, MaxAllowedChunkBytes);
        var ordered = spans
            .Where(s => s.End > s.Start)
            .OrderBy(s => s.Start)
            .ThenBy(s => s.End)
            .ToList();
        var batches = new List<WatchReadBatch>();

        foreach (var span in ordered)
        {
            if (batches.Count > 0)
            {
                var last = batches[^1];
                bool closeEnough = span.Start <= last.End || span.Start - last.End <= (ulong)gap;
                bool sameMemoryRegion = (span.Start >> MemoryRegionShift) == (last.Start >> MemoryRegionShift);
                ulong mergedEnd = Math.Max(last.End, span.End);
                bool withinMaxChunk = mergedEnd >= last.Start && mergedEnd - last.Start <= (ulong)maxLen;

                if (closeEnough && sameMemoryRegion && withinMaxChunk)
                {
                    var merged = last.Spans.Append(span).ToList();
                    batches[^1] = new WatchReadBatch(last.Start, mergedEnd, merged);
                    continue;
                }
            }

            batches.Add(new WatchReadBatch(span.Start, span.End, new[] { span }));
        }

        return batches;
    }
}
