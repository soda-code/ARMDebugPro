using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ArmDebugPro.Core.Services;

public enum ProbeLifecycleState
{
    Disconnected,
    Connecting,
    ConnectedRunning,
    ConnectedHalted,
    ConnectedFault,
    Reconnecting
}

public sealed record ProbeInfo(string SerialNumber, string Model, string DllVersion);

public sealed record CoreStatus(int CoreIndex, string Name, string State, uint Pc, uint Sp, uint Lr);

/// <summary>ARM Cortex-M 内核寄存器：Index 为 J-Link 的寄存器编号（0-15=R0-R15, 16=xPSR, 17=MSP, 18=PSP）。</summary>
public sealed record CoreRegister(int Index, string Name, string Group, uint Value);

public interface IProbeBackend
{
    ProbeLifecycleState State { get; }
    double SwdLoadPct { get; }
    int MeasuredWatchHz { get; }
    int MeasuredRttHz { get; }
    string LoadedDllVersion { get; }
    string LoadedDllPath { get; }

    IReadOnlyList<ProbeInfo> EnumerateProbes();
    (bool Ok, string Message) ValidateDllDirectory(string dllDir);
    (bool Ok, string Message) Connect(string device, string iface, int speedKhz, bool resetUnderConnect);
    void Disconnect();
    bool PollConnection();
    (bool Ok, string Message) CoreControl(string action, int coreIndex = 0, bool syncAllCores = false);
    (bool Ok, byte[] Data, string? Error) ReadMemory(ulong address, int length, int coreIndex = 0);
    (bool Ok, string? Error) WriteMemory(ulong address, byte[] data, int coreIndex = 0);
    IReadOnlyList<CoreStatus> GetCoreStatuses();
    (bool Ok, IReadOnlyList<CoreRegister> Registers, string? Error) GetCoreRegisters(int coreIndex = 0);
    /// <summary>写单个 ARM 内核寄存器（R0-R15 / xPSR / MSP / PSP），要求目标已 Halt。</summary>
    (bool Ok, string? Error) WriteCoreRegister(int registerIndex, uint value, int coreIndex = 0);
    /// <summary>调用 J-Link 原生文件下载（自动擦除并编程，支持 .hex/.bin 等；address 仅 .bin 使用）。</summary>
    (bool Ok, string? Error) DownloadFile(string filePath, uint address = 0);
    /// <summary>调用 J-Link 原片擦除（仅片内 Flash）。</summary>
    (bool Ok, string? Error) EraseChip();
}

/// <summary>
/// 真实 J-Link 探针后端：所有内存读写、内核控制都通过 JLinkARM.dll 完成。
/// 无 DLL / 无探针 / 探针被拔出时一律进入 Disconnected 状态并返回读取错误，
/// 不生成任何本地伪数据（旧版 MockProbeBackend 已移除）。
/// </summary>
public sealed class JLinkProbeBackend : IProbeBackend, IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void OpenFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void CloseFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint GetSnFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ExecCommandFn(IntPtr pIn, IntPtr pOut, int bufferSize);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int TifSelectFn(int tif);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SetSpeedFn(uint speedKhz);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ConnectFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int IsConnectedFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int IsHaltedFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void NoArgFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ReadMemFn(uint address, uint numBytes, IntPtr buffer);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int WriteMemFn(uint address, uint numBytes, IntPtr buffer);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint ReadRegFn(int registerIndex);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void WriteRegFn(int registerIndex, uint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetNumDevicesFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int DownloadFileFn(IntPtr filePath, uint address);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EraseChipFn();

    private readonly object _sync = new();
    private readonly ParameterStore _params;
    private readonly Stopwatch _rateClock = Stopwatch.StartNew();

    private nint _handle = nint.Zero;
    private string _dllPath = "";
    private ProbeLifecycleState _state = ProbeLifecycleState.Disconnected;

    private OpenFn? _open;
    private CloseFn? _close;
    private GetSnFn? _getSn;
    private GetNumDevicesFn? _numDevices;
    private ExecCommandFn? _exec;
    private TifSelectFn? _tifSelect;
    private SetSpeedFn? _setSpeed;
    private ConnectFn? _connect;
    private IsConnectedFn? _isConnected;
    private IsHaltedFn? _isHalted;
    private NoArgFn? _halt;
    private NoArgFn? _go;
    private NoArgFn? _reset;
    private ReadMemFn? _readMem;
    private WriteMemFn? _writeMem;
    private ReadRegFn? _readReg;
    private WriteRegFn? _writeReg;
    private DownloadFileFn? _downloadFile;
    private EraseChipFn? _eraseChip;

    private long _readCount;
    private long _readCountInWindow;
    private double _windowStartSec;
    private int _watchHz;
    private double _avgReadMs;

    public ProbeLifecycleState State => _state;
    public string LoadedDllPath => _dllPath;
    public int MeasuredWatchHz => _state is ProbeLifecycleState.Disconnected ? 0 : _watchHz;
    public int MeasuredRttHz => 0;

    public double SwdLoadPct
    {
        get
        {
            if (_state is ProbeLifecycleState.Disconnected) return 0;
            return Math.Round(Math.Clamp(_watchHz * _avgReadMs / 10.0, 0, 100), 1);
        }
    }

    public string LoadedDllVersion
    {
        get
        {
            if (_handle == nint.Zero) return "未加载";
            try
            {
                // JLINKARM_GetDLLVersion 返回 U32 版本号（并非字符串指针），这里改读 DLL 文件版本，避免解引用非法地址
                var info = FileVersionInfo.GetVersionInfo(Path.GetFullPath(_dllPath));
                return string.IsNullOrWhiteSpace(info.FileVersion) ? Path.GetFileName(_dllPath) : info.FileVersion;
            }
            catch
            {
                return Path.GetFileName(_dllPath);
            }
        }
    }

    public JLinkProbeBackend(ParameterStore paramStore)
    {
        _params = paramStore;
        TryLoadDll(paramStore.Get("probe.dllDir", ""));
    }

    public (bool Ok, string Message) TryLoadDll(string dllDir)
    {
        if (_handle != nint.Zero) return (true, $"✓ 已加载 {Path.GetFileName(_dllPath)}");
        if (!OperatingSystem.IsWindows())
            return (false, "J-Link DLL 仅支持 Windows");

        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(dllDir))
        {
            candidates.Add(Path.Combine(dllDir, "JLink_x64.dll"));
            candidates.Add(Path.Combine(dllDir, "JLinkARM.dll"));
        }

        // 版本化安装目录（SEGGER\JLink_V970 之类）：按目录名倒序优先取新版本
        foreach (var root in new[] { @"C:\Program Files\SEGGER", @"C:\Program Files (x86)\SEGGER" })
        {
            try
            {
                if (!Directory.Exists(root)) continue;
                foreach (var dir in Directory.EnumerateDirectories(root, "JLink*")
                             .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    candidates.Add(Path.Combine(dir, "JLink_x64.dll"));
                    candidates.Add(Path.Combine(dir, "JLinkARM.dll"));
                }
            }
            catch
            {
                // 目录不可枚举时忽略
            }
        }

        candidates.Add(@"C:\Program Files\SEGGER\JLink_V970\JLink_x64.dll");
        candidates.Add(@"C:\Program Files\SEGGER\JLink\JLink_x64.dll");
        candidates.Add(@"C:\Program Files\SEGGER\JLink\JLinkARM.dll");
        candidates.Add(@"C:\Program Files (x86)\SEGGER\JLink\JLink_x64.dll");
        candidates.Add(@"C:\Program Files (x86)\SEGGER\JLink\JLinkARM.dll");
        candidates.Add("JLink_x64.dll");
        candidates.Add("JLinkARM.dll");

        foreach (var path in candidates)
        {
            try
            {
                if (path.Contains('\\') && !File.Exists(path)) continue;
                if (!NativeLibrary.TryLoad(path, out var handle)) continue;

                var open = Bind<OpenFn>(handle, "JLINKARM_Open");
                var close = Bind<CloseFn>(handle, "JLINKARM_Close");
                var connect = Bind<ConnectFn>(handle, "JLINKARM_Connect");
                var read = Bind<ReadMemFn>(handle, "JLINKARM_ReadMem");
                var write = Bind<WriteMemFn>(handle, "JLINKARM_WriteMem");

                if (open is null || close is null || connect is null || read is null || write is null)
                {
                    NativeLibrary.Free(handle);
                    continue;
                }

                _handle = handle;
                _dllPath = path;
                _open = open;
                _close = close;
                _connect = connect;
                _readMem = read;
                _writeMem = write;
                _getSn = Bind<GetSnFn>(handle, "JLINKARM_GetSN");
                _numDevices = Bind<GetNumDevicesFn>(handle, "JLINKARM_EMU_GetNumDevices");
                _exec = Bind<ExecCommandFn>(handle, "JLINKARM_ExecCommand");
                _tifSelect = Bind<TifSelectFn>(handle, "JLINKARM_TIF_Select");
                _setSpeed = Bind<SetSpeedFn>(handle, "JLINKARM_SetSpeed");
                _isConnected = Bind<IsConnectedFn>(handle, "JLINKARM_IsConnected");
                _isHalted = Bind<IsHaltedFn>(handle, "JLINKARM_IsHalted");
                _halt = Bind<NoArgFn>(handle, "JLINKARM_Halt");
                _go = Bind<NoArgFn>(handle, "JLINKARM_Go");
                _reset = Bind<NoArgFn>(handle, "JLINKARM_Reset");
                // 最后一道保险：CPU 运行中读寄存器会让 J-Link 弹出原生模态框
                // （Cannot read register 14 (R14) while CPU is running）并卡死界面。
                // 在委托层统一拦截，状态巡检 / 寄存器表 / 一切调用路径都无法绕过。
                var rawRead = Bind<ReadRegFn>(handle, "JLINKARM_ReadReg");
                if (rawRead is not null) _readReg = idx => IsCoreHalted() ? rawRead(idx) : 0u;
                // 写寄存器同样只在暂停态放行：运行中写会让 J-Link 弹出原生模态框并卡死界面
                _writeReg = Bind<WriteRegFn>(handle, "JLINKARM_WriteReg");
                // J-Link 原生下载/擦除接口：由 SEGGER DLL 按当前 device 选择 Flash 算法
                _downloadFile = Bind<DownloadFileFn>(handle, "JLINK_DownloadFile");
                _eraseChip = Bind<EraseChipFn>(handle, "JLINK_EraseChip");
                return (true, $"✓ 已加载 {Path.GetFileName(path)}");
            }
            catch
            {
                // 尝试下一个候选路径
            }
        }

        return (false, "未找到可用的 JLink_x64.dll / JLinkARM.dll，请安装 SEGGER J-Link 软件包或在设置中指定 DLL 目录");
    }

    private static T? Bind<T>(nint handle, string export) where T : Delegate
        => NativeLibrary.TryGetExport(handle, export, out var addr) ? Marshal.GetDelegateForFunctionPointer<T>(addr) : null;

    public IReadOnlyList<ProbeInfo> EnumerateProbes()
    {
        if (_handle == nint.Zero) return Array.Empty<ProbeInfo>();

        int deviceCount = 1;
        try
        {
            if (_numDevices is not null) deviceCount = _numDevices();
        }
        catch
        {
            // 部分 DLL 在无 USB 环境下列举会失败，按 0 计
            deviceCount = 0;
        }
        if (deviceCount <= 0) return Array.Empty<ProbeInfo>();

        string sn = "--";
        try
        {
            if (_getSn is not null)
            {
                uint raw = _getSn();
                if (raw != 0 && raw != 0xFFFFFFFF) sn = raw.ToString();
            }
        }
        catch
        {
            // 探针未插入时部分 DLL 版本会抛错，按未连接处理
        }
        return new[] { new ProbeInfo(sn, "J-Link", LoadedDllVersion) };
    }

    public (bool Ok, string Message) ValidateDllDirectory(string dllDir)
    {
        if (string.IsNullOrWhiteSpace(dllDir))
            return (false, "未指定 J-Link DLL 目录");
        var x64 = Path.Combine(dllDir, "JLink_x64.dll");
        var arm = Path.Combine(dllDir, "JLinkARM.dll");
        if (File.Exists(x64)) return (true, "✓ 已就绪 · JLink_x64.dll");
        if (File.Exists(arm)) return (true, "✓ 已就绪 · JLinkARM.dll");
        return (false, "未在目录中找到 JLink_x64.dll 或 JLinkARM.dll");
    }

    public (bool Ok, string Message) Connect(string device, string iface, int speedKhz, bool resetUnderConnect)
    {
        var (loaded, loadMsg) = TryLoadDll(_params.Get("probe.dllDir", ""));
        if (!loaded) return (false, loadMsg);

        lock (_sync)
        {
            try
            {
                SafeClose();

                // 无 USB 探针时直接给出明确提示，避免 DLL 内部长时间重试
                if (_numDevices is not null)
                {
                    int devices;
                    try { devices = _numDevices(); }
                    catch { devices = 0; }
                    if (devices <= 0)
                    {
                        _state = ProbeLifecycleState.Disconnected;
                        return (false, "未检测到 J-Link 探针：请插入探针并确认 USB 连接");
                    }
                }

                _state = ProbeLifecycleState.Connecting;

                _open!.Invoke();

                var err = Exec($"device = {device}");
                if (err is not null)
                {
                    SafeClose();
                    return (false, err);
                }

                if (_tifSelect is not null)
                {
                    int tif = iface.Equals("JTAG", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                    _tifSelect(tif);
                }

                _setSpeed?.Invoke((uint)Math.Clamp(speedKhz, 100, 50000));

                // 目标未上电时 DLL 内部可能长时间重试，这里加超时保护，避免界面与网关请求一起卡死
                int timeoutMs = Math.Clamp(_params.Get("probe.connectTimeoutMs", 8000), 1000, 60000);
                var connectTask = Task.Run(() => _connect!.Invoke());
                if (!connectTask.Wait(timeoutMs))
                {
                    SafeClose();
                    return (false, $"J-Link 连接超时（{timeoutMs} ms）：目标未响应，请检查供电与 SWDIO/SWCLK/GND 接线");
                }

                int rc = connectTask.Result;
                if (rc < 0)
                {
                    SafeClose();
                    return (false, $"J-Link 握手失败 (code {rc})：请检查目标供电、SWDIO/SWCLK/GND 接线与芯片型号 {device}");
                }

                if (resetUnderConnect)
                {
                    _reset?.Invoke();
                    _halt?.Invoke();
                    _state = ProbeLifecycleState.ConnectedHalted;
                }
                else
                {
                    _state = (_isHalted?.Invoke() ?? 0) == 1
                        ? ProbeLifecycleState.ConnectedHalted
                        : ProbeLifecycleState.ConnectedRunning;
                }

                return (true, $"J-Link connected: {device} via {iface} @ {speedKhz} kHz · {LoadedDllVersion}");
            }
            catch (Exception ex)
            {
                SafeClose();
                return (false, $"J-Link 初始化异常: {ex.Message}");
            }
        }
    }

    private string? Exec(string command)
    {
        if (_exec is null) return null;
        IntPtr pin = Marshal.StringToHGlobalAnsi(command);
        IntPtr pout = Marshal.AllocHGlobal(512);
        try
        {
            for (int i = 0; i < 512; i++) Marshal.WriteByte(pout, i, 0);
            int rc = _exec(pin, pout, 512);
            if (rc >= 0) return null;
            var text = Marshal.PtrToStringAnsi(pout);
            return string.IsNullOrWhiteSpace(text) ? $"J-Link 命令执行失败: {command}" : text;
        }
        finally
        {
            Marshal.FreeHGlobal(pin);
            Marshal.FreeHGlobal(pout);
        }
    }

    public void Disconnect()
    {
        lock (_sync)
        {
            SafeClose();
        }
    }

    private void SafeClose()
    {
        if (_handle != nint.Zero)
        {
            try { _close?.Invoke(); } catch { /* ignore */ }
        }
        _state = ProbeLifecycleState.Disconnected;
        _watchHz = 0;
    }

    public bool PollConnection()
    {
        if (_handle == nint.Zero || _state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return false;
        if (_isConnected is null) return _state != ProbeLifecycleState.Disconnected;

        try
        {
            if (_isConnected() == 1) return true;
        }
        catch
        {
            // 探针被拔出时 DLL 可能直接抛错，视为掉线
        }

        lock (_sync)
        {
            SafeClose();
        }
        return false;
    }

    public (bool Ok, string Message) CoreControl(string action, int coreIndex = 0, bool syncAllCores = false)
    {
        if (_state == ProbeLifecycleState.Disconnected)
            return (false, "目标未连接");

        var norm = action.ToLowerInvariant();
        try
        {
            switch (norm)
            {
                case "halt":
                case "stop":
                    _halt?.Invoke();
                    _state = ProbeLifecycleState.ConnectedHalted;
                    break;
                case "run":
                case "go":
                    _go?.Invoke();
                    _state = ProbeLifecycleState.ConnectedRunning;
                    break;
                case "reset":
                    _reset?.Invoke();
                    _go?.Invoke();
                    _state = ProbeLifecycleState.ConnectedRunning;
                    break;
                case "resetandhalt":
                    _reset?.Invoke();
                    _halt?.Invoke();
                    _state = ProbeLifecycleState.ConnectedHalted;
                    break;
                default:
                    return (false, $"未知的内核动作: {action}");
            }
        }
        catch (Exception ex)
        {
            PollConnection();
            return (false, $"内核动作失败: {ex.Message}");
        }

        return (true, $"Core {coreIndex} action '{action}' executed.");
    }

    public (bool Ok, byte[] Data, string? Error) ReadMemory(ulong address, int length, int coreIndex = 0)
    {
        if (_state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return (false, Array.Empty<byte>(), "TARGET_DISCONNECTED");
        if (length <= 0)
            return (false, Array.Empty<byte>(), "INVALID_LENGTH");
        if (address > uint.MaxValue)
            return (false, Array.Empty<byte>(), "ADDRESS_OUT_OF_RANGE");

        IntPtr buf = Marshal.AllocHGlobal(length);
        try
        {
            var sw = Stopwatch.StartNew();
            int rc = _readMem!((uint)address, (uint)length, buf);
            if (rc < 0)
            {
                // 仅当探针确实已掉线才降级为断开；总线错误（外设时钟未开、地址不可读）保留会话
                if (_isConnected is not null && _isConnected() == 1)
                    return (false, Array.Empty<byte>(), $"MEMORY_READ_FAILED: J-Link 返回 {rc}（外设时钟未使能或地址不可读）");
                lock (_sync) { SafeClose(); }
                return (false, Array.Empty<byte>(), "PROBE_DISCONNECTED");
            }

            var data = new byte[length];
            Marshal.Copy(buf, data, 0, length);
            TrackRead(sw.Elapsed.TotalMilliseconds);
            return (true, data, null);
        }
        catch (Exception ex)
        {
            lock (_sync) { SafeClose(); }
            return (false, Array.Empty<byte>(), $"MEMORY_READ_FAILED: {ex.Message}");
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    public (bool Ok, string? Error) WriteMemory(ulong address, byte[] data, int coreIndex = 0)
    {
        if (_state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return (false, "TARGET_DISCONNECTED");
        if (data.Length == 0) return (true, null);
        if (address > uint.MaxValue) return (false, "ADDRESS_OUT_OF_RANGE");

        IntPtr buf = Marshal.AllocHGlobal(data.Length);
        try
        {
            Marshal.Copy(data, 0, buf, data.Length);
            int rc = _writeMem!((uint)address, (uint)data.Length, buf);
            if (rc < 0)
            {
                // 写失败不一定是掉线：目标外设时钟未使能 / 只读寄存器同样返回负值，
                // 只有实时 IsConnected 明确为 0 时才关闭会话，避免“写一次就断线”。
                if (_isConnected is not null && _isConnected() == 1)
                    return (false, $"MEMORY_WRITE_FAILED: J-Link 返回 {rc}（外设时钟未使能或寄存器只读）");
                lock (_sync) { SafeClose(); }
                return (false, "PROBE_DISCONNECTED");
            }
            return (true, null);
        }
        catch (Exception ex)
        {
            lock (_sync) { SafeClose(); }
            return (false, $"MEMORY_WRITE_FAILED: {ex.Message}");
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    // CPU 运行中调用 JLINKARM_ReadReg 会弹出 J-Link 原生错误框（Cannot read register N while CPU is running）。
    // _state 可能滞后（固件自行复位、外部 resume、另一个调试器接管），所以优先用 DLL 的实时 IsHalted，
    // 只有取不到实时状态时才回退到生命周期状态。
    private bool IsCoreHalted()
    {
        if (_isHalted is not null)
        {
            try { return _isHalted() == 1; } catch { /* 断开等情况下回退 */ }
        }
        return _state is ProbeLifecycleState.ConnectedHalted or ProbeLifecycleState.ConnectedFault;
    }

    public IReadOnlyList<CoreStatus> GetCoreStatuses()
    {
        if (_state == ProbeLifecycleState.Disconnected)
            return new[] { new CoreStatus(0, "Cortex-M (Core 0)", _state.ToString(), 0, 0, 0) };

        // 运行态不读 PC/SP/LR：既避免 J-Link 弹框，也避免阻塞状态巡检
        if (!IsCoreHalted())
            return new[] { new CoreStatus(0, "Cortex-M (Core 0)", _state.ToString(), 0, 0, 0) };

        uint pc = 0, sp = 0, lr = 0;
        try
        {
            // ARM 通用寄存器表：14=LR, 15=PC, 17=MSP
            if (_readReg is not null)
            {
                lr = _readReg(14);
                pc = _readReg(15);
                sp = _readReg(17);
            }
        }
        catch
        {
            // 部分器件/暂停状态下寄存器不可读，保留 0
        }

        return new[] { new CoreStatus(0, "Cortex-M (Core 0)", _state.ToString(), pc, sp, lr) };
    }

    // ARM Cortex-M 内核寄存器编号表（与 SEGGER J-Link 一致）
    private static readonly (int Index, string Name, string Group)[] ArmCortexMRegs =
    {
        (0, "R0", "通用寄存器"), (1, "R1", "通用寄存器"), (2, "R2", "通用寄存器"), (3, "R3", "通用寄存器"),
        (4, "R4", "通用寄存器"), (5, "R5", "通用寄存器"), (6, "R6", "通用寄存器"), (7, "R7", "通用寄存器"),
        (8, "R8", "通用寄存器"), (9, "R9", "通用寄存器"), (10, "R10", "通用寄存器"), (11, "R11", "通用寄存器"),
        (12, "R12", "通用寄存器"),
        (13, "SP (R13)", "栈与链接"), (14, "LR (R14)", "栈与链接"), (15, "PC (R15)", "栈与链接"),
        (16, "xPSR", "特殊寄存器"), (17, "MSP", "特殊寄存器"), (18, "PSP", "特殊寄存器")
    };

    public (bool Ok, IReadOnlyList<CoreRegister> Registers, string? Error) GetCoreRegisters(int coreIndex = 0)
    {
        if (_state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return (false, Array.Empty<CoreRegister>(), "TARGET_DISCONNECTED");
        if (!IsCoreHalted())
            return (false, Array.Empty<CoreRegister>(), "TARGET_NOT_HALTED");

        var indices = new int[ArmCortexMRegs.Length];
        for (int i = 0; i < ArmCortexMRegs.Length; i++) indices[i] = ArmCortexMRegs[i].Index;
        var values = new uint[indices.Length];

        try
        {
            lock (_sync)
            {
                if (_readReg is null)
                    return (false, Array.Empty<CoreRegister>(), "ARM_REG_READ_UNSUPPORTED");

                // 逐个读（JLINKARM_ReadReg 已验证可用；批量 JLINKARM_ReadRegs 原生签名不兼容，不再使用）
                for (int i = 0; i < indices.Length; i++)
                {
                    try { values[i] = _readReg(indices[i]); }
                    catch { values[i] = 0; }   // 个别器件不支持某编号时记 0，不影响其它寄存器
                }
            }
        }
        catch (Exception ex)
        {
            lock (_sync) { SafeClose(); }
            return (false, Array.Empty<CoreRegister>(), $"ARM_REG_READ_FAILED: {ex.Message}");
        }

        var list = new CoreRegister[ArmCortexMRegs.Length];
        for (int i = 0; i < ArmCortexMRegs.Length; i++)
            list[i] = new CoreRegister(ArmCortexMRegs[i].Index, ArmCortexMRegs[i].Name, ArmCortexMRegs[i].Group, values[i]);

        return (true, list, null);
    }

    public (bool Ok, string? Error) WriteCoreRegister(int registerIndex, uint value, int coreIndex = 0)
    {
        if (_state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return (false, "TARGET_DISCONNECTED");
        if (!IsCoreHalted())
            return (false, "TARGET_NOT_HALTED");
        if (registerIndex < 0 || registerIndex >= ArmCortexMRegs.Length)
            return (false, "ARM_REG_INDEX_OUT_OF_RANGE");

        try
        {
            lock (_sync)
            {
                if (_writeReg is null)
                    return (false, "ARM_REG_WRITE_UNSUPPORTED");
                // 调试器约定：写 PC(xPSR) 等编号直接映射到 J-Link 寄存器索引
                _writeReg(registerIndex, value);
            }
            return (true, null);
        }
        catch (Exception ex)
        {
            lock (_sync) { SafeClose(); }
            return (false, $"ARM_REG_WRITE_FAILED: {ex.Message}");
        }
    }

    public (bool Ok, string? Error) DownloadFile(string filePath, uint address = 0)
    {
        if (_state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return (false, "TARGET_DISCONNECTED");
        if (_downloadFile is null)
            return (false, "DOWNLOAD_FILE_UNSUPPORTED: 当前 J-Link DLL 未导出 JLINK_DownloadFile");
        if (!File.Exists(filePath))
            return (false, $"FILE_NOT_FOUND: {filePath}");

        lock (_sync)
        {
            try
            {
                // 下载前先暂停内核，避免运行中的 CPU 干扰 Flash 编程
                _halt?.Invoke();
                _state = ProbeLifecycleState.ConnectedHalted;
                IntPtr p = Marshal.StringToHGlobalAnsi(filePath);
                try
                {
                    int rc = _downloadFile(p, address);
                    if (rc < 0)
                        return (false, $"JLINK_DOWNLOAD_FAILED: J-Link 返回 {rc}（请确认 device 配置与 Flash 算法是否支持目标地址）");
                    return (true, null);
                }
                finally
                {
                    Marshal.FreeHGlobal(p);
                }
            }
            catch (Exception ex)
            {
                return (false, $"JLINK_DOWNLOAD_FAILED: {ex.Message}");
            }
        }
    }

    public (bool Ok, string? Error) EraseChip()
    {
        if (_state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return (false, "TARGET_DISCONNECTED");
        if (_eraseChip is null)
            return (false, "ERASE_CHIP_UNSUPPORTED: 当前 J-Link DLL 未导出 JLINK_EraseChip");

        lock (_sync)
        {
            try
            {
                _halt?.Invoke();
                _state = ProbeLifecycleState.ConnectedHalted;
                int rc = _eraseChip();
                if (rc < 0)
                    return (false, $"JLINK_ERASE_FAILED: J-Link 返回 {rc}");
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, $"JLINK_ERASE_FAILED: {ex.Message}");
            }
        }
    }

    private void TrackRead(double elapsedMs)
    {
        Interlocked.Increment(ref _readCount);
        Interlocked.Increment(ref _readCountInWindow);
        _avgReadMs = _avgReadMs == 0 ? elapsedMs : _avgReadMs * 0.9 + elapsedMs * 0.1;

        double now = _rateClock.Elapsed.TotalSeconds;
        double span = now - _windowStartSec;
        if (span >= 1.0)
        {
            _watchHz = (int)Math.Round(Interlocked.Exchange(ref _readCountInWindow, 0) / span);
            _windowStartSec = now;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            SafeClose();
            if (_handle != nint.Zero)
            {
                try { NativeLibrary.Free(_handle); } catch { /* ignore */ }
                _handle = nint.Zero;
            }
        }
    }
}

/// <summary>
/// J-Link 单通道总线仲裁器：持有真实探针后端，并周期性探测连接存活（拔线即断开）。
/// </summary>
public sealed class JLinkBusArbiter : IDisposable
{
    private readonly ParameterStore _params;
    private readonly IProbeBackend _backend;
    private readonly Thread _arbiterThread;
    private readonly CancellationTokenSource _cts = new();

    public IProbeBackend Backend => _backend;

    public JLinkBusArbiter(ParameterStore paramStore)
    {
        _params = paramStore;
        _backend = new JLinkProbeBackend(paramStore);

        _arbiterThread = new Thread(ArbiterLoop)
        {
            Name = "JLinkBusArbiter-Dedicated",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        };
        _arbiterThread.Start();
    }

    public (bool Ok, string Message) TryLoadNativeJLink(string dllDir)
        => _backend is JLinkProbeBackend jlink
            ? jlink.TryLoadDll(dllDir)
            : (false, "后端不支持 J-Link DLL 加载");

    private void ArbiterLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            var sliceMs = _params.Get("bus.healthCheckMs", 400);
            Thread.Sleep(Math.Clamp(sliceMs, 100, 2000));
            try
            {
                _backend.PollConnection();
            }
            catch
            {
                // 保活探测自身异常不应终止仲裁线程
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        (_backend as IDisposable)?.Dispose();
        _cts.Dispose();
    }
}
