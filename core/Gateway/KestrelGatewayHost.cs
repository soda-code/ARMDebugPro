using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ArmDebugPro.Core.Models;
using ArmDebugPro.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArmDebugPro.Core.Gateway;

public sealed record WatchedSymbolField(
    string Path,
    ulong Address,
    string DataType,
    string Offset,
    int ByteSize = 4,
    int BitOffset = 0,
    int BitWidth = 0);

public sealed record WatchedSymbolItem(
    string Path,
    ulong Address,
    string SourceType,
    string DataType,
    int ByteSize,
    int BitOffset,
    int BitWidth,
    string Color,
    bool PlotEnabled,
    int CoreIndex = 0,
    string ExposeToSkill = "ReadOnly",
    double? MinValue = null,
    double? MaxValue = null,
    bool IsComposite = false,
    IReadOnlyList<WatchedSymbolField>? Fields = null);

/// <summary>一条 RTT 终端日志。字段名固定小写，保持与前端既有契约一致。</summary>
public sealed record RttLogEntry(
    [property: JsonPropertyName("seq")] long Seq,
    [property: JsonPropertyName("ts")] string Ts,
    [property: JsonPropertyName("ch")] int Ch,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("text")] string Text);

public sealed partial class KestrelGatewayHost : IAsyncDisposable
{
    /// <summary>
    /// 内嵌 WebView2 页面的虚拟主机名。必须避开 <c>.local</c>：
    /// Chromium 对 <c>*.local</c> 会先做 mDNS/LLMNR 解析，子资源请求要等约 2 s 超时才回落到
    /// <c>SetVirtualHostNameToFolderMapping</c>，首屏因此被拖慢到 2 s 以上；
    /// <c>.test</c> 是 RFC 6761 保留域，不会产生真实查询。
    /// </summary>
    public const string LocalUiHost = "armdebugpro.test";

    /// <summary>内嵌页面所在 Origin，用于网关 CORS 与本地 UI 鉴权判定。</summary>
    public const string LocalUiOrigin = "https://" + LocalUiHost;

    /// <summary>产品版本号，取自程序集 InformationalVersion（V1.0.03.R）。</summary>
    public static string ProductVersion { get; } =
        (Assembly.GetEntryAssembly() ?? typeof(KestrelGatewayHost).Assembly)
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "V1.0.03.R";

    private readonly ParameterStore _params;
    private readonly JLinkBusArbiter _arbiter;
    private readonly BuildArtifactParserEngine _artifacts;
    private readonly SvdDynamicLoader _svd;
    private readonly FlashProgrammerEngine _flash;
    private readonly EdgeRuleEngine _rules;
    private readonly ConcurrentDictionary<string, WatchedSymbolItem> _watchList = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<(DateTime Ts, double Ms)> _snapSamples = new();
    private readonly ConcurrentQueue<(DateTime Ts, uint Tick)> _mcuTickSamples = new();
    private long _snapCount;
    private long _lastCoalescedBatchCount;
    private long _lastRawVariableCount;
    // 审计与 RTT 日志必须封顶：两者都是「只增不减」的队列，长时间运行或自动化测试高频调用时
    // 会让进程内存单调上升。限制条数后内存占用与运行时长解耦。
    private const int MaxAuditLogs = 500;
    private const int MaxRttLogs = 5000;
    private readonly ConcurrentQueue<object> _auditLogs = new();
    private readonly ConcurrentQueue<RttLogEntry> _rttLogs = new();
    private readonly SerialTerminalService _serial = new();
    private readonly NetTerminalService _net = new();
    private readonly string _bearerToken;
    private readonly string? _sessionDirectory;
    private readonly string? _staticWebRoot;
    private WebApplication? _app;
    private readonly CancellationTokenSource _shutdownCts = new();
    private int _boundPort;
    private long _rttSeq = 1;

    private static readonly string[] Palette = { "#2563EB", "#059669", "#D97706", "#DC2626", "#7C3AED", "#0891B2" };

    public string BearerToken => _bearerToken;
    public int Port => _boundPort > 0 ? _boundPort : _params.Get("gateway.port", 5080);

    public KestrelGatewayHost(
        ParameterStore paramStore,
        JLinkBusArbiter arbiter,
        BuildArtifactParserEngine artifacts,
        SvdDynamicLoader svd,
        FlashProgrammerEngine flash,
        EdgeRuleEngine rules,
        string? sessionDirectory = null,
        string? staticWebRoot = null)
    {
        _params = paramStore;
        _arbiter = arbiter;
        _artifacts = artifacts;
        _svd = svd;
        _flash = flash;
        _rules = rules;
        _sessionDirectory = sessionDirectory;
        _staticWebRoot = staticWebRoot;

        _bearerToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        SeedInitialWatchAndRtt();
    }

    /// <summary>

private void SeedInitialWatchAndRtt()
    {
        // 监控列表与 RTT 日志一律来自真实目标：启动时不再注入任何演示变量/日志
        AddAuditLog(new { ts = DateTime.Now.ToString("HH:mm:ss.fff"), source = "System", level = "INFO", message = "Kestrel local gateway starting." });
    }

    /// <summary>审计日志入队并按上限裁剪，只保留最新 MaxAuditLogs 条。</summary>
    private void AddAuditLog(object entry)
    {
        _auditLogs.Enqueue(entry);
        while (_auditLogs.Count > MaxAuditLogs) _auditLogs.TryDequeue(out _);
    }

    /// <summary>RTT 日志入队并按上限裁剪，只保留最新 MaxRttLogs 条。</summary>
    private void AddRttLog(RttLogEntry entry)
    {
        _rttLogs.Enqueue(entry);
        while (_rttLogs.Count > MaxRttLogs) _rttLogs.TryDequeue(out _);
    }

    private bool IsLocalUi(HttpContext ctx) =>
        ctx.Request.Headers.ContainsKey("X-ArmDebug-LocalUI") ||
        ctx.Request.Headers.Origin.ToString().Equals(LocalUiOrigin, StringComparison.OrdinalIgnoreCase);

    private IResult Ok(object data) => Results.Json(ApiEnvelope<object>.Success(data, _params.SecurityMode));

    private IResult Fail(int status, string code, string msg) =>
        Results.Json(ApiEnvelope<object?>.Fail(code, msg, _params.SecurityMode), statusCode: status);

    private IResult FailRegRead(string? err)
    {
        if (err == "TARGET_DISCONNECTED") return Fail(409, err, "探针未连接：请先连接 J-Link。");
        if (err == "FLASH_EXCLUSIVE_BUSY") return Fail(409, err, "烧录会话占用中，暂不可读寄存器。");
        return Fail(409, ErrorCodes.RegisterReadFailed, err ?? "寄存器读取失败。");
    }

    private IResult FailRegWrite(string? err)
    {
        if (err == "TARGET_DISCONNECTED") return Fail(409, err, "探针未连接：请先连接 J-Link。");
        if (err == "FLASH_EXCLUSIVE_BUSY") return Fail(409, err, "烧录会话占用中，暂不可写寄存器。");
        return Fail(409, ErrorCodes.RegisterWriteFailed, err ?? "寄存器写入失败。");
    }

    /// <summary>注册全部 HTTP/WebSocket 端点；各领域实现位于同名 partial 文件。</summary>
    private void MapEndpoints(WebApplication app)
    {
        MapParamProbeEndpoints(app);
        MapFlashArtifactEndpoints(app);
        MapTerminalEndpoints(app);
        MapWatchEndpoints(app);
        MapPeripheralMemoryEndpoints(app);
        MapRealtimeEndpoints(app);
        MapUserConfirmEndpoints(app);
    }


    public async ValueTask DisposeAsync()
    {
        try { _serial.Dispose(); } catch { /* ignore */ }
        try { _net.Dispose(); } catch { /* ignore */ }
        // 通知所有长连接（/ws/stream 等）立即退出，避免 Kestrel 优雅停止一直等待连接关闭
        try { _shutdownCts.Cancel(); } catch { /* ignore */ }
        if (_app is not null)
        {
            // 优雅停止限时 2 秒；超时后直接进入 DisposeAsync 强制释放，确保关闭流程有界
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try { await _app.StopAsync(cts.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { /* 超时强制释放 */ }
            catch { /* 关闭期异常不阻断退出 */ }
            try { await _app.DisposeAsync().ConfigureAwait(false); }
            catch { /* 关闭期异常不阻断退出 */ }
        }
    }
}
