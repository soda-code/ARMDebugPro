using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ArmDebugPro.Core.Services;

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
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void OutHandlerFn(IntPtr message);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SetOutHandlerFn(IntPtr handler);

    private static readonly OutHandlerFn NoopOutHandler = _ => { };

    private readonly object _sync = new();
    private readonly ParameterStore _params;
    private readonly Stopwatch _rateClock = Stopwatch.StartNew();

    private nint _handle = nint.Zero;
    private string _dllPath = "";
    private ProbeLifecycleState _state = ProbeLifecycleState.Disconnected;
    private string _requestedDevice = "";
    private string _connectedDevice = "";
    private string _lowMemoryDevice = "";
    private string _lastIface = "SWD";
    private int _lastSpeedKhz = 4000;
    private bool _usingExactDevice;
    private bool _exactModeSwitchedFromGeneric;
    private int _exactDeviceRefs;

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
    private SetOutHandlerFn? _setErrorOutHandler;
    private SetOutHandlerFn? _setWarnOutHandler;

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
                _setErrorOutHandler = Bind<SetOutHandlerFn>(handle, "JLINKARM_SetErrorOutHandler");
                _setWarnOutHandler = Bind<SetOutHandlerFn>(handle, "JLINKARM_SetWarnOutHandler");
                // 将 J-Link 错误/警告重定向到空回调，避免 DLL 弹出原生模态框阻塞界面
                try
                {
                    var noopPtr = Marshal.GetFunctionPointerForDelegate(NoopOutHandler);
                    _setErrorOutHandler?.Invoke(noopPtr);
                    _setWarnOutHandler?.Invoke(noopPtr);
                }
                catch
                {
                    // 旧版 DLL 可能缺少回调设置接口，忽略
                }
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

                _requestedDevice = device.Trim();
                _lastIface = iface;
                _lastSpeedKhz = speedKhz;
                _lowMemoryDevice = JLinkLowMemoryDeviceMap.TryGetGenericCoreDevice(_requestedDevice) ?? "";

                // 优先用通用 Cortex 内核连接，避免具体型号触发 J-Link 加载上百 MB 器件库；
                // 通用内核连接失败时自动回退到精确型号，兼容需要特殊连接时序的芯片。
                if (_lowMemoryDevice.Length > 0)
                {
                    var coreAttempt = OpenConnectAttemptLocked(_lowMemoryDevice, iface, speedKhz, resetUnderConnect);
                    if (coreAttempt.Ok)
                    {
                        _connectedDevice = _lowMemoryDevice;
                        _usingExactDevice = false;
                        // 与具体型号连接后的默认暂停行为保持一致，确保寄存器/内存检查立即可用
                        try { _halt?.Invoke(); } catch { /* ignore */ }
                        _state = ProbeLifecycleState.ConnectedHalted;
                        return (true, $"J-Link connected: {device} via {iface} @ {speedKhz} kHz · {LoadedDllVersion}");
                    }
                    SafeClose();
                }

                var exactAttempt = OpenConnectAttemptLocked(_requestedDevice, iface, speedKhz, resetUnderConnect);
                if (!exactAttempt.Ok)
                    return (false, exactAttempt.Message);

                _connectedDevice = _requestedDevice;
                _usingExactDevice = true;
                return (true, $"J-Link connected: {device} via {iface} @ {speedKhz} kHz · {LoadedDllVersion}");
            }
            catch (Exception ex)
            {
                SafeClose();
                return (false, $"J-Link 初始化异常: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 在 <c>JLINKARM_Open()</c> 之前执行 GUI 抑制命令，这是 SEGGER 官方推荐做法：
    /// <list type="bullet">
    /// <item><c>SuppressGUI 1</c>：让 J-Link DLL 全程不弹出任何原生模态框——包括 InitTarget()
    /// 脚本错误、CPU_REG_Set() 寄存器告警等，错误只经错误回调/日志返回，避免阻塞或卡死界面。</item>
    /// <item><c>SuppressControlPanel</c>：不显示 J-Link 控制面板窗口。</item>
    /// </list>
    /// 这两个命令必须在每次 Open 之前重新设置（Close 之后配置会复位）。
    /// 返回码忽略：部分旧版本 DLL 可能不支持个别命令，但至少 SuppressGUI 会尽量生效。
    /// </summary>
    private void ApplyGuiSuppressionLocked()
    {
        if (_exec is null) return;
        try { Exec("SuppressGUI 1"); } catch { /* ignore */ }
        try { Exec("SuppressControlPanel"); } catch { /* ignore */ }
    }

    private (bool Ok, string Message) OpenConnectAttemptLocked(string selectedDevice, string iface, int speedKhz, bool resetUnderConnect)
    {
        _state = ProbeLifecycleState.Connecting;
        // 关键：SuppressGUI 必须在 Open 之前执行，否则连接失败时 J-Link 会弹原生模态框
        ApplyGuiSuppressionLocked();
        _open!.Invoke();

        var err = Exec($"device = {selectedDevice}");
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
            return (false, $"J-Link 握手失败 (code {rc})：请检查目标供电、SWDIO/SWCLK/GND 接线与芯片型号 {_requestedDevice}");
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
        return (true, "");
    }

    /// <summary>
    /// 进入"精确器件"烧录会话（引用计数，可嵌套）：若当前是低内存通用内核连接，
    /// 会关闭并以用户配置的真实芯片型号重新连接，使 JLINK_DownloadFile / EraseChip 使用正确的 Flash 算法。
    /// </summary>
    public (bool Ok, string? Error) EnterExactDeviceMode()
    {
        lock (_sync)
        {
            return EnterExactDeviceModeLocked();
        }
    }

    private (bool Ok, string? Error) EnterExactDeviceModeLocked()
    {
        if (_state is ProbeLifecycleState.Disconnected or ProbeLifecycleState.Connecting)
            return (false, "TARGET_DISCONNECTED");
        if (_exactDeviceRefs > 0)
        {
            _exactDeviceRefs++;
            return (true, null);
        }

        if (_usingExactDevice || string.IsNullOrWhiteSpace(_requestedDevice)
            || _lowMemoryDevice.Length == 0
            || _requestedDevice.Equals(_connectedDevice, StringComparison.OrdinalIgnoreCase))
        {
            _usingExactDevice = true;
            _exactModeSwitchedFromGeneric = false;
            _exactDeviceRefs = 1;
            return (true, null);
        }

        var iface = _lastIface;
        var speed = _lastSpeedKhz;
        SafeClose();
        var attempt = OpenConnectAttemptLocked(_requestedDevice, iface, speed, resetUnderConnect: false);
        if (!attempt.Ok)
        {
            // 精确器件连接失败时尽力恢复低内存连接，避免调试会话就此断开
            var restore = OpenConnectAttemptLocked(_lowMemoryDevice, iface, speed, resetUnderConnect: false);
            if (restore.Ok)
            {
                _connectedDevice = _lowMemoryDevice;
                _usingExactDevice = false;
            }
            return (false, attempt.Message);
        }

        _connectedDevice = _requestedDevice;
        _usingExactDevice = true;
        _exactModeSwitchedFromGeneric = true;
        _exactDeviceRefs = 1;
        return (true, null);
    }

    /// <summary>退出精确器件烧录会话；最后一个引用释放时恢复低内存通用内核连接。</summary>
    public void ExitExactDeviceMode()
    {
        lock (_sync)
        {
            ExitExactDeviceModeLocked();
        }
    }

    private void ExitExactDeviceModeLocked()
    {
        if (_exactDeviceRefs <= 0) return;
        _exactDeviceRefs--;
        if (_exactDeviceRefs > 0) return;
        if (!_exactModeSwitchedFromGeneric) return;

        var iface = _lastIface;
        var speed = _lastSpeedKhz;
        SafeClose();
        var restore = OpenConnectAttemptLocked(_lowMemoryDevice, iface, speed, resetUnderConnect: false);
        if (restore.Ok)
        {
            _connectedDevice = _lowMemoryDevice;
            _usingExactDevice = false;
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
        _connectedDevice = "";
        _usingExactDevice = false;
        _exactModeSwitchedFromGeneric = false;
        _exactDeviceRefs = 0;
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
            var (exactOk, exactErr) = EnterExactDeviceModeLocked();
            if (!exactOk) return (false, exactErr);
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
            finally
            {
                ExitExactDeviceModeLocked();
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
            var (exactOk, exactErr) = EnterExactDeviceModeLocked();
            if (!exactOk) return (false, exactErr);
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
            finally
            {
                ExitExactDeviceModeLocked();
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
