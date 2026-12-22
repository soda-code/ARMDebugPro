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

    public static List<WatchReadBatch> Coalesce(IEnumerable<WatchReadSpan> spans, int gapBytes)
    {
        int gap = Math.Clamp(gapBytes, 0, 1024);
        var ordered = spans.OrderBy(s => s.Start).ThenBy(s => s.End).ToList();
        var batches = new List<WatchReadBatch>();

        foreach (var span in ordered)
        {
            if (batches.Count > 0 &&
                span.Start <= batches[^1].End + (uint)gap)
            {
                var last = batches[^1];
                var merged = last.Spans.Append(span).ToList();
                batches[^1] = new WatchReadBatch(last.Start, Math.Max(last.End, span.End), merged);
            }
            else
            {
                batches.Add(new WatchReadBatch(span.Start, span.End, new[] { span }));
            }
        }

        return batches;
    }
}
