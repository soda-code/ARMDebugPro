using System.Diagnostics;

namespace ArmDebugPro.Desktop;

/// <summary>
/// 启动耗时打点：仅当设置环境变量 <c>ARMDEBUG_TRACE=1</c> 时写入
/// <c>%LOCALAPPDATA%\ARMDebugPro\startup-trace.log</c>，正常使用零开销、零文件。
/// </summary>
internal static class StartupTrace
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly bool Enabled = Environment.GetEnvironmentVariable("ARMDEBUG_TRACE") == "1";
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ARMDebugPro", "startup-trace.log");

    /// <summary>从本次进程启动开始计时，并清空上一次的追迹文件。</summary>
    public static void Begin()
    {
        if (!Enabled) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.WriteAllText(LogPath, $"ARMDebugPro startup trace {DateTime.Now:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}");
        }
        catch { /* 诊断日志写失败不影响启动 */ }
    }

    public static void Mark(string stage)
    {
        if (!Enabled) return;
        try
        {
            File.AppendAllText(LogPath, $"{Clock.ElapsedMilliseconds,5} ms  {stage}{Environment.NewLine}");
        }
        catch { /* 诊断日志写失败不影响启动 */ }
    }
}