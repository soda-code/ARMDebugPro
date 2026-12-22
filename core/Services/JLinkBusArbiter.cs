using System.Diagnostics;

namespace ArmDebugPro.Core.Services;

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
