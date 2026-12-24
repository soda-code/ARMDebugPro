using System.Diagnostics;
using ArmDebugPro.Core.Gateway;
using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--headless", StringComparison.OrdinalIgnoreCase)))
        {
            RunHeadless(args);
            return;
        }

        StartupTrace.Begin();
        ApplicationConfiguration.Initialize();
        StartupTrace.Mark("winforms-initialized");

        var paramStore = new ParameterStore();
        StartupTrace.Mark("params-loaded");

        // 重服务（J-Link DLL 探测与加载、网关、产物解析器）在后台线程构建：
        // 窗口先出，界面初始化与网关启动并行，避免冷启动时长时间灰屏。
        var services = Task.Run(() =>
        {
            StartupTrace.Mark("services-build-start");
            var built = AppServices.Build(paramStore);
            StartupTrace.Mark("services-built");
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