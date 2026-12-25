namespace ArmDebugPro.Core.Services;

/// <summary>
/// 器件 → J-Link 通用 Cortex 内核名映射。
/// J-Link DLL（实测 V9.70）执行 `device = STM32H7R7L8` 这类具体型号选择时会加载庞大器件库，
/// 进程私有内存增加约 130~155 MB；普通调试/寄存器/内存/RTT 只需要通用 Cortex 内核即可工作，
/// 通用内核仅增加约 25 MB。仅在烧录/擦除需要芯片 Flash 算法时再切换回具体器件的精确型号。
/// <para>
/// <b>例外（禁止加入本表）</b>：STM32H7R7 / STM32H7Sx 等"BootFlash + XIP"器件在通用
/// <c>Cortex-M7</c> 连接下，J-Link V9.70 的 <c>JLINKARM_ReadReg</c> 不返回寄存器值，而是返回
/// DLL 内部未初始化缓冲（实测拼出 <c>updatecheck-jlink.segger.com</c>、
/// <c>usb#vid_…</c> 等字符串，或 <c>0x00012B24</c> 之类的偏移表）。
/// 必须用精确型号连接，寄存器读才是真实值（实测 SP=0x240430F8、PC=0x9005ABF8）。
/// 这些型号不得加入本表。
/// </para>
/// </summary>
public static class JLinkLowMemoryDeviceMap
{
    private const string Table = """
        STM32H743VI=Cortex-M7
        STM32H745XI=Cortex-M7
        STM32H750VB=Cortex-M7
        STM32H755ZI=Cortex-M7
        STM32H563ZI=Cortex-M33
        STM32F407VG=Cortex-M4
        STM32F429ZI=Cortex-M4
        STM32F746ZG=Cortex-M7
        STM32F103C8=Cortex-M3
        STM32F103VE=Cortex-M3
        STM32F030F4=Cortex-M0
        STM32G031K8=Cortex-M0+
        STM32G431CB=Cortex-M4
        STM32L051K8=Cortex-M0+
        STM32L476RG=Cortex-M4
        STM32L562ZE=Cortex-M33
        STM32U575ZI=Cortex-M33
        STM32WB55RG=Cortex-M4
        STM32WL55JC=Cortex-M4
        GD32E230C8=Cortex-M23
        GD32F303CC=Cortex-M4
        GD32F450ZI=Cortex-M4
        GD32F470ZG=Cortex-M4
        GD32H759IM=Cortex-M7
        nRF52811_xxAA=Cortex-M4
        nRF52832_xxAA=Cortex-M4
        nRF52840_xxAA=Cortex-M4
        nRF5340_xxAA=Cortex-M33
        nRF54L15_xxAA=Cortex-M33
        LPC1768=Cortex-M3
        LPC55S69JBD100=Cortex-M33
        LPC845M301=Cortex-M0+
        MCXA153VLH=Cortex-M33
        MCXN947VDF=Cortex-M33
        MIMXRT1011DAE5A=Cortex-M7
        MIMXRT1052DVL6B=Cortex-M7
        MIMXRT1062DVL6A=Cortex-M7
        MIMXRT1176DVMAA=Cortex-M7
        MK64FN1M0VLL12=Cortex-M4
        ATSAMD21J18A=Cortex-M0+
        ATSAMD51J19A=Cortex-M4
        ATSAME70Q21B=Cortex-M7
        ATSAMV71Q21B=Cortex-M7
        CC1352P7=Cortex-M4
        CC2652R7=Cortex-M4
        MSP432E401Y=Cortex-M4
        MSPM0G3507=Cortex-M0+
        TM4C1294NCPDT=Cortex-M4
        CY8C624ABZI=Cortex-M4
        EFM32GG11B820F2048=Cortex-M4
        EFR32BG22C224F512=Cortex-M33
        EFR32MG24B210F1536=Cortex-M33
        R7FA2E1A9=Cortex-M23
        R7FA4M1AB=Cortex-M4
        R7FA6M5BH=Cortex-M33
        R7FA8D1BH=Cortex-M85
        XMC1404-Q048=Cortex-M0
        XMC4500-F100=Cortex-M4
        XMC4700-F144=Cortex-M4
        """;

    private static readonly Dictionary<string, string> CoreByDevice = BuildMap();

    private static Dictionary<string, string> BuildMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in Table.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            map[line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }
        return map;
    }

    /// <summary>返回可用于低内存连接的通用 Cortex 内核器件名；未知或非 Cortex-M 器件返回 null。</summary>
    public static string? TryGetGenericCoreDevice(string? device)
        => !string.IsNullOrWhiteSpace(device) && CoreByDevice.TryGetValue(device.Trim(), out var core)
            ? core
            : null;

    public static int MappedDeviceCount => CoreByDevice.Count;
}
