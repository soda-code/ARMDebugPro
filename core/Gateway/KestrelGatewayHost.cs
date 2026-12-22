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
    private readonly ConcurrentQueue<object> _auditLogs = new();
    private readonly ConcurrentQueue<object> _rttLogs = new();
    private readonly SerialTerminalService _serial = new();
    private readonly NetTerminalService _net = new();
    private readonly string _bearerToken;
    private readonly string? _sessionDirectory;
    private WebApplication? _app;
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
        string? sessionDirectory = null)
    {
        _params = paramStore;
        _arbiter = arbiter;
        _artifacts = artifacts;
        _svd = svd;
        _flash = flash;
        _rules = rules;
        _sessionDirectory = sessionDirectory;

        _bearerToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        SeedInitialWatchAndRtt();
    }

    /// <summary>
    /// 原子写入 session.json：先写临时文件并收紧 ACL，再替换目标文件，
    /// 避免外部工具读到半截 JSON 或其它 Windows 用户读取明文 Bearer Token。
    /// </summary>
    private void WriteSessionFile(int port)
    {
        try
        {
            var dir = _sessionDirectory;
            if (string.IsNullOrWhiteSpace(dir))
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                dir = Path.Combine(home, ".armdebugpro");
            }
            Directory.CreateDirectory(dir);
            var sessionPath = Path.Combine(dir, "session.json");
            var tmpPath = sessionPath + ".tmp";
            var payload = JsonSerializer.Serialize(new
            {
                endpoint = $"http://127.0.0.1:{port}",
                wsEndpoint = $"ws://127.0.0.1:{port}/ws/stream",
                mcpEndpoint = $"http://127.0.0.1:{port}/mcp",
                token = _bearerToken,
                pid = Environment.ProcessId,
                startedAt = DateTimeOffset.UtcNow
            }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(tmpPath, payload);
            HardenSessionFileAcl(tmpPath);
            File.Move(tmpPath, sessionPath, overwrite: true);
            HardenSessionFileAcl(sessionPath);
        }
        catch { /* ignore session file write issues */ }
    }

    private static void HardenSessionFileAcl(string path)
    {
        if (!OperatingSystem.IsWindows()) return;
        try { ApplyWindowsSessionAcl(path); }
        catch { /* 权限收紧失败不阻断网关启动，保持原继承 ACL */ }
    }

    [SupportedOSPlatform("windows")]
    private static void ApplyWindowsSessionAcl(string path)
    {
        var currentUser = WindowsIdentity.GetCurrent().User;
        if (currentUser is null) return;

        var security = new FileSecurity();
        security.SetOwner(currentUser);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            currentUser, FileSystemRights.FullControl, AccessControlType.Allow));
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        security.AddAccessRule(new FileSystemAccessRule(
            system, FileSystemRights.FullControl, AccessControlType.Allow));
        new FileInfo(path).SetAccessControl(security);
    }

    private void SeedInitialWatchAndRtt()
    {
        // 监控列表与 RTT 日志一律来自真实目标：启动时不再注入任何演示变量/日志
        _auditLogs.Enqueue(new { ts = DateTime.Now.ToString("HH:mm:ss.fff"), source = "System", level = "INFO", message = "Kestrel local gateway starting." });
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        // 优先生效 gateway.port；端口被占用（多开/其它程序）时回退到系统分配的空闲端口。
        // 注意：每次尝试都创建新的 WebApplication，失败实例必须释放，避免 Kestrel 内部资源残留。
        async Task<int> StartOnPortAsync(int port)
        {
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel(opt => opt.Listen(IPAddress.Loopback, port));

            var app = builder.Build();
            try
            {
                app.UseWebSockets();

                // Security middleware: Block cross-site Origin (allow embedded WebView2 virtual host) & enforce Bearer Token
                app.Use(async (ctx, next) =>
                {
                    var origin = ctx.Request.Headers.Origin.ToString();
                    if (!string.IsNullOrEmpty(origin))
                    {
                        if (origin.Equals(LocalUiOrigin, StringComparison.OrdinalIgnoreCase))
                        {
                            ctx.Response.Headers.AccessControlAllowOrigin = origin;
                            ctx.Response.Headers.AccessControlAllowHeaders = "Authorization, Content-Type, X-ArmDebug-LocalUI";
                            ctx.Response.Headers.AccessControlAllowMethods = "GET, POST, PATCH, DELETE, OPTIONS";
                            if (HttpMethods.IsOptions(ctx.Request.Method))
                            {
                                ctx.Response.StatusCode = 204;
                                return;
                            }
                        }
                        else
                        {
                            ctx.Response.StatusCode = 403;
                            await ctx.Response.WriteAsJsonAsync(ApiEnvelope<object?>.Fail(
                                ErrorCodes.SecurityModeRestricted, "Cross-origin browser requests are blocked.", _params.SecurityMode));
                            return;
                        }
                    }

                    bool isLocalUi = ctx.Request.Headers.ContainsKey("X-ArmDebug-LocalUI") ||
                                     origin.Equals(LocalUiOrigin, StringComparison.OrdinalIgnoreCase);

                    if (!isLocalUi && ctx.Request.Path.StartsWithSegments("/api"))
                    {
                        var auth = ctx.Request.Headers.Authorization.ToString();
                        if (auth != $"Bearer {_bearerToken}")
                        {
                            ctx.Response.StatusCode = 401;
                            await ctx.Response.WriteAsJsonAsync(ApiEnvelope<object?>.Fail(
                                ErrorCodes.SecurityModeRestricted, "Missing or invalid Bearer token.", _params.SecurityMode));
                            return;
                        }
                    }

                    await next();
                });

                MapEndpoints(app);
                await app.StartAsync(ct);

                var addresses = app.Services.GetRequiredService<IServer>()
                    .Features.Get<IServerAddressesFeature>()?.Addresses;
                var bound = addresses?.Select(a => Uri.TryCreate(a, UriKind.Absolute, out var u) ? u.Port : 0)
                    .FirstOrDefault(p => p > 0) ?? port;
                _app = app;
                return bound;
            }
            catch
            {
                await app.DisposeAsync();
                throw;
            }
        }

        int preferredPort = _params.Get("gateway.port", 5080);
        try
        {
            _boundPort = await StartOnPortAsync(preferredPort);
        }
        catch (IOException)
        {
            _boundPort = await StartOnPortAsync(0); // 动态空闲端口回退
        }

        WriteSessionFile(_boundPort);
        _auditLogs.Enqueue(new
        {
            ts = DateTime.Now.ToString("HH:mm:ss.fff"),
            source = "System",
            level = "INFO",
            message = $"Kestrel local gateway listening on 127.0.0.1:{_boundPort}."
        });

        // 启动即恢复上次的编译产物：符号表在连接前就绪，变量监控/符号搜索无需用户再点一次。
        // 大 ELF 的 DWARF 解析可能耗时数百毫秒到数秒，放到后台线程，避免阻塞网关就绪与首屏。
        _ = Task.Run(AutoLoadSavedArtifacts);
    }

    /// <summary>
    /// 按参数里保存的 symbols.elfPath / symbols.mapPath 自动加载编译产物（.elf/.axf/.out/.map）。
    /// 失败只记日志，不影响网关启动。
    /// </summary>
    private void AutoLoadSavedArtifacts()
    {
        try
        {
            string? elf = ResolveArtifactPath(_params.Get("symbols.elfPath", string.Empty));
            string? map = ResolveArtifactPath(_params.Get("symbols.mapPath", string.Empty));
            if (elf is null && map is null) return;

            var (ok, summary, err, _) = elf is not null
                ? _artifacts.LoadArtifact(elf, 0, null, map)
                : _artifacts.LoadArtifact(map!, 0);

            _auditLogs.Enqueue(new
            {
                ts = DateTime.Now.ToString("HH:mm:ss.fff"),
                source = "System",
                level = ok ? "INFO" : "WARN",
                message = ok
                    ? $"自动加载编译产物 {Path.GetFileName(elf ?? map!)}（{summary!.Format}，{summary.SymbolCount} 个符号）"
                    : $"自动加载编译产物失败：{err}"
            });
        }
        catch (Exception ex)
        {
            _auditLogs.Enqueue(new
            {
                ts = DateTime.Now.ToString("HH:mm:ss.fff"),
                source = "System",
                level = "WARN",
                message = "自动加载编译产物异常：" + ex.Message
            });
        }
    }

    // 相对路径按「exe 目录 → 当前工作目录」依次解析；也接受直接给出的绝对路径
    private static string? ResolveArtifactPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        try
        {
            if (File.Exists(raw)) return Path.GetFullPath(raw);
            foreach (var root in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                var full = Path.GetFullPath(Path.Combine(root, raw));
                if (File.Exists(full)) return full;
            }
        }
        catch
        {
            // 非法路径字符等，忽略
        }
        return null;
    }

    // 内存区域命名：与 RouteAddress 的地址路由一致，外部 SRAM / SDRAM 单独点名，便于界面显示
    private static string DescribeMemoryRegion(ulong addr)
    {
        if (addr >= 0x90000000UL && addr < 0xA0000000UL) return "External QSPI Flash (XIP)";
        if (addr >= 0x60000000UL && addr < 0x70000000UL) return "External SRAM/SDRAM (FMC bank1)";
        if (addr >= 0x70000000UL && addr < 0x90000000UL) return "External SDRAM/PSRAM (FMC bank2)";
        if (addr >= 0xC0000000UL) return "External SDRAM (FMC bank2 alias)";
        if (addr >= 0x20000000UL && addr < 0x40000000UL) return "Internal SRAM";
        if (addr >= 0x08000000UL && addr < 0x10000000UL) return "Internal Flash";
        return "Memory";
    }

    // 扫描 SEGGER 安装目录下的版本化目录（JLink_V970 / JLink 等），按名称倒序 = 新版本优先
    private static IReadOnlyList<string> EnumerateSegerDllDirs()
    {
        var list = new List<string>();
        foreach (var root in new[] { @"C:\Program Files\SEGGER", @"C:\Program Files (x86)\SEGGER" })
        {
            try
            {
                if (!Directory.Exists(root)) continue;
                foreach (var dir in Directory.EnumerateDirectories(root, "JLink*")
                             .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    if (File.Exists(Path.Combine(dir, "JLink_x64.dll")) || File.Exists(Path.Combine(dir, "JLinkARM.dll")))
                        list.Add(dir);
                }
            }
            catch
            {
                // 目录不可枚举时忽略
            }
        }
        return list;
    }

    private static string ArmRegName(int index) => index switch
    {
        15 => "PC (R15)",
        >= 0 and <= 12 => $"R{index}",
        _ => $"reg[{index}]"
    };

    private static bool TryParseAddress(string? raw, out ulong address)
    {
        address = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var text = raw.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) text = text[2..];
        return ulong.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out address);
    }

    // 允许 "0x..." / 十进制 / 纯十六进制串（如 "58020000"）三种写法
    private static bool TryParseNumber(string? raw, out ulong value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var text = raw.Trim().Replace("_", "").Replace(" ", "");
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(text[2..], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value);
        if (ulong.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value)) return true;
        return text.All(Uri.IsHexDigit) &&
               ulong.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static uint widthMask(int width) => width switch { 1 => 0x000000FFu, 2 => 0x0000FFFFu, _ => 0xFFFFFFFFu };

    // 统一读一个 1/2/4 字节寄存器（内存映射空间都用 ReadMemory 实现）
    private (bool Ok, uint Value, byte[] Bytes, string? Error) ReadRegisterWord(ulong address, int width, int coreIndex)
    {
        var (ok, data, err) = _arbiter.Backend.ReadMemory(address, width, coreIndex);
        if (!ok || data.Length < width)
            return (false, 0, Array.Empty<byte>(), err ?? ErrorCodes.RegisterReadFailed);
        uint value = width switch
        {
            1 => data[0],
            2 => BitConverter.ToUInt16(data, 0),
            _ => BitConverter.ToUInt32(data, 0)
        };
        return (true, value, data, null);
    }

    // SVD 语义定位：外设名 + 寄存器名 → 绝对地址（外部 .svd 或内置族经 /svd/peripherals 载入后才可用）
    private bool TryResolveSvdRegister(string? periphName, string? regName, out ulong address)
    {
        address = 0;
        if (string.IsNullOrWhiteSpace(periphName) || string.IsNullOrWhiteSpace(regName)) return false;
        var periph = _svd.LoadedPeripherals.FirstOrDefault(p => string.Equals(p.Name, periphName, StringComparison.OrdinalIgnoreCase));
        if (periph is null) return false;
        var reg = periph.Registers.FirstOrDefault(r => string.Equals(r.Name, regName, StringComparison.OrdinalIgnoreCase));
        if (reg is null) return false;
        address = periph.BaseAddress + reg.Offset;
        return true;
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
    }


    public async ValueTask DisposeAsync()
    {
        try { _serial.Dispose(); } catch { /* ignore */ }
        try { _net.Dispose(); } catch { /* ignore */ }
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
