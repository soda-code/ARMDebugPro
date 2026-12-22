using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public class SvdDynamicLoaderTests
{
    [Fact]
    public void LoadFromXml_ParsesPeripheralRegisterAndField()
    {
        var loader = new SvdDynamicLoader();
        string svd = Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample.svd");

        var (ok, count, error) = loader.LoadFromXml(svd);

        Assert.True(ok, error);
        Assert.Equal(1, count);
        var periph = Assert.Single(loader.LoadedPeripherals);
        Assert.Equal("TIM1", periph.Name);
        Assert.Equal(0x40010000UL, periph.BaseAddress);
        var reg = Assert.Single(periph.Registers);
        Assert.Equal("CR1", reg.Name);
        Assert.Equal("read-write", reg.Access);
        var field = Assert.Single(reg.Fields);
        Assert.Equal("CEN", field.Name);
        Assert.Equal(0, field.BitOffset);
        Assert.Equal(1, field.BitWidth);
    }

    [Fact]
    public void LoadFromXml_MissingFile_ReturnsError()
    {
        var loader = new SvdDynamicLoader();

        var (ok, count, error) = loader.LoadFromXml(Path.Combine(AppContext.BaseDirectory, "Fixtures", "missing.svd"));

        Assert.False(ok);
        Assert.Equal(0, count);
        Assert.Contains("not found", error);
    }
}
