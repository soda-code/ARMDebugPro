using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public class MemoryValueDecoderTests
{
    [Theory]
    [InlineData("u8", new byte[] { 0xFE }, 254d)]
    [InlineData("u16", new byte[] { 0x34, 0x12 }, 0x1234)]
    [InlineData("u32", new byte[] { 0x78, 0x56, 0x34, 0x12 }, 0x12345678)]
    [InlineData("i32", new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, -1d)]
    public void Decode_ScalarIntegers(string type, byte[] data, double expected)
    {
        var value = MemoryValueDecoder.Decode(data, 0, type);

        Assert.True(value.Valid);
        Assert.Equal(expected, value.Value);
    }

    [Fact]
    public void Decode_BitFieldExtractsRequestedBits()
    {
        var value = MemoryValueDecoder.Decode(new byte[] { 0b1010_1100 }, 0, "u8", bitOffset: 2, bitWidth: 3);

        Assert.True(value.Valid);
        Assert.Equal(3d, value.Value); // 0b011
        Assert.Equal("3", value.Display);
    }

    [Fact]
    public void Decode_OutOfRangeReturnsError()
    {
        var value = MemoryValueDecoder.Decode(Array.Empty<byte>(), 0, "u32");

        Assert.False(value.Valid);
        Assert.Equal("out_of_range", value.Error);
        Assert.Equal("--", value.Display);
    }

    [Theory]
    [InlineData("u16[4]", 4, 8)]
    [InlineData("u8[12]", 12, 12)]
    [InlineData("u32", 1, 4)]
    public void ArrayLengthAndTotalSize(string type, int expectedLen, int expectedSize)
    {
        Assert.Equal(expectedLen, MemoryValueDecoder.ArrayLength(type));
        Assert.Equal(expectedSize, MemoryValueDecoder.TotalSize(type));
    }

    [Theory]
    [InlineData("bit[3:1]", 1, 3)]
    [InlineData("bit[0:0]", 0, 1)]
    public void ParseBitField(string type, int expectedOffset, int expectedWidth)
    {
        Assert.Equal((expectedOffset, expectedWidth), MemoryValueDecoder.ParseBitField(type));
    }
}
