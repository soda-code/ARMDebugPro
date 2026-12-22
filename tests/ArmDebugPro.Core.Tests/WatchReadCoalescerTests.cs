using ArmDebugPro.Core.Gateway;

namespace ArmDebugPro.Core.Tests;

public class WatchReadCoalescerTests
{
    private static WatchedSymbolItem Item(string path, ulong address, int size = 4, IReadOnlyList<WatchedSymbolField>? fields = null)
        => new(path, address, "SYM", "u32", size, 0, 0, "#000000", false, Fields: fields);

    [Fact]
    public void Coalesce_MergesAdjacentVariablesWithinGap()
    {
        var spans = new[]
        {
            new WatchReadSpan(0x20000000, 0x20000004, Item("a", 0x20000000)),
            new WatchReadSpan(0x20000004, 0x20000008, Item("b", 0x20000004)),
            new WatchReadSpan(0x20000020, 0x20000024, Item("c", 0x20000020)),
            new WatchReadSpan(0x20000100, 0x20000104, Item("d", 0x20000100))
        };

        var batches = WatchReadCoalescer.Coalesce(spans, 64);

        Assert.Equal(2, batches.Count);
        Assert.Equal(0x20000000UL, batches[0].Start);
        Assert.Equal(0x20000024UL, batches[0].End);
        Assert.Equal(3, batches[0].Spans.Count);
        Assert.Single(batches[1].Spans);
    }

    [Fact]
    public void Coalesce_DoesNotMergeBeyondGap()
    {
        var spans = new[]
        {
            new WatchReadSpan(0x20000000, 0x20000004, Item("a", 0x20000000)),
            new WatchReadSpan(0x20000010, 0x20000014, Item("b", 0x20000010))
        };

        var batches = WatchReadCoalescer.Coalesce(spans, 4);

        Assert.Equal(2, batches.Count);
    }

    [Fact]
    public void ItemRange_ExpandsToCoverStructFields()
    {
        var fields = new[]
        {
            new WatchedSymbolField("big_tail", 0x20000010, "u32", "+0x10", ByteSize: 4)
        };
        var item = Item("motor", 0x20000000, 4, fields);

        var (start, end) = WatchReadCoalescer.ItemRange(item);

        Assert.Equal(0x20000000UL, start);
        Assert.Equal(0x20000014UL, end);
    }

    [Fact]
    public void ItemRange_ClampsInvalidSizes()
    {
        var item = Item("odd", 0x20000000, 0);
        var (start, end) = WatchReadCoalescer.ItemRange(item);

        Assert.Equal(0x20000000UL, start);
        Assert.True(end > start);
    }
}
