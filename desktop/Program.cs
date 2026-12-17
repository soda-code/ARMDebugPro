using ArmDebugPro.Core.Gateway;
using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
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

        using var form = new MainForm(services);
        StartupTrace.Mark("form-constructed");

        Application.Run(form);
        StartupTrace.Mark("message-loop-exited");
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

    public static AppServices Build(ParameterStore paramStore)
    {
        var arbiter = new JLinkBusArbiter(paramStore);
        var artifacts = new BuildArtifactParserEngine(paramStore);
        var svd = new SvdDynamicLoader();
        var flash = new FlashProgrammerEngine(paramStore, arbiter);
        var rules = new EdgeRuleEngine();
        var gateway = new KestrelGatewayHost(paramStore, arbiter, artifacts, svd, flash, rules);
        return new AppServices(arbiter, artifacts, gateway);
    }

    public void Dispose()
    {
        try { Gateway.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { /* 关闭期异常不阻断退出 */ }
        try { Artifacts.Dispose(); } catch { /* ignore */ }
        try { Arbiter.Dispose(); } catch { /* ignore */ }
    }
}