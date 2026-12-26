using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using ArmDebugPro.Core.Gateway;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ArmDebugPro.Desktop;

internal sealed class MainForm : Form
{
    private readonly Task<AppServices> _servicesTask;
    private readonly WebView2 _webView;
    private AppServices? _services;
    private bool _webViewSuspended;
    private bool _suspendInFlight;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<bool>> _pendingConfirms = new();

    private const int WM_GETMINMAXINFO = 0x0024;
    private const int WM_NCCALCSIZE = 0x0083;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HT_CAPTION = 0x0002;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    /// <summary>窗口四角圆角半径（DIP，按屏幕 DPI 缩放后使用）。</summary>
    private const int CornerRadiusDip = 10;

    /// <summary>Win11 原生 DWM 圆角是否可用；不可用时退回窗口区域裁切。</summary>
    private bool _nativeRounding;

    private int _regionWidth = -1;
    private int _regionHeight = -1;

    /// <summary>对外展示的版本号，取自 csproj 的 InformationalVersion（V1.0.03.R），避免多处硬编码。</summary>
    internal static string AppVersion { get; } =
        typeof(MainForm).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "V1.0.03.R";

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hWnd);

    public MainForm(Task<AppServices> servicesTask)
    {
        _servicesTask = servicesTask;

        // 冷启动防闪烁：构造函数早期设置 #F1F5F9 工作区底色与无缩放模式
        Text = "ARMDebugPro " + AppVersion;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = ColorTranslator.FromHtml("#F1F5F9");
        // 窗口框整体按 75% 打开（缩小四分之一），字体与表格字号保持不变
        const double frameScale = 0.75;
        MinimumSize = new Size((int)Math.Round(1080 * frameScale), (int)Math.Round(680 * frameScale));

        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1440, 900);
        int baseWidth = Math.Min(1440, wa.Width - 80);
        int baseHeight = Math.Min(900, wa.Height - 80);
        Size = new Size(
            Math.Max(MinimumSize.Width, (int)Math.Round(baseWidth * frameScale)),
            Math.Max(MinimumSize.Height, (int)Math.Round(baseHeight * frameScale)));
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = ColorTranslator.FromHtml("#F1F5F9")
        };
        Controls.Add(_webView);

        Load += async (_, _) => await InitializeWebViewAsync();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        StartupTrace.Mark("window-visible");
        // Win11：交给 DWM 原生圆角（带抗锯齿）；Win10 及 DWM 不可用时用窗口区域裁切出四角圆角
        _nativeRounding = TryEnableNativeRounding(Handle);
        if (!_nativeRounding) ApplyRoundedRegion();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!_nativeRounding) ApplyRoundedRegion();
        SyncWebViewSuspension();
    }

    /// <summary>
    /// 最小化时挂起 WebView2 渲染进程（Chromium 会自动释放大部分渲染内存），恢复窗口时再唤醒；
    /// Kestrel 网关与探针采样留在后台进程，不受影响。
    /// </summary>
    private void SyncWebViewSuspension()
    {
        // 构造函数设置 MinimumSize 时就会触发一次 OnResize，此时 _webView 尚未初始化
        if (_webView is null || _webView.IsDisposed) return;
        var core = _webView.CoreWebView2;
        if (core is null) return;

        if (WindowState == FormWindowState.Minimized)
        {
            if (_suspendInFlight || _webViewSuspended || core.IsSuspended) return;
            // TrySuspendAsync 要求 CoreWebView2Controller.IsVisible=false；WinForms 仅最小化父窗体时
            // 不会自动更新控制器可见性，故先隐藏控件，再挂起渲染进程。
            _webViewSuspended = true;
            _suspendInFlight = true;
            if (_webView.Visible) _webView.Visible = false;
            StartupTrace.Mark("webview-suspend-request");
            _ = SuspendWebViewAsync(core);
        }
        else if (_webViewSuspended || !_webView.Visible)
        {
            _webViewSuspended = false;
            if (!_webView.Visible) _webView.Visible = true;
            StartupTrace.Mark("webview-resume");
            try { core.Resume(); } catch { /* 忽略已恢复/正在销毁的竞态 */ }
        }
    }

    private async Task SuspendWebViewAsync(CoreWebView2 core)
    {
        try
        {
            bool suspended = await core.TrySuspendAsync();
            StartupTrace.Mark($"webview-suspend-result:{suspended}");
            // 等待期间若窗口已恢复，立即唤醒，避免界面停在挂起态
            if (IsDisposed || WindowState != FormWindowState.Minimized)
            {
                _webViewSuspended = false;
                if (!_webView.Visible && !_webView.IsDisposed) _webView.Visible = true;
                try { core.Resume(); } catch { /* ignore */ }
            }
        }
        catch (Exception ex)
        {
            // 并发导航或已挂起状态下的失败不影响窗口正常使用；保持隐藏直至恢复窗口时统一唤醒
            StartupTrace.Mark($"webview-suspend-error:{ex.GetType().Name}:{ex.Message}");
        }
        finally
        {
            _suspendInFlight = false;
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        _regionWidth = _regionHeight = -1;
        if (!_nativeRounding) ApplyRoundedRegion();
    }

    private static bool TryEnableNativeRounding(IntPtr hwnd)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return false;
        int pref = DWMWCP_ROUND;
        return DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int)) == 0;
    }

    /// <summary>
    /// 用圆角区域裁切窗口四角：WebView2 作为子窗口被父窗口区域一并裁切，
    /// 圆角外露出桌面背景。最大化时恢复矩形区域，避免屏幕角落出现缺口。
    /// </summary>
    private void ApplyRoundedRegion()
    {
        if (!IsHandleCreated) return;

        if (WindowState == FormWindowState.Maximized)
        {
            if (_regionWidth >= 0 || _regionHeight >= 0)
            {
                SetWindowRgn(Handle, IntPtr.Zero, true);
                _regionWidth = _regionHeight = -1;
            }
            return;
        }

        int width = Width;
        int height = Height;
        if (width <= 0 || height <= 0) return;
        if (width == _regionWidth && height == _regionHeight) return;

        int radius = Math.Max(2, (int)Math.Round(CornerRadiusDip * DeviceDpi / 96.0));
        // 区域尺寸取窗口尺寸 +1，避免右/下边缘最后一行像素被裁掉
        IntPtr region = CreateRoundRectRgn(0, 0, width + 1, height + 1, radius * 2, radius * 2);
        if (region == IntPtr.Zero) return;
        // 成功后区域所有权归系统，后续替换由系统负责释放
        if (SetWindowRgn(Handle, region, true) != 0)
        {
            _regionWidth = width;
            _regionHeight = height;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // 窗口关闭时释放所有等待人工确认的请求，避免后台确认接口一直阻塞到超时
        foreach (var key in _pendingConfirms.Keys)
        {
            if (_pendingConfirms.TryRemove(key, out var tcs))
                tcs.TrySetResult(false);
        }
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
        {
            // 去除原生标题栏，保留 WS_THICKFRAME 缩放与 Win11 Snap Layouts。
            // 最大化时系统会把窗口外框向屏幕外扩出不可见缩放边框；若不把客户区重新对齐到工作区，
            // WebView 会多出约 8px 并压到任务栏/屏幕边缘下（右上角关闭按钮、底部状态栏被遮挡）。
            if (IsZoomed(Handle) || WindowState == FormWindowState.Maximized)
            {
                IntPtr hMon = MonitorFromWindow(Handle, MONITOR_DEFAULTTONEAREST);
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref info))
                {
                    RECT rc = info.rcWork;
                    Marshal.StructureToPtr(rc, m.LParam, false);
                }
            }
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == WM_GETMINMAXINFO && m.LParam != IntPtr.Zero)
        {
            // 无边框窗口默认最大化会按“工作区 + 不可见缩放边框”撑出屏幕，导致右侧关闭按钮与底部状态栏
            // 被屏幕边缘 / 任务栏遮挡；这里把最大化范围严格限制在当前显示器的工作区内。
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(m.LParam);
            IntPtr hMon = MonitorFromWindow(Handle, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref info))
            {
                RECT work = info.rcWork;
                mmi.ptMaxPosition.X = work.Left - info.rcMonitor.Left;
                mmi.ptMaxPosition.Y = work.Top - info.rcMonitor.Top;
                mmi.ptMaxSize.X = work.Right - work.Left;
                mmi.ptMaxSize.Y = work.Bottom - work.Top;
                Marshal.StructureToPtr(mmi, m.LParam, false);
            }
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            // 三条重活并行：界面资源写盘、Chromium 环境创建、后台服务（J-Link DLL + 网关）构建。
            // 离线本地工具不需要 SmartScreen、翻译、扩展与后台联网，限制渲染进程数并关闭扩展进一步压降常驻内存。
            // 关闭后台定时器/渲染节流：窗口未聚焦或最小化时，人工确认框仍需立即渲染并回传 ack，
            // 否则 WebView2 会把前端 setTimeout 与渲染降频，导致确认框延迟弹出或「已弹出」回执丢失。
            var webDirTask = Task.Run(WebAssets.ExtractToVersionedFolder);
            var envOptions = new CoreWebView2EnvironmentOptions(
                additionalBrowserArguments:
                    "--disable-features=msSmartScreenProtection,TranslateUI " +
                    "--disable-background-networking " +
                    "--disable-component-update " +
                    "--disable-sync " +
                    "--disable-domain-reliability " +
                    "--disable-extensions " +
                    "--disable-gpu " +
                    // --disable-gpu 只是关掉硬件加速，Chromium 仍会单起 gpu 进程做软件光栅（实测 40MB+）。
                    // 合并进 browser 进程后少一个进程，常驻明显下降。
                    "--in-process-gpu " +
                    "--disable-background-timer-throttling " +
                    "--disable-renderer-backgrounding " +
                    "--disable-backgrounding-occluded-windows " +
                    "--metrics-recording-only " +
                    "--js-flags=--max-old-space-size=64 " +
                    "--optimize-for-size " +
                    "--renderer-process-limit=1")
            {
                AreBrowserExtensionsEnabled = false
            };
            var env = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ARMDebugPro", "webview2-data"),
                options: envOptions);
            StartupTrace.Mark("webview2-env-ready");

            await _webView.EnsureCoreWebView2Async(env);
            StartupTrace.Mark("webview2-core-ready");
            // 让 Chromium 进入低内存模式：主动收缩渲染缓存与 JS 堆上限，
            // 本地静态页面不需要为浏览体验保留预读缓存。
            _webView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            // 关闭 Chromium 自动填充，避免历史输入（如变量名）被回填进调试工具的搜索框
            _webView.CoreWebView2.Settings.IsGeneralAutofillEnabled = false;
            _webView.CoreWebView2.Settings.IsPasswordAutosaveEnabled = false;
            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                KestrelGatewayHost.LocalUiHost, await webDirTask, CoreWebView2HostResourceAccessKind.Allow);
            StartupTrace.Mark("assets-extracted");

            _webView.CoreWebView2.NavigationCompleted += (_, _) => StartupTrace.Mark("navigation-completed");
            _webView.CoreWebView2.WebMessageReceived += HandleWebMessage;

            // 网关通常在这之前已就绪（后台线程与 Chromium 启动并行），此处等待成本接近于零
            _services = await _servicesTask;
            _services.Gateway.HumanActionConfirmer = ConfirmHumanActionAsync;
            _services.Gateway.HumanActionAutoUi = PushAutoConfirmUi;
            await _services.Gateway.StartAsync();
            StartupTrace.Mark("gateway-started");

            _webView.Source = new Uri($"{KestrelGatewayHost.LocalUiOrigin}/index.html?port={_services.Gateway.Port}");
            StartupTrace.Mark("navigation-requested");
            SyncWebViewSuspension();
        }
        catch (WebView2RuntimeNotFoundException)
        {
            var res = MessageBox.Show(
                "未检测到 Microsoft Edge WebView2 运行时。\r\n点击「确定」打开微软官方下载页面安装后重试。",
                "ARMDebugPro 缺少运行时",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning);
            if (res == DialogResult.OK)
            {
                Process.Start(new ProcessStartInfo("https://developer.microsoft.com/microsoft-edge/webview2/") { UseShellExecute = true });
            }
            Close();
        }
    }

    private void HandleWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var type = doc.RootElement.GetProperty("type").GetString();
            var reqId = doc.RootElement.TryGetProperty("reqId", out var r) ? r.GetString() : null;

            switch (type)
            {
                case "win.minimize":
                    WindowState = FormWindowState.Minimized;
                    break;
                case "win.toggleMaximize":
                    WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                    break;
                case "win.close":
                    Close();
                    break;
                case "win.drag":
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HT_CAPTION, IntPtr.Zero);
                    break;
                case "dialog.selectFolder":
                {
                    using var dlg = new FolderBrowserDialog { Description = "选择 SEGGER J-Link DLL 安装目录" };
                    var selected = dlg.ShowDialog(this) == DialogResult.OK ? dlg.SelectedPath : null;
                    PostReply(reqId, new { path = selected });
                    break;
                }
                case "dialog.selectFile":
                {
                    var filter = doc.RootElement.TryGetProperty("filter", out var f) ? f.GetString() : "All Files|*.*";
                    using var dlg = new OpenFileDialog { Filter = filter ?? "All Files|*.*" };
                    var selected = dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
                    PostReply(reqId, new { path = selected });
                    break;
                }
                case "ui.confirm.reply":
                {
                    var cid = doc.RootElement.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                    bool confirmed = doc.RootElement.TryGetProperty("confirmed", out var cf) && cf.GetBoolean();
                    if (string.IsNullOrEmpty(cid)) break;
                    if (_pendingConfirms.TryRemove(cid, out var tcs))
                    {
                        tcs.TrySetResult(confirmed);
                    }
                    else if (!confirmed)
                    {
                        // 自动确认模式没有等待中的 TCS：人工点「取消」时转发为网关侧中止
                        _ = CancelAutoConfirmAsync(cid);
                    }
                    break;
                }
                case "ui.confirm.shown":
                {
                    var sid = doc.RootElement.TryGetProperty("id", out var sEl) ? sEl.GetString() : null;
                    if (!string.IsNullOrEmpty(sid) && _pendingConfirms.ContainsKey(sid))
                        _services?.Gateway.LogAudit("UI", "INFO", "人工确认框已在界面弹出（等待人工操作）。");
                    break;
                }
            }
        }
        catch { /* ignore malformed web messages */ }
    }

    private void PostReply(string? reqId, object payload)
    {
        if (string.IsNullOrEmpty(reqId)) return;
        var json = JsonSerializer.Serialize(new { type = "bridge.reply", reqId, payload });
        _webView.CoreWebView2?.PostWebMessageAsJson(json);
    }

    /// <summary>网关「人工操作确认」回调：把确认框推到 WebView2 界面并等待人工点按；超时自动放行。</summary>
    private Task<HumanActionConfirmResult> ConfirmHumanActionAsync(HumanActionConfirmRequest req)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var id = "cf-" + Guid.NewGuid().ToString("N");
        _pendingConfirms[id] = tcs;

        void Push()
        {
            try
            {
                var json = JsonSerializer.Serialize(new
                {
                    type = "ui.confirm",
                    id,
                    kind = req.Kind,
                    title = req.Title,
                    message = req.Message,
                    confirmText = req.ConfirmText ?? "确定",
                    cancelText = req.CancelText ?? "取消",
                    timeoutMs = req.TimeoutMs,
                    variables = (req.Variables ?? Array.Empty<HumanActionVariableSnapshot>()).Select(v => new
                    {
                        name = v.Name,
                        address = v.Address,
                        type = v.Type,
                        expect = v.Expect,
                        compare = v.Compare,
                        display = v.Display,
                        value = v.Value,
                        valid = v.Valid,
                        status = v.Status,
                        error = v.Error,
                        source = v.Source
                    }).ToArray()
                });
                _webView.CoreWebView2?.PostWebMessageAsJson(json);
            }
            catch { /* 界面不可用时按超时放行 */ }
        }

        if (_webView.IsHandleCreated && _webView.InvokeRequired) _webView.BeginInvoke(Push);
        else Push();

        return AwaitHumanConfirmAsync(id, tcs, req.TimeoutMs);
    }

    /// <summary>
    /// 自动确认模式的界面驱动：显示提示框、每轮刷新实测值、结束后关闭。全程不等人工点击，
    /// 判定由网关侧按变量/内存/寄存器的期望值完成，因此界面卡顿也不影响自动化流程。
    /// </summary>
    private void PushAutoConfirmUi(HumanActionAutoEvent ev)
    {
        void Push()
        {
            try
            {
                string json;
                if (ev.Phase == "close")
                {
                    json = JsonSerializer.Serialize(new
                    {
                        type = "ui.confirm.close",
                        id = ev.Id,
                        reason = ev.Reason,
                        allMatched = ev.AllMatched,
                        elapsedMs = ev.ElapsedMs
                    });
                }
                else
                {
                    json = JsonSerializer.Serialize(new
                    {
                        type = ev.Phase == "show" ? "ui.confirm" : "ui.confirm.progress",
                        id = ev.Id,
                        autoConfirm = true,
                        kind = ev.Request.Kind,
                        title = ev.Request.Title,
                        message = ev.Request.Message,
                        confirmText = ev.Request.ConfirmText ?? "确定",
                        cancelText = ev.Request.CancelText ?? "取消",
                        timeoutMs = ev.Request.TimeoutMs,
                        allMatched = ev.AllMatched,
                        elapsedMs = ev.ElapsedMs,
                        variables = MapConfirmVariables(ev.Variables)
                    });
                }
                _webView.CoreWebView2?.PostWebMessageAsJson(json);
            }
            catch { /* 界面不可用时忽略：网关侧仍按期望值判定 */ }
        }

        if (_webView.IsHandleCreated && _webView.InvokeRequired) _webView.BeginInvoke(Push);
        else Push();
    }

    /// <summary>把网关侧的变量快照投影成界面字段（含期望值、比较方式与实测状态）。</summary>
    private static object[] MapConfirmVariables(IReadOnlyList<HumanActionVariableSnapshot>? vars) =>
        (vars ?? Array.Empty<HumanActionVariableSnapshot>()).Select(v => (object)new
        {
            name = v.Name,
            address = v.Address,
            type = v.Type,
            expect = v.Expect,
            compare = v.Compare,
            display = v.Display,
            value = v.Value,
            valid = v.Valid,
            status = v.Status,
            error = v.Error,
            source = v.Source
        }).ToArray();

    /// <summary>把界面上的「取消」转发为网关侧的自动确认中止。</summary>
    private async Task CancelAutoConfirmAsync(string id)
    {
        try
        {
            if (_services is null) return;
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            http.DefaultRequestHeaders.TryAddWithoutValidation("X-ArmDebug-LocalUI", "1");
            using var _ = await http.PostAsync(
                $"{KestrelGatewayHost.LocalUiOrigin}/api/v1/ui/confirm-cancel?id={Uri.EscapeDataString(id)}", null);
        }
        catch { /* 取消失败不影响界面已经关闭 */ }
    }

    private async Task<HumanActionConfirmResult> AwaitHumanConfirmAsync(
        string id, TaskCompletionSource<bool> tcs, int timeoutMs)
    {
        var timeout = Task.Delay(Math.Max(1000, timeoutMs));
        var done = await Task.WhenAny(tcs.Task, timeout);
        if (done == timeout)
        {
            _pendingConfirms.TryRemove(id, out _);
            return new HumanActionConfirmResult(true, true, "timeout");
        }
        var confirmed = await tcs.Task;
        return new HumanActionConfirmResult(confirmed, false, confirmed ? "confirmed" : "cancelled");
    }

    protected override void Dispose(bool disposing)
    {
        // 注意：后台服务（探针/网关）的释放不在这里同步执行。
        // 界面线程上同步等待 Kestrel 停止会与 WebView2 持有的长连接相互等待导致进程退不掉，
        // 统一由 Program.Main 在消息循环退出后释放窗体、再在后台线程有界等待释放服务。
        if (disposing)
        {
            foreach (var key in _pendingConfirms.Keys)
            {
                if (_pendingConfirms.TryRemove(key, out var tcs))
                    tcs.TrySetResult(false);
            }
        }
        base.Dispose(disposing);
    }
}