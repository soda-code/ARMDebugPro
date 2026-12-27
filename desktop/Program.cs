using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using ArmDebugPro.Core.Gateway;
using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Desktop;

internal static class Program
{
    private const string SingleInstanceMutexName = @"Local\ARMDebugPro.SingleInstance";
    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [STAThread]
    private static void Main(string[] args)
    {
        // 单实例保护：两个实例会各自监听端口并互相覆盖 session.json，
        // 外部脚本可能把请求发到另一个（被遮挡或无窗口的）实例上，表现为「该弹框却看不到」。
        bool headless = args.Any(a => string.Equals(a, "--headless", StringComparison.OrdinalIgnoreCase));
        using var instanceLock = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            if (headless)
                Console.WriteLine("[ARMDebugPro] 已有实例在运行，直接复用其网关；本次不再启动新进程。");
            else
                ActivateExistingWindow();
            return;
        }

        if (headless)
        {
            RunHeadless(args);
            return;
        }

        StartupTrace.Begin();
        ApplicationConfiguration.Initialize();
        StartupTrace.Mark("winforms-initialized");

        var paramStore = new ParameterStore();
        StartupTrace.Mark("params-loaded");

        // 重服务（J-Link DLL 探测与加载、网关、产物解析器）在后台线程构建，并就地启动网关：
        // 端口监听不再等 WebView2 / Chromium 就绪，外部脚本与前端首个请求能更早拿到响应。
        var services = Task.Run(() =>
        {
            StartupTrace.Mark("services-build-start");
            var built = AppServices.Build(paramStore);
            StartupTrace.Mark("services-built");
            built.Gateway.StartAsync().GetAwaiter().GetResult();
            StartupTrace.Mark("gateway-started");
            return built;
        });

        var form = new MainForm(services);
        StartupTrace.Mark("form-constructed");

        Application.Run(form);
        StartupTrace.Mark("message-loop-exited");

        // 先释放窗口与 WebView2（关闭渲染进程及其到网关的长连接），再释放后台服务。
        // 服务释放在后台线程进行且有界等待：界面线程同步等待 Kestrel 停止会被 WebView2
        // 持有的 /ws/stream 长连接卡住，导致点击 X 后进程退不掉。
        try { form.Dispose(); } catch { /* 关闭期异常不阻断退出 */ }
        try
        {
            var disposeTask = Task.Run(() =>
            {
                try
                {
                    if (services.Wait(3000) && services.Status == TaskStatus.RanToCompletion)
                        services.Result.Dispose();
                }
                catch { /* 关闭期异常不阻断退出 */ }
            });
            if (!disposeTask.Wait(TimeSpan.FromSeconds(5)))
                StartupTrace.Mark("services-dispose-timeout");
        }
        catch { /* 关闭期异常不阻断退出 */ }
        StartupTrace.Mark("process-exit");
        // 兜底：即使仍有非后台线程（如 J-Link 原生线程）未结束也确保进程退出
        Environment.Exit(0);
    }

    /// <summary>已有 GUI 实例时把它的主窗口带到前台，避免用户在第二个（空的）实例上操作。</summary>
    private static void ActivateExistingWindow()
    {
        try
        {
            foreach (var proc in Process.GetProcessesByName("ARMDebugPro"))
            {
                if (proc.Id == Environment.ProcessId) continue;
                var hwnd = proc.MainWindowHandle;
                if (hwnd == IntPtr.Zero) continue;
                ShowWindow(hwnd, SwRestore);
                SetForegroundWindow(hwnd);
                return;
            }
        }
        catch { /* 激活失败直接退出，不影响已有实例 */ }
    }

    /// <summary>
    /// 无窗口常驻模式：不起 WinForms / WebView2，由 Kestrel 直接托管内嵌前端并提供 API；
    /// 加 --open-browser 时自动用系统浏览器打开界面（适合 CI、无桌面环境或省内存场景）。
    /// </summary>
    private static void RunHeadless(string[] args)
    {
        StartupTrace.Begin();
        var paramStore = new ParameterStore();
        var webRoot = WebAssets.ExtractToVersionedFolder();
        using var services = AppServices.Build(paramStore, webRoot);
        services.Gateway.StartAsync().GetAwaiter().GetResult();
        StartupTrace.Mark("headless-gateway-started");

        var url = $"http://127.0.0.1:{services.Gateway.Port}/index.html?port={services.Gateway.Port}";
        if (args.Any(a => string.Equals(a, "--open-browser", StringComparison.OrdinalIgnoreCase)))
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* 无默认浏览器时忽略，API 仍可用 */ }
        }

        using var stop = new ManualResetEventSlim(false);
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Set(); };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => stop.Set();
        stop.Wait();
    }
}

/// <summary>后台构建的核心服务集合；由 <see cref="MainForm"/> 在关闭时统一释放。</summary>
internal sealed class AppServices : IDisposable
{
    private AppServices(JLinkBusArbiter arbiter, BuildArtifactParserEngine artifacts, KestrelGatewayHost gateway)
    {
        Arbiter = arbiter;
        Artifacts = artifacts;
        Gateway = gateway;
    }

    public JLinkBusArbiter Arbiter { get; }
    public BuildArtifactParserEngine Artifacts { get; }
    public KestrelGatewayHost Gateway { get; }

    public static AppServices Build(ParameterStore paramStore, string? staticWebRoot = null)
    {
        var arbiter = new JLinkBusArbiter(paramStore);
        var artifacts = new BuildArtifactParserEngine(paramStore);
        var svd = new SvdDynamicLoader();
        var flash = new FlashProgrammerEngine(paramStore, arbiter);
        var rules = new EdgeRuleEngine();
        var gateway = new KestrelGatewayHost(paramStore, arbiter, artifacts, svd, flash, rules,
            staticWebRoot: staticWebRoot);
        return new AppServices(arbiter, artifacts, gateway);
    }

    public void Dispose()
    {
        try { Gateway.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { /* 关闭期异常不阻断退出 */ }
        try { Artifacts.Dispose(); } catch { /* ignore */ }
        try { Arbiter.Dispose(); } catch { /* ignore */ }
    }
}