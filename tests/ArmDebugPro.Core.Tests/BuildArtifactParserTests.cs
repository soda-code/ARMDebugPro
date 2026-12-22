using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public class BuildArtifactParserTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public void IntelHex_LoadsSegment()
    {
        using var engine = new BuildArtifactParserEngine(new ParameterStore());

        var (ok, summary, errorCode, message) = engine.LoadArtifact(Fixture("sample.hex"));

        Assert.True(ok, message ?? errorCode);
        Assert.NotNull(summary);
        Assert.Equal("IHEX", summary!.Format);
        Assert.Contains(summary.Segments, s => s.Lma == 0x08000000UL && s.Size == 4);
        Assert.Equal(4UL, summary.FlashUsedBytes);
    }

    [Fact]
    public void MalformedElf_ReturnsParseError()
    {
        using var engine = new BuildArtifactParserEngine(new ParameterStore());

        var (ok, summary, errorCode, message) = engine.LoadArtifact(Fixture("malformed_trunc.elf"));

        Assert.False(ok);
        Assert.Null(summary);
        Assert.False(string.IsNullOrWhiteSpace(errorCode));
        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public void MissingArtifact_ReturnsInvalidElfFile()
    {
        using var engine = new BuildArtifactParserEngine(new ParameterStore());

        var (ok, summary, errorCode, _) = engine.LoadArtifact(Fixture("not_exists.elf"));

        Assert.False(ok);
        Assert.Null(summary);
        Assert.Equal(ArmDebugPro.Core.Models.ErrorCodes.InvalidElfFile, errorCode);
    }
}
