using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public class JLinkLowMemoryDeviceMapTests
{
    [Theory]
    [InlineData("STM32H745XI", "Cortex-M7")]
    [InlineData("STM32H563ZI", "Cortex-M33")]
    [InlineData("STM32F103C8", "Cortex-M3")]
    [InlineData("STM32WB55RG", "Cortex-M4")]
    [InlineData("GD32E230C8", "Cortex-M23")]
    [InlineData("R7FA8D1BH", "Cortex-M85")]
    [InlineData("  stm32h745xi  ", "Cortex-M7")]
    public void KnownCortexMDevices_MapToGenericCore(string device, string expected)
    {
        Assert.Equal(expected, JLinkLowMemoryDeviceMap.TryGetGenericCoreDevice(device));
    }

    /// <summary>
    /// 回归守卫：STM32H7R7L8 等 BootFlash+XIP 器件在通用 Cortex-M7 连接下，
    /// J-Link V9.70 的 JLINKARM_ReadReg 返回 DLL 内部未初始化缓冲（脏字符串/偏移表），
    /// 必须用精确型号连接才能读到真实寄存器值，因此绝不能再加入低内存映射表。
    /// </summary>
    [Theory]
    [InlineData("STM32H7R7L8")]
    [InlineData("  stm32h7r7l8  ")]
    public void GenericCoreReadsGarbageRegisters_MustNotMapToGenericCore(string device)
    {
        Assert.Null(JLinkLowMemoryDeviceMap.TryGetGenericCoreDevice(device));
    }

    [Theory]
    [InlineData("PIC32MZ2048EFH")]
    [InlineData("UNKNOWN-CHIP")]
    [InlineData("")]
    [InlineData(null)]
    public void NonCortexOrUnknownDevices_DoNotUseGenericCore(string? device)
    {
        Assert.Null(JLinkLowMemoryDeviceMap.TryGetGenericCoreDevice(device));
    }

    [Fact]
    public void CatalogCoverage_AllCortexMDevicesHaveLowMemoryMapping()
    {
        Assert.Equal(59, JLinkLowMemoryDeviceMap.MappedDeviceCount);
    }
}
