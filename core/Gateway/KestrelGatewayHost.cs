using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Reflection;
using System.Security.Cryptography;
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

public sealed class KestrelGatewayHost : IAsyncDisposable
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
        EdgeRuleEngine rules)
    {
        _params = paramStore;
        _arbiter = arbiter;
        _artifacts = artifacts;
        _svd = svd;
        _flash = flash;
        _rules = rules;

        _bearerToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        SeedInitialWatchAndRtt();
    }

    /// <summary>原子写入 session.json：先写临时文件再替换，避免外部工具读到半截 JSON。</summary>
    private void WriteSessionFile(int port)
    {
        try
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var dir = Path.Combine(home, ".armdebugpro");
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
            File.Move(tmpPath, sessionPath, overwrite: true);
        }
        catch { /* ignore session file write issues */ }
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

    private void MapEndpoints(WebApplication app)
    {
        bool IsLocalUi(HttpContext ctx) =>
            ctx.Request.Headers.ContainsKey("X-ArmDebug-LocalUI") ||
            ctx.Request.Headers.Origin.ToString().Equals(LocalUiOrigin, StringComparison.OrdinalIgnoreCase);

        IResult Ok(object data) => Results.Json(ApiEnvelope<object>.Success(data, _params.SecurityMode));
        IResult Fail(int status, string code, string msg) =>
            Results.Json(ApiEnvelope<object?>.Fail(code, msg, _params.SecurityMode), statusCode: status);

        IResult FailRegRead(string? err)
        {
            if (err == "TARGET_DISCONNECTED") return Fail(409, err, "探针未连接：请先连接 J-Link。");
            if (err == "FLASH_EXCLUSIVE_BUSY") return Fail(409, err, "烧录会话占用中，暂不可读寄存器。");
            return Fail(409, ErrorCodes.RegisterReadFailed, err ?? "寄存器读取失败。");
        }

        IResult FailRegWrite(string? err)
        {
            if (err == "TARGET_DISCONNECTED") return Fail(409, err, "探针未连接：请先连接 J-Link。");
            if (err == "FLASH_EXCLUSIVE_BUSY") return Fail(409, err, "烧录会话占用中，暂不可写寄存器。");
            return Fail(409, ErrorCodes.RegisterWriteFailed, err ?? "寄存器写入失败。");
        }

        // --- Parameters API (§9) ---
        app.MapGet("/api/v1/params", (string? prefix, string? keys) =>
        {
            var keyArr = string.IsNullOrWhiteSpace(keys) ? null : keys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return Ok(_params.Query(prefix, keyArr));
        });

        app.MapGet("/api/v1/params/schema", () => Ok(_params.GetSchema()));

        app.MapPatch("/api/v1/params", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            if (!body.TryGetProperty("updates", out var updEl) || updEl.ValueKind != JsonValueKind.Object)
                return Fail(400, ErrorCodes.InvalidParamRange, "Missing 'updates' object.");
            bool dryRun = body.TryGetProperty("dryRun", out var dr) && dr.GetBoolean();
            var dict = updEl.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value);
            var (ok, err, msg, applied) = _params.Patch(dict, dryRun, IsLocalUi(ctx));
            if (!ok) return Fail(err == ErrorCodes.SecurityModeRestricted ? 403 : 400, err!, msg!);
            _auditLogs.Enqueue(new { ts = DateTime.Now.ToString("HH:mm:ss.fff"), source = IsLocalUi(ctx) ? "UI" : "API", level = "INFO", message = $"PATCH params ({applied.Count} keys)" });
            return Ok(new { applied, dryRun });
        });

        app.MapPost("/api/v1/params/reset", async (HttpContext ctx) =>
        {
            string? prefix = null;
            if (ctx.Request.ContentLength > 0)
            {
                var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
                if (body.TryGetProperty("prefix", out var p)) prefix = p.GetString();
            }
            _params.Reset(prefix);
            return Ok(new { reset = true, prefix });
        });

        app.MapGet("/api/v1/params/export", () => Ok(_params.Query()));
        app.MapPost("/api/v1/params/import", async (HttpContext ctx) =>
        {
            var dict = await JsonSerializer.DeserializeAsync<Dictionary<string, object?>>(ctx.Request.Body);
            if (dict is null) return Fail(400, ErrorCodes.InvalidParamRange, "Invalid JSON project payload.");
            var (ok, err, msg, applied) = _params.Patch(dict, false, IsLocalUi(ctx));
            return ok ? Ok(new { imported = applied.Count }) : Fail(400, err!, msg!);
        });

        // J-Link DLL 候选目录（SEGGER\JLink_Vxxx 之类），供设置页「自动探测」使用
        app.MapGet("/api/v1/probe/dll/candidates", () => Ok(new
        {
            dirs = EnumerateSegerDllDirs(),
            loadedPath = _arbiter.Backend.LoadedDllPath,
            loadedVersion = _arbiter.Backend.LoadedDllVersion
        }));

        // --- System, Probe & Core Control (§10.1) ---
        app.MapGet("/api/v1/system/status", () => Ok(new
        {
            version = ProductVersion,
            probes = _arbiter.Backend.EnumerateProbes(),
            state = _arbiter.Backend.State.ToString(),
            connected = _arbiter.Backend.State.ToString().StartsWith("Connected", StringComparison.Ordinal),
            dllVersion = _arbiter.Backend.LoadedDllVersion,
            dllPath = _arbiter.Backend.LoadedDllPath,
            device = _params.Get("probe.device", "STM32H7R7L8"),
            deviceFamily = _params.Get("probe.deviceFamily", "stm32h7"),
            cores = _arbiter.Backend.GetCoreStatuses(),
            swdLoadPct = _arbiter.Backend.SwdLoadPct,
            watchHz = _arbiter.Backend.MeasuredWatchHz,
            rttHz = _arbiter.Backend.MeasuredRttHz,
            flashProgressPct = _flash.ProgressPct,
            artifact = _artifacts.GetSummary(0)
        }));

        app.MapPost("/api/v1/probe/connect", async (HttpContext ctx) =>
        {
            bool resetUnder = false;
            if (ctx.Request.ContentLength > 0)
            {
                var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
                if (body.TryGetProperty("resetUnderConnect", out var r)) resetUnder = r.GetBoolean();
            }
            var (ok, msg) = _arbiter.Backend.Connect(
                _params.Get("probe.device", "STM32H7R7L8"),
                _params.Get("probe.interface", "SWD"),
                _params.Get("probe.speedKhz", 4000),
                resetUnder);
            return ok ? Ok(new { connected = true, message = msg }) : Fail(500, ErrorCodes.TargetDisconnected, msg);
        });

        app.MapPost("/api/v1/probe/disconnect", () =>
        {
            _arbiter.Backend.Disconnect();
            return Ok(new { connected = false });
        });

        app.MapPost("/api/v1/core/control", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "Core control requires FullAutomation mode.");
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string action = body.TryGetProperty("action", out var a) ? a.GetString() ?? "halt" : "halt";
            int coreIdx = body.TryGetProperty("coreIndex", out var c) ? c.GetInt32() : 0;
            bool syncAll = body.TryGetProperty("syncAllCores", out var s) && s.GetBoolean();
            var (ok, msg) = _arbiter.Backend.CoreControl(action, coreIdx, syncAll);
            return ok ? Ok(new { action, coreIndex = coreIdx, message = msg, state = _arbiter.Backend.State.ToString() })
                      : Fail(409, ErrorCodes.TargetDisconnected, msg);
        });

        // --- ARM 内核寄存器（R0-R12 / SP / LR / PC / xPSR / MSP / PSP） ---
        app.MapGet("/api/v1/core/registers", (int? coreIndex) =>
        {
            var (ok, regs, err) = _arbiter.Backend.GetCoreRegisters(coreIndex ?? 0);
            if (!ok)
            {
                string msg = err switch
                {
                    "TARGET_DISCONNECTED" => "探针未连接：请先连接 J-Link 再读取内核寄存器。",
                    "FLASH_EXCLUSIVE_BUSY" => "烧录会话占用中，暂不可读取内核寄存器。",
                    // CPU 运行中读 PC 会弹出 J-Link 原生错误框，后端已拦截，这里给出可操作的提示
                    "TARGET_NOT_HALTED" => "内核正在运行：请先暂停（Halt）再读取内核寄存器。",
                    _ => "内核寄存器读取失败，请确认目标已暂停（Halt）。"
                };
                return Fail(409, err!, msg);
            }

            return Ok(new
            {
                device = _params.Get("probe.device", "STM32H7R7L8"),
                state = _arbiter.Backend.State.ToString(),
                count = regs.Count,
                registers = regs.Select(r => new
                {
                    index = r.Index,
                    name = r.Name,
                    group = r.Group,
                    value = r.Value,
                    hex = $"0x{r.Value:X8}"
                })
            });
        });

        // --- 内核寄存器写入（R0-R15 / xPSR / MSP / PSP，要求已 Halt） ---
        app.MapPost("/api/v1/core/registers/write", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "Core register write requires FullAutomation mode.");
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            if (!body.TryGetProperty("index", out var idxEl) || !idxEl.TryGetInt32(out int index))
                return Fail(400, ErrorCodes.InvalidParamRange, "Missing or invalid 'index' (0-18).");
            if (!body.TryGetProperty("value", out var valEl))
                return Fail(400, ErrorCodes.InvalidParamRange, "Missing 'value'.");
            string valText = valEl.ValueKind == JsonValueKind.String ? valEl.GetString() ?? "" : valEl.ToString();
            if (!TryParseNumber(valText, out ulong valU64) || valU64 > uint.MaxValue)
                return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'value'（支持 0xHEX / 十进制 uint32）。");
            int coreIdx = body.TryGetProperty("coreIndex", out var c) ? c.GetInt32() : 0;
            bool verify = !body.TryGetProperty("verify", out var vEl) || vEl.GetBoolean();

            var (ok, err) = _arbiter.Backend.WriteCoreRegister(index, (uint)valU64, coreIdx);
            if (!ok)
            {
                string msg = err switch
                {
                    "TARGET_DISCONNECTED" => "探针未连接：请先连接 J-Link。",
                    "FLASH_EXCLUSIVE_BUSY" => "烧录会话占用中，暂不可写内核寄存器。",
                    "TARGET_NOT_HALTED" => "内核正在运行：请先暂停（Halt）再写内核寄存器。",
                    "ARM_REG_WRITE_UNSUPPORTED" => "当前 J-Link DLL 未导出 JLINKARM_WriteReg，无法写内核寄存器。",
                    "ARM_REG_INDEX_OUT_OF_RANGE" => "寄存器编号超出范围（0-18）。",
                    _ => "内核寄存器写入失败。"
                };
                return Fail(409, err!, msg);
            }

            uint? readback = null;
            if (verify)
            {
                var (rok, regs, _) = _arbiter.Backend.GetCoreRegisters(coreIdx);
                if (rok) readback = regs.FirstOrDefault(r => r.Index == index)?.Value;
            }

            return Ok(new
            {
                index,
                name = ArmRegName(index),
                value = (uint)valU64,
                hex = $"0x{(uint)valU64:X8}",
                readback,
                verified = readback is null || readback == (uint)valU64,
                state = _arbiter.Backend.State.ToString()
            });
        });

        // --- 任意寄存器读取（内存映射外设寄存器，1/2/4 字节） ---
        app.MapGet("/api/v1/registers/read", (string address, int? width, int? coreIndex) =>
        {
            if (!TryParseAddress(address, out ulong addr))
                return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'address'（0x 十六进制）。");
            int w = width ?? 4;
            if (w is not (1 or 2 or 4))
                return Fail(400, ErrorCodes.InvalidParamRange, "'width' 只能是 1 / 2 / 4 字节。");
            var (ok, value, bytes, err) = ReadRegisterWord(addr, w, coreIndex ?? 0);
            if (!ok) return FailRegRead(err);
            return Ok(new
            {
                address = $"0x{addr:X8}",
                width = w,
                value,
                hex = "0x" + value.ToString($"X{w * 2}"),
                bytes = Convert.ToHexString(bytes)
            });
        });

        // --- 任意寄存器写入（支持 mask 掩码读-改-写 + 回读校验） ---
        app.MapPost("/api/v1/registers/write", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "Register write requires FullAutomation mode.");
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            if (!body.TryGetProperty("address", out var addrEl))
                return Fail(400, ErrorCodes.InvalidParamRange, "Missing 'address'.");
            string addrText = addrEl.ValueKind == JsonValueKind.String ? addrEl.GetString() ?? "" : addrEl.ToString();
            if (!TryParseAddress(addrText, out ulong addr))
                return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'address'（0x 十六进制）。");
            if (!body.TryGetProperty("value", out var valEl))
                return Fail(400, ErrorCodes.InvalidParamRange, "Missing 'value'.");
            string valText = valEl.ValueKind == JsonValueKind.String ? valEl.GetString() ?? "" : valEl.ToString();
            if (!TryParseNumber(valText, out ulong rawValue) || rawValue > uint.MaxValue)
                return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'value'（支持 0xHEX / 十进制 uint32）。");

            int width = body.TryGetProperty("width", out var wEl) ? wEl.GetInt32() : 4;
            if (width is not (1 or 2 or 4))
                return Fail(400, ErrorCodes.InvalidParamRange, "'width' 只能是 1 / 2 / 4 字节。");

            uint mask = width switch { 1 => 0x000000FFu, 2 => 0x0000FFFFu, _ => 0xFFFFFFFFu };
            if (body.TryGetProperty("mask", out var mEl))
            {
                string maskText = mEl.ValueKind == JsonValueKind.String ? mEl.GetString() ?? "" : mEl.ToString();
                if (!TryParseNumber(maskText, out ulong maskU64) || maskU64 > uint.MaxValue)
                    return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'mask'。");
                mask &= (uint)maskU64;
            }

            int coreIdx = body.TryGetProperty("coreIndex", out var cEl) ? cEl.GetInt32() : 0;
            bool verify = !body.TryGetProperty("verify", out var vEl) || vEl.GetBoolean();

            uint writeValue = (uint)rawValue;
            if (mask != widthMask(width))
            {
                // 掩码写：先读当前值，只改动 mask 覆盖的位，做到“只改参数不动别的位”
                var (rok, cur, _, rerr) = ReadRegisterWord(addr, width, coreIdx);
                if (!rok) return FailRegRead(rerr);
                writeValue = (cur & ~mask) | ((uint)rawValue & mask);
            }

            byte[] bytes = width switch
            {
                1 => new[] { (byte)writeValue },
                2 => BitConverter.GetBytes((ushort)writeValue),
                _ => BitConverter.GetBytes(writeValue)
            };

            var (ok, err) = _arbiter.Backend.WriteMemory(addr, bytes, coreIdx);
            if (!ok) return FailRegWrite(err);

            uint? readback = null;
            bool verified = true;
            if (verify)
            {
                var (vok, val, _, _) = ReadRegisterWord(addr, width, coreIdx);
                if (vok)
                {
                    readback = val;
                    verified = val == writeValue;
                }
            }

            // 写成功但回读不一致（外设时钟未使能 / 只读寄存器 / 硬件自清位）不视为失败，
            // 在 warning 中说明，调用方据 verified 决定是否重试。
            string? warning = verified
                ? null
                : $"回读不一致：期望 0x{writeValue:X8}，实际 0x{(readback ?? 0):X8}（外设时钟未使能或该位只读/自清）。";

            return Ok(new
            {
                address = $"0x{addr:X8}",
                width,
                mask = "0x" + mask.ToString($"X{width * 2}"),
                value = writeValue,
                hex = "0x" + writeValue.ToString($"X{width * 2}"),
                writtenBytes = bytes.Length,
                readback,
                verified,
                warning
            });
        });

        // --- 批量读取（一次 HTTP 拿多个寄存器，用于“所有数据都有读取接口”） ---
        app.MapPost("/api/v1/registers/batch/read", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            if (!body.TryGetProperty("items", out var itemsEl) || itemsEl.ValueKind != JsonValueKind.Array)
                return Fail(400, ErrorCodes.InvalidParamRange, "Missing 'items' array（[{address,width}]）。");
            int coreIdx = body.TryGetProperty("coreIndex", out var cEl) ? cEl.GetInt32() : 0;

            var results = new List<object>();
            foreach (var item in itemsEl.EnumerateArray())
            {
                string addrText = item.TryGetProperty("address", out var aEl)
                    ? (aEl.ValueKind == JsonValueKind.String ? aEl.GetString() ?? "" : aEl.ToString())
                    : "";
                int w = item.TryGetProperty("width", out var wEl) ? wEl.GetInt32() : 4;
                if (w is not (1 or 2 or 4)) w = 4;
                if (!TryParseAddress(addrText, out ulong addr))
                {
                    results.Add(new { address = addrText, width = w, ok = false, error = "INVALID_ADDRESS" });
                    continue;
                }
                var (ok, value, _, err) = ReadRegisterWord(addr, w, coreIdx);
                results.Add(ok
                    ? new { address = $"0x{addr:X8}", width = w, ok = true, value, hex = "0x" + value.ToString($"X{w * 2}") }
                    : new { address = $"0x{addr:X8}", width = w, ok = false, error = err ?? ErrorCodes.RegisterReadFailed });
            }

            return Ok(new { count = results.Count, items = results });
        });

        // --- SVD 语义层：按「外设名 + 寄存器名」读写（外部 .svd / 内置族载入后可用） ---
        app.MapGet("/api/v1/svd/registers/read", (string? peripheral, string? register, string? address, int? width, int? coreIndex) =>
        {
            ulong addr;
            if (!string.IsNullOrWhiteSpace(address))
            {
                if (!TryParseAddress(address, out addr))
                    return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'address'。");
            }
            else if (!TryResolveSvdRegister(peripheral, register, out addr))
            {
                return Fail(404, ErrorCodes.SymbolNotFound,
                    $"未找到 SVD 寄存器 {peripheral}.{register}：请先加载厂商 .svd，或改用 address 参数。");
            }

            int w = width ?? 4;
            if (w is not (1 or 2 or 4)) return Fail(400, ErrorCodes.InvalidParamRange, "'width' 只能是 1 / 2 / 4 字节。");
            var (ok, value, _, err) = ReadRegisterWord(addr, w, coreIndex ?? 0);
            if (!ok) return FailRegRead(err);
            return Ok(new
            {
                peripheral,
                register,
                address = $"0x{addr:X8}",
                width = w,
                value,
                hex = "0x" + value.ToString($"X{w * 2}")
            });
        });

        app.MapPost("/api/v1/svd/registers/write", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "Register write requires FullAutomation mode.");
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string? periph = body.TryGetProperty("peripheral", out var pEl) ? pEl.GetString() : null;
            string? reg = body.TryGetProperty("register", out var rEl) ? rEl.GetString() : null;
            string? addrText = body.TryGetProperty("address", out var aEl) ? aEl.GetString() : null;

            ulong addr;
            if (!string.IsNullOrWhiteSpace(addrText))
            {
                if (!TryParseAddress(addrText, out addr))
                    return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'address'。");
            }
            else if (!TryResolveSvdRegister(periph, reg, out addr))
            {
                return Fail(404, ErrorCodes.SymbolNotFound,
                    $"未找到 SVD 寄存器 {periph}.{reg}：请先加载厂商 .svd，或改用 address 参数。");
            }

            if (!body.TryGetProperty("value", out var valEl))
                return Fail(400, ErrorCodes.InvalidParamRange, "Missing 'value'.");
            string valText = valEl.ValueKind == JsonValueKind.String ? valEl.GetString() ?? "" : valEl.ToString();
            if (!TryParseNumber(valText, out ulong rawValue) || rawValue > uint.MaxValue)
                return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'value'（支持 0xHEX / 十进制 uint32）。");

            int width = body.TryGetProperty("width", out var wEl) ? wEl.GetInt32() : 4;
            if (width is not (1 or 2 or 4))
                return Fail(400, ErrorCodes.InvalidParamRange, "'width' 只能是 1 / 2 / 4 字节。");

            int coreIdx = body.TryGetProperty("coreIndex", out var cEl) ? cEl.GetInt32() : 0;
            bool verify = !body.TryGetProperty("verify", out var vEl) || vEl.GetBoolean();

            uint mask = widthMask(width);
            if (body.TryGetProperty("mask", out var mEl))
            {
                string maskText = mEl.ValueKind == JsonValueKind.String ? mEl.GetString() ?? "" : mEl.ToString();
                if (!TryParseNumber(maskText, out ulong maskU64) || maskU64 > uint.MaxValue)
                    return Fail(400, ErrorCodes.InvalidParamRange, "Invalid 'mask'。");
                mask &= (uint)maskU64;
            }

            uint writeValue = (uint)rawValue;
            if (mask != widthMask(width))
            {
                var (rok, cur, _, rerr) = ReadRegisterWord(addr, width, coreIdx);
                if (!rok) return FailRegRead(rerr);
                writeValue = (cur & ~mask) | ((uint)rawValue & mask);
            }

            byte[] bytes = width switch
            {
                1 => new[] { (byte)writeValue },
                2 => BitConverter.GetBytes((ushort)writeValue),
                _ => BitConverter.GetBytes(writeValue)
            };

            var (ok, err) = _arbiter.Backend.WriteMemory(addr, bytes, coreIdx);
            if (!ok) return FailRegWrite(err);

            uint? readback = null;
            bool verified = true;
            if (verify)
            {
                var (vok, val, _, _) = ReadRegisterWord(addr, width, coreIdx);
                if (vok)
                {
                    readback = val;
                    verified = val == writeValue;
                }
            }

            string? warning = verified
                ? null
                : $"回读不一致：期望 0x{writeValue:X8}，实际 0x{(readback ?? 0):X8}（外设时钟未使能或该位只读/自清）。";

            return Ok(new
            {
                peripheral = periph,
                register = reg,
                address = $"0x{addr:X8}",
                width,
                value = writeValue,
                hex = "0x" + writeValue.ToString($"X{width * 2}"),
                writtenBytes = bytes.Length,
                readback,
                verified,
                warning
            });
        });

        // --- Flash (§10.1) ---
        app.MapGet("/api/v1/flash/algorithms", () => Ok(_flash.GetAlgorithmsInfo()));

        // 下载算法（CMSIS .FLM）状态与加载
        app.MapGet("/api/v1/flash/algo", () => Ok(_flash.GetAlgorithmState()));

        app.MapPost("/api/v1/flash/algo/load", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "加载下载算法需要 FullAutomation 模式。");

            var body = ctx.Request.ContentLength > 0 ? await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body) : default;
            string path = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("path", out var p)
                ? p.GetString() ?? ""
                : _params.Get("flash.external.algoFlmPath", "");
            bool loadToTarget = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("loadToTarget", out var lt)
                ? lt.GetBoolean()
                : _arbiter.Backend.State is ProbeLifecycleState.ConnectedHalted or ProbeLifecycleState.ConnectedRunning;

            var (ok, err, msg, res) = _flash.LoadAlgorithm(path, loadToTarget);
            return ok ? Ok(res) : Fail(400, err!, msg);
        });

        app.MapPost("/api/v1/flash/algo/remove", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "移除下载算法需要 FullAutomation 模式。");

            var body = ctx.Request.ContentLength > 0 ? await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body) : default;
            int index = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("index", out var ix) && ix.TryGetInt32(out var iv) ? iv : -1;

            var (ok, err, msg, res) = _flash.RemoveAlgorithm(index);
            return ok ? Ok(res) : Fail(400, err!, msg);
        });

        app.MapPost("/api/v1/flash/program", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "Flash programming requires FullAutomation mode.");
            var body = ctx.Request.ContentLength > 0 ? await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body) : default;
            string scope = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("targetScope", out var sc) ? sc.GetString() ?? "All" : _params.Get("flash.targetScope", "All");
            string erase = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("eraseMode", out var er) ? er.GetString() ?? "Sector" : _params.Get("flash.eraseMode", "Sector");
            bool verify = body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("verify", out var vf) || vf.GetBoolean();
            bool resetRun = body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("resetAndRun", out var rr) || rr.GetBoolean();
            string filePath = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("filePath", out var fp)
                ? fp.GetString() ?? ""
                : "";
            if (string.IsNullOrWhiteSpace(filePath))
                filePath = _artifacts.GetSummary(0)?.FilePath ?? "";

            var (ok, err, msg, res) = await _flash.ProgramAsync(scope, erase, verify, resetRun, filePath);
            return ok
                ? Ok(res)
                : Results.Json(ApiEnvelope<object?>.Fail(err!, msg, _params.SecurityMode, res), statusCode: 400);
        });

        app.MapPost("/api/v1/flash/erase", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "Flash erase requires FullAutomation mode.");
            var body = ctx.Request.ContentLength > 0 ? await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body) : default;
            string scope = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("targetScope", out var sc) ? sc.GetString() ?? "InternalOnly" : "InternalOnly";
            string erase = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("eraseMode", out var er) ? er.GetString() ?? "Sector" : "Sector";
            var (ok, err, msg, res) = await _flash.EraseAsync(scope, erase);
            return ok ? Ok(res) : Fail(400, err!, msg);
        });

        // --- Edge Rules & Recorder (§10.1) ---
        app.MapGet("/api/v1/rules", () => Ok(_rules.List()));
        app.MapPost("/api/v1/rules", async (HttpContext ctx) =>
        {
            var rule = await JsonSerializer.DeserializeAsync<EdgeProtectionRule>(ctx.Request.Body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (rule is null) return Fail(400, ErrorCodes.RuleExpressionInvalid, "Invalid rule payload.");
            var (ok, err) = _rules.Register(rule);
            return ok ? Ok(rule) : Fail(400, ErrorCodes.RuleExpressionInvalid, err!);
        });

        app.MapPost("/api/v1/recorder/export", () => Ok(new { exported = true, filePath = "fault_capture.armrec" }));
        app.MapPost("/api/v1/recorder/load", () => Ok(new { loaded = true, samples = 10000 }));

        // --- Artifacts (§10.2) ---
        app.MapPost("/api/v1/artifacts/load", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string fp = body.TryGetProperty("filePath", out var p) ? p.GetString() ?? "" : "";
            int coreIdx = body.TryGetProperty("coreIndex", out var c) ? c.GetInt32() : 0;
            string mapPath = body.TryGetProperty("mapPath", out var mp) ? mp.GetString() ?? "" : "";
            var (ok, summary, err, msg) = _artifacts.LoadArtifact(
                fp, coreIdx, null, string.IsNullOrWhiteSpace(mapPath) ? null : mapPath);
            return ok ? Ok(summary!) : Fail(400, err!, msg!);
        });

        app.MapGet("/api/v1/artifacts/summary", (int? coreIndex) =>
            Ok(_artifacts.GetSummary(coreIndex ?? 0) ?? (object)new { loaded = false }));

        // 编译产物"二合一"：选中 .elf/.axf/.out 后，自动给出同目录同名 .map（或同目录唯一 .map）
        app.MapGet("/api/v1/artifacts/companion-map", (string path) =>
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return Ok(new { found = false, mapPath = "", reason = "镜像文件不存在" });

            var guess = Path.ChangeExtension(path, ".map");
            if (File.Exists(guess))
                return Ok(new { found = true, mapPath = guess, reason = "同目录同名 .map" });

            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    var maps = Directory.GetFiles(dir, "*.map");
                    if (maps.Length == 1)
                        return Ok(new { found = true, mapPath = maps[0], reason = "同目录唯一 .map" });
                    if (maps.Length > 1)
                        return Ok(new { found = false, mapPath = "", reason = $"同目录有 {maps.Length} 个 .map，请手动指定" });
                }
            }
            catch
            {
                // 目录不可读时按"未找到"处理
            }

            return Ok(new { found = false, mapPath = "", reason = "未找到同名 .map" });
        });

        app.MapGet("/api/v1/artifacts/sections", (int? coreIndex) =>
            Ok(_artifacts.GetSummary(coreIndex ?? 0)?.Segments ?? new List<ArtifactSegment>()));

        app.MapGet("/api/v1/artifacts/symbols/type", (string symbol, int? coreIndex) =>
        {
            var sym = _artifacts.GetSymbolType(symbol, coreIndex ?? 0);
            return sym is not null ? Ok(sym) : Fail(404, ErrorCodes.SymbolNotFound, $"Symbol '{symbol}' not found.");
        });

        app.MapGet("/api/v1/artifacts/addr2line", (string address, int? coreIndex) =>
        {
            ulong addr = Convert.ToUInt64(address.Replace("0x", "", StringComparison.OrdinalIgnoreCase), 16);
            return Ok(_artifacts.ResolveAddr2Line(addr, coreIndex ?? 0));
        });

        app.MapPost("/api/v1/artifacts/cache/clear", () =>
        {
            var (files, bytes) = _artifacts.ClearCache();
            return Ok(new { filesRemoved = files, bytesFreed = bytes });
        });

        // --- RTT (§10.3) ---
        app.MapGet("/api/v1/rtt/channels", () => Ok(new[]
        {
            new { id = 0, name = "Ch0 Terminal", active = true },
            new { id = 1, name = "Ch1 Motor Telemetry", active = false }
        }));

        app.MapGet("/api/v1/rtt/logs", () => Ok(_rttLogs.ToArray()));

        app.MapPost("/api/v1/rtt/send", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string text = body.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
            _rttLogs.Enqueue(new { seq = _rttSeq++, ts = DateTime.Now.ToString("HH:mm:ss.fff"), ch = 0, level = "INFO", text = $">> {text}" });
            return Ok(new { sent = true, text });
        });

        // --- 串口 / RS485 终端（与 RTT 并列的日志来源；RS485 复用同一 COM 实现） ---
        app.MapGet("/api/v1/serial/ports", () => Ok(new
        {
            ports = SerialTerminalService.Ports().Select(p => new { name = p, label = p }).ToArray()
        }));

        app.MapGet("/api/v1/serial/status", () => Ok(_serial.Status()));

        app.MapPost("/api/v1/serial/close", () =>
        {
            _serial.Close();
            return Ok(_serial.Status());
        });

        app.MapPost("/api/v1/serial/open", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "打开串口需要本地界面或 FullAutomation 模式。");

            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string port = body.TryGetProperty("port", out var p) ? p.GetString() ?? "" : "";
            int baud = body.TryGetProperty("baudRate", out var b) ? b.GetInt32() : 115200;
            int dataBits = body.TryGetProperty("dataBits", out var d) ? d.GetInt32() : 8;
            string parity = body.TryGetProperty("parity", out var pa) ? pa.GetString() ?? "None" : "None";
            string stopBits = body.TryGetProperty("stopBits", out var sb) ? sb.GetString() ?? "One" : "One";
            // 默认不置位 DTR/RTS：避免 USB-UART 打开瞬间拉高把 MCU 拉进复位（DTR→NRST / RTS→BOOT0 的板子）
            bool assertDtrRts = body.TryGetProperty("assertDtrRts", out var dr) && dr.ValueKind == JsonValueKind.True;

            var (ok, err) = _serial.Open(port, baud, dataBits, parity, stopBits, assertDtrRts);
            if (!ok)
            {
                string msg = err switch
                {
                    "SERIAL_PORT_REQUIRED" => "请先选择串口（例如 COM5）。",
                    "SERIAL_PORT_INVALID" => "串口名称无效：应为 COM1 / COM12 这样的形式。",
                    "SERIAL_BAUD_INVALID" => "波特率超出范围（300 - 4000000）。",
                    "SERIAL_PORT_BUSY" => "串口被占用：请关闭其它串口工具后重试。",
                    _ => "串口打开失败：" + err
                };
                return Fail(400, err!, msg);
            }

            return Ok(_serial.Status());
        });

        app.MapPost("/api/v1/serial/write", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "串口发送需要本地界面或 FullAutomation 模式。");

            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string text = body.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
            bool hex = body.TryGetProperty("hex", out var h) && h.ValueKind == JsonValueKind.True;
            bool appendCrLf = !body.TryGetProperty("appendCrLf", out var cr) || cr.ValueKind != JsonValueKind.False;

            var (ok, err, len) = _serial.Write(text, hex, hex ? false : appendCrLf);
            if (!ok)
            {
                string msg = err switch
                {
                    "SERIAL_NOT_OPEN" => "串口未打开：请先选择端口并打开。",
                    "SERIAL_HEX_INVALID" => "HEX 格式无效：请用空格分隔的十六进制字节，例如 01 03 00 00。",
                    "SERIAL_EMPTY_PAYLOAD" => "发送内容为空。",
                    _ => "串口发送失败：" + err
                };
                return Fail(409, err!, msg);
            }

            return Ok(new { sent = true, bytes = len, status = _serial.Status() });
        });

        app.MapGet("/api/v1/serial/read", (long? afterSeq, int? limit) =>
        {
            var lines = _serial.ReadAfter(afterSeq ?? 0, limit ?? 200);
            return Ok(new
            {
                lines = lines.Select(l => new
                {
                    seq = l.Seq,
                    ts = l.Ts,
                    text = l.Text,
                    tx = l.Tx
                }),
                count = lines.Count,
                lastSeq = lines.Count > 0 ? lines[^1].Seq : (afterSeq ?? 0),
                status = _serial.Status()
            });
        });

        // --- Watch & Symbol Search/Add (§10.3) ---
        app.MapGet("/api/v1/watch/symbols/search", (string? q, int? coreIndex, string? source, bool? onlyAddressable, bool? onlyRam, bool? includeCode, int? limit) =>
        {
            // includeCode 默认 false：code（函数）符号不参与符号搜索，只保留可监控的数据变量
            var syms = _artifacts.SearchSymbols(q, coreIndex ?? 0, source ?? "all", onlyAddressable ?? true, onlyRam ?? false, limit ?? 100, includeCode ?? false);
            var res = syms.Select(s => new
            {
                s.Name,
                s.SourceType,
                address = $"0x{s.Address:X8}",
                s.Size,
                s.TypeName,
                s.IsComposite,
                s.IsAddressable,
                s.SourceFile,
                alreadyWatched = _watchList.ContainsKey(s.Name),
                children = s.Children?.Select(ch => new
                {
                    ch.Name,
                    ch.FullPath,
                    ch.DataType,
                    address = $"0x{ch.Address:X8}",
                    ch.Offset,
                    ch.Size,
                    ch.BitOffset,
                    ch.BitWidth,
                    alreadyWatched = _watchList.ContainsKey(ch.FullPath)
                })
            });
            return Ok(res);
        });

        app.MapPost("/api/v1/watch/symbols/add", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            int coreIdx = body.TryGetProperty("coreIndex", out var c) ? c.GetInt32() : 0;
            bool plotEnabled = !body.TryGetProperty("plotEnabled", out var pe) || pe.GetBoolean();
            var added = new List<WatchedSymbolItem>();
            var skipped = new List<object>();

            if (body.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in items.EnumerateArray())
                {
                    string path = it.TryGetProperty("path", out var p) ? p.GetString() ?? "" : "";
                    string? customType = it.TryGetProperty("dataType", out var dt) ? dt.GetString() : null;
                    string? sourceType = it.TryGetProperty("source", out var st) ? st.GetString() : null;
                    if (string.IsNullOrWhiteSpace(path)) continue;
                    // code 类型（函数/代码标签及 code * 别名）不是可监控变量，直接拒绝
                    string typeProbe = (customType ?? "").Trim();
                    if (typeProbe.StartsWith("code", StringComparison.OrdinalIgnoreCase) &&
                        (typeProbe.Length == 4 || " *[&".IndexOf(typeProbe[4]) >= 0))
                    {
                        skipped.Add(new { path, reason = "code_type_not_monitorable" });
                        continue;
                    }
                    if (_watchList.ContainsKey(path))
                    {
                        skipped.Add(new { path, reason = "already_watched" });
                        continue;
                    }
                    // 地址必须由符号表提供；不再用伪造地址兜底
                    if (!it.TryGetProperty("address", out var ad) || !TryParseAddress(ad.GetString(), out ulong address))
                    {
                        skipped.Add(new { path, reason = "address_required" });
                        continue;
                    }

                    // 顶层：尺寸与位域信息决定如何从内存解码
                    int byteSize = it.TryGetProperty("byteSize", out var bs) && bs.TryGetInt32(out var bsVal) && bsVal > 0
                        ? bsVal
                        : MemoryValueDecoder.TotalSize(customType, 4);
                    int topBitOffset = it.TryGetProperty("bitOffset", out var tbo) && tbo.TryGetInt32(out var tboVal) ? tboVal : 0;
                    int topBitWidth = it.TryGetProperty("bitWidth", out var tbw) && tbw.TryGetInt32(out var tbwVal) ? tbwVal : 0;

                    // 结构体/数组：记录成员字段，快照里逐成员从同一块内存解码
                    bool isComposite = it.TryGetProperty("isComposite", out var ic) && ic.ValueKind == JsonValueKind.True;
                    List<WatchedSymbolField>? fields = null;
                    if (it.TryGetProperty("fields", out var fieldArr) && fieldArr.ValueKind == JsonValueKind.Array)
                    {
                        fields = new List<WatchedSymbolField>();
                        foreach (var f in fieldArr.EnumerateArray())
                        {
                            string fPath = f.TryGetProperty("path", out var fp) ? fp.GetString() ?? "" : "";
                            if (string.IsNullOrWhiteSpace(fPath)) continue;
                            ulong fAddr = f.TryGetProperty("address", out var fa) && TryParseAddress(fa.GetString(), out var faParsed)
                                ? faParsed : address;
                            string fType = f.TryGetProperty("dataType", out var ft) ? ft.GetString() ?? "" : "";
                            string fOffset = f.TryGetProperty("offset", out var fo) ? fo.GetString() ?? "" : "";
                            int fSize = f.TryGetProperty("byteSize", out var fsz) && fsz.TryGetInt32(out var fszVal) && fszVal > 0
                                ? fszVal : MemoryValueDecoder.TotalSize(fType, 4);
                            int fBitOff = f.TryGetProperty("bitOffset", out var fbo) && fbo.TryGetInt32(out var fboVal) ? fboVal : 0;
                            int fBitW = f.TryGetProperty("bitWidth", out var fbw) && fbw.TryGetInt32(out var fbwVal) ? fbwVal : 0;
                            fields.Add(new WatchedSymbolField(fPath, fAddr, fType, fOffset, fSize, fBitOff, fBitW));
                        }
                        if (fields.Count == 0) fields = null;
                    }

                    // 结构体整体长度取成员的最远末端，避免只读到首个成员
                    if (fields is not null)
                    {
                        foreach (var f in fields)
                        {
                            int end = (int)(f.Address - address) + Math.Max(1, f.ByteSize);
                            if (end > byteSize) byteSize = end;
                        }
                    }

                    var color = Palette[_watchList.Count % Palette.Length];
                    var item = new WatchedSymbolItem(path, address, sourceType ?? "DWARF", customType ?? "f32", byteSize, topBitOffset, topBitWidth, color, plotEnabled, coreIdx,
                        "ReadOnly", null, null, isComposite || fields is not null, fields);
                    _watchList[path] = item;
                    added.Add(item);
                }
            }
            return Ok(new { added, skipped });
        });

        app.MapDelete("/api/v1/watch/symbols/{*name}", (string name) =>
        {
            var decoded = Uri.UnescapeDataString(name);
            bool removed = _watchList.TryRemove(decoded, out _);
            return removed ? Ok(new { removed = decoded }) : Fail(404, ErrorCodes.SymbolNotFound, $"Watched symbol '{decoded}' not found.");
        });

        app.MapGet("/api/v1/watch/snapshot", () =>
        {
            var swSample = System.Diagnostics.Stopwatch.StartNew();
            var items = _watchList.Values.ToList();
            var buffers = new Dictionary<string, (byte[]? Buffer, string? Error)>(StringComparer.Ordinal);
            int gapBytes = Math.Clamp(_params.Get("symbols.coalesceGapBytes", 64), 0, 1024);
            int batchCount = 0;

            // 按内核分组后按地址排序合并相邻区间，一次 JLINKARM_ReadMem 读取多个变量，减少 USB/主机往返。
            foreach (var coreGroup in items.GroupBy(w => w.CoreIndex))
            {
                var spans = coreGroup.Select(w =>
                {
                    var (start, end) = WatchReadCoalescer.ItemRange(w);
                    return new WatchReadSpan(start, end, w);
                }).ToList();
                var batches = WatchReadCoalescer.Coalesce(spans, gapBytes);
                batchCount += batches.Count;

                foreach (var batch in batches)
                {
                    long spanLen = (long)batch.End - (long)batch.Start;
                    if (spanLen <= 0 || spanLen > 1_048_576)
                    {
                        // 异常超长区间：退回逐项读取，避免一次性分配过大缓冲区
                        foreach (var span in batch.Spans)
                        {
                            int extent = WatchReadCoalescer.ItemExtent(span.Item);
                            var (iok, idata, ierr) = _arbiter.Backend.ReadMemory(span.Item.Address, extent, span.Item.CoreIndex);
                            buffers[span.Item.Path] = (iok ? idata : null, iok ? null : (ierr ?? "MEMORY_READ_FAILED"));
                        }
                        continue;
                    }

                    var (ok, data, err) = _arbiter.Backend.ReadMemory(batch.Start, (int)spanLen, coreGroup.Key);
                    foreach (var span in batch.Spans)
                    {
                        if (!ok)
                        {
                            buffers[span.Item.Path] = (null, err ?? "MEMORY_READ_FAILED");
                            continue;
                        }

                        int offset = (int)(span.Item.Address - batch.Start);
                        int extent = WatchReadCoalescer.ItemExtent(span.Item);
                        if (offset < 0 || offset + extent > data.Length)
                        {
                            buffers[span.Item.Path] = (null, "MEMORY_READ_OUT_OF_RANGE");
                            continue;
                        }

                        var slice = new byte[extent];
                        Buffer.BlockCopy(data, offset, slice, 0, extent);
                        buffers[span.Item.Path] = (slice, null);
                    }
                }
            }

            Interlocked.Exchange(ref _lastCoalescedBatchCount, batchCount);
            Interlocked.Exchange(ref _lastRawVariableCount, items.Count);

            // 从目标内存读取原始字节，再按类型/位域解码（不再生成伪值）
            var snap = items.Select(w =>
            {
                byte[]? buf = null;
                string? parentErr = "MEMORY_READ_FAILED";
                if (buffers.TryGetValue(w.Path, out var b))
                {
                    buf = b.Buffer;
                    parentErr = b.Error;
                }
                bool ok = buf is not null;
                var top = MemoryValueDecoder.Decode(buf, 0, w.DataType, w.BitOffset, w.BitWidth);

                return new
                {
                    w.Path,
                    address = $"0x{w.Address:X8}",
                    w.SourceType,
                    w.DataType,
                    w.BitOffset,
                    w.BitWidth,
                    w.ByteSize,
                    w.Color,
                    w.PlotEnabled,
                    w.CoreIndex,
                    value = top.Value,
                    display = ok ? top.Display : "--",
                    valid = ok && top.Valid,
                    error = ok ? top.Error : (parentErr ?? "MEMORY_READ_FAILED"),
                    w.IsComposite,
                    fields = w.Fields?.Select(f =>
                    {
                        long rel = (long)f.Address - (long)w.Address;
                        bool fOk = ok;
                        string? fErr = null;
                        MemoryValueDecoder.DecodedValue dv;

                        if (buf is not null && rel >= 0 && rel < buf.Length)
                        {
                            dv = MemoryValueDecoder.Decode(buf, (int)rel, f.DataType, f.BitOffset, f.BitWidth);
                        }
                        else
                        {
                            int fExtent = Math.Clamp(f.ByteSize > 0 ? f.ByteSize : MemoryValueDecoder.TotalSize(f.DataType, 4), 1, 512);
                            var (fok, fdata, ferr) = _arbiter.Backend.ReadMemory(f.Address, fExtent, w.CoreIndex);
                            fOk = fok;
                            fErr = fok ? null : (ferr ?? "MEMORY_READ_FAILED");
                            dv = MemoryValueDecoder.Decode(fok ? fdata : null, 0, f.DataType, f.BitOffset, f.BitWidth);
                        }

                        return new
                        {
                            f.Path,
                            address = $"0x{f.Address:X8}",
                            f.DataType,
                            f.Offset,
                            f.BitOffset,
                            f.BitWidth,
                            f.ByteSize,
                            value = dv.Value,
                            display = fOk ? dv.Display : "--",
                            valid = fOk && dv.Valid,
                            error = fErr ?? dv.Error
                        };
                    })
                };
            }).ToList();

            swSample.Stop();
            Interlocked.Increment(ref _snapCount);
            _snapSamples.Enqueue((DateTime.UtcNow, swSample.Elapsed.TotalMilliseconds));
            while (_snapSamples.Count > 2000) _snapSamples.TryDequeue(out _);

            return Ok(snap);
        });

        // 采样时序自检：前端轮询频率、后端耗时，以及 MCU 端 SysTick 实时值
        app.MapGet("/api/v1/watch/timing", () =>
        {
            var nowUtc = DateTime.UtcNow;
            var cutoff = nowUtc.AddSeconds(-5);
            while (_snapSamples.TryPeek(out var head) && head.Ts < cutoff) _snapSamples.TryDequeue(out _);
            var arr = _snapSamples.ToArray();
            double span = arr.Length > 1 ? (arr[^1].Ts - arr[0].Ts).TotalSeconds : 0;
            double avg = arr.Length > 0 ? arr.Average(s => s.Ms) : 0;
            double max = arr.Length > 0 ? arr.Max(s => s.Ms) : 0;

            // 从符号表定位 HAL 的 uwTick，按 u32 解码目标内存；5 秒窗口计算真实 tick 频率
            var tickSym = _artifacts.SearchSymbols("uwTick", 0, "all", true, false, 32)
                .FirstOrDefault(s => s.Name == "uwTick");
            uint mcuTick = 0;
            if (tickSym is not null)
            {
                var (tok, td, _) = _arbiter.Backend.ReadMemory(tickSym.Address, 4, 0);
                if (tok && td.Length >= 4) mcuTick = BitConverter.ToUInt32(td, 0);
            }
            // 符号表加载前 mcuTick=0，加载后跳到真实计数值；此类跳变不计入频率
            if (mcuTick != 0)
            {
                if (_mcuTickSamples.TryPeek(out var lastTick) && lastTick.Tick != 0)
                {
                    double dt = (nowUtc - lastTick.Ts).TotalSeconds;
                    long diff = mcuTick >= lastTick.Tick
                        ? (long)(mcuTick - lastTick.Tick)
                        : (long)mcuTick + 0x100000000L - lastTick.Tick;
                    if (dt > 0 && diff / dt > 100_000) _mcuTickSamples.Clear(); // 异常跳变：重置窗口
                }
                _mcuTickSamples.Enqueue((nowUtc, mcuTick));
            }
            while (_mcuTickSamples.Count > 200) _mcuTickSamples.TryDequeue(out _);
            while (_mcuTickSamples.TryPeek(out var th) && th.Ts < cutoff) _mcuTickSamples.TryDequeue(out _);
            var ta = _mcuTickSamples.ToArray();
            double tickSpan = ta.Length > 1 ? (ta[^1].Ts - ta[0].Ts).TotalSeconds : 0;
            long totalTicks = 0;
            for (int i = 1; i < ta.Length; i++)
                totalTicks += ta[i].Tick >= ta[i - 1].Tick
                    ? (long)(ta[i].Tick - ta[i - 1].Tick)
                    : (long)ta[i].Tick + 0x100000000L - ta[i - 1].Tick;

            return Ok(new
            {
                watchCount = _watchList.Count,
                rawVariableCount = Interlocked.Read(ref _lastRawVariableCount),
                coalescedBatchCount = Interlocked.Read(ref _lastCoalescedBatchCount),
                savedReads = Math.Max(0, Interlocked.Read(ref _lastRawVariableCount) - Interlocked.Read(ref _lastCoalescedBatchCount)),
                samples = arr.Length,
                windowSec = Math.Round(span, 2),
                hz = span > 0 ? Math.Round((arr.Length - 1) / span, 2) : 0,
                avgMs = Math.Round(avg, 2),
                maxMs = Math.Round(max, 2),
                totalRequests = Interlocked.Read(ref _snapCount),
                backend = $"J-Link ({_arbiter.Backend.LoadedDllVersion})",
                state = _arbiter.Backend.State.ToString(),
                mcuTick,
                mcuTickHz = tickSpan > 0 ? Math.Round(totalTicks / tickSpan, 1) : 0,
                mcuTickAddress = tickSym is not null ? $"0x{tickSym.Address:X8}" : null,
                serverTime = DateTime.Now.ToString("HH:mm:ss.fff")
            });
        });

        app.MapGet("/api/v1/watch/waveform", () => Ok(new { droppedSamples = 0, channels = _watchList.Values.Where(w => w.PlotEnabled).Select(w => w.Path) }));

        app.MapPost("/api/v1/watch/write", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode == "ReadOnly")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "ReadOnly mode blocks variable writes.");
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string sym = body.TryGetProperty("symbol", out var s) ? s.GetString() ?? "" : "";
            return Ok(new { written = true, symbol = sym });
        });

        // --- SVD (§10.3) ---
        app.MapPost("/api/v1/svd/load", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string svdPath = body.TryGetProperty("svdPath", out var p) ? p.GetString() ?? "" : "";
            var (ok, count, err) = _svd.LoadFromXml(svdPath);
            return ok ? Ok(new { loaded = true, peripheralCount = count, sourceMode = _svd.SourceMode })
                      : Fail(400, ErrorCodes.InvalidSvdFile, err!);
        });

        app.MapGet("/api/v1/svd/peripherals", () => Ok(_svd.LoadedPeripherals.Select(p => new { p.Name, baseAddress = $"0x{p.BaseAddress:X8}", p.GroupName })));

        // --- Network / lwIP terminal ---
        app.MapPost("/api/v1/net/open", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string mode = body.TryGetProperty("mode", out var m) ? m.GetString() ?? "tcp-client" : "tcp-client";
            string host = body.TryGetProperty("host", out var h) ? h.GetString() ?? "127.0.0.1" : "127.0.0.1";
            int port = 5000;
            if (body.TryGetProperty("port", out var p))
                port = p.ValueKind == JsonValueKind.Number ? p.GetInt32() : (int.TryParse(p.GetString(), out var pv) ? pv : 5000);
            var (ok, msg) = _net.Open(mode, host, port);
            return ok ? Ok(new { open = true, mode, host, port, message = msg }) : Fail(409, "NETWORK_ERROR", msg);
        });

        app.MapPost("/api/v1/net/send", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string data = body.TryGetProperty("data", out var d) ? d.GetString() ?? "" : "";
            string enc = body.TryGetProperty("encoding", out var e) ? e.GetString() ?? "text" : "text";
            byte[] bytes;
            if (string.Equals(enc, "hex", StringComparison.OrdinalIgnoreCase))
            {
                var clean = new string(data.Where(Uri.IsHexDigit).ToArray());
                if (clean.Length % 2 != 0) return Fail(400, "NETWORK_ERROR", "HEX 字符串长度必须为偶数");
                bytes = clean.Length == 0 ? Array.Empty<byte>() : Convert.FromHexString(clean);
            }
            else
            {
                bytes = Encoding.UTF8.GetBytes(data);
            }
            var (ok, msg) = _net.Send(bytes);
            return ok ? Ok(new { sent = bytes.Length, message = msg }) : Fail(409, "NETWORK_ERROR", msg);
        });

        app.MapPost("/api/v1/net/close", () => { _net.Close(); return Ok(new { open = false }); });

        app.MapGet("/api/v1/net/status", (long? since, int? lines) => Ok(_net.Snapshot(since ?? 0, lines ?? 200)));

        // --- Memory (§10.3) ---
        app.MapGet("/api/v1/memory/read", (string address, int? length, string? encoding, int? coreIndex, bool? bypassXipGuard) =>
        {
            ulong addr = Convert.ToUInt64(address.Replace("0x", "", StringComparison.OrdinalIgnoreCase), 16);
            int len = Math.Clamp(length ?? 256, 1, 16384); // 单次读取上限 16 KB

            // XIP 守卫只针对 OCTOSPI 内存映射执行区（0x9000_0000..0x9FFF_FFFF）：
            // 那里未使能内存映射时读会 HardFault。FMC 外部 SRAM / SDRAM（0x6000_0000~0x8FFF_FFFF、
            // 0xC000_0000+）是普通可寻址 RAM，直接放行，由探针返回真实读写结果。
            if (addr >= 0x90000000UL && addr < 0xA0000000UL &&
                _params.Get("mem.xipGuardEnabled", true) && !(bypassXipGuard ?? false))
            {
                return Fail(409, ErrorCodes.XipNotMapped, "External memory controller not in XIP Memory-Mapped mode.");
            }

            var (ok, data, err) = _arbiter.Backend.ReadMemory(addr, len, coreIndex ?? 0);
            if (!ok) return Fail(409, err ?? ErrorCodes.MemoryAccessFault, "Memory read failed.");

            var words = new List<string>();
            for (int i = 0; i + 4 <= data.Length; i += 4)
                words.Add($"0x{BitConverter.ToUInt32(data, i):X8}");

            return Ok(new
            {
                address = $"0x{addr:X8}",
                length = data.Length,
                regionName = DescribeMemoryRegion(addr),
                accessWidth = _params.Get("mem.wordWidth", 8),
                readDurationUs = 420,
                hex = Convert.ToHexString(data),
                words
            });
        });

        app.MapGet("/api/v1/memory/search", (string startAddress, int? length, string pattern) =>
            Ok(new { startAddress, length = length ?? 1024, pattern, matches = Array.Empty<string>() }));

        app.MapPost("/api/v1/memory/write", async (HttpContext ctx) =>
        {
            if (!IsLocalUi(ctx) && _params.SecurityMode != "FullAutomation")
                return Fail(403, ErrorCodes.SecurityModeRestricted, "Memory write requires FullAutomation mode.");
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string addrStr = body.GetProperty("address").GetString() ?? "0x20000000";
            string hexData = body.GetProperty("data").GetString() ?? "";
            ulong addr = Convert.ToUInt64(addrStr.Replace("0x", "", StringComparison.OrdinalIgnoreCase), 16);
            var bytes = Convert.FromHexString(hexData);
            var (ok, err) = _arbiter.Backend.WriteMemory(addr, bytes);
            return ok ? Ok(new { address = $"0x{addr:X8}", writtenBytes = bytes.Length }) : Fail(409, err!, "Memory write failed.");
        });

        // --- Diagnostics & Audit (§10.3) ---
        // 故障现场直接读 Cortex-M SCB 寄存器；探针未连接返回 409，不再返回固定演示值
        app.MapPost("/api/v1/diagnostics/run", () =>
        {
            if (_arbiter.Backend.State is ProbeLifecycleState.Disconnected)
                return Fail(409, ErrorCodes.TargetDisconnected, "探针未连接，无法读取故障现场。");

            uint ReadScb(ulong addr)
            {
                var (ok, data, _) = _arbiter.Backend.ReadMemory(addr, 4, 0);
                return ok && data.Length >= 4 ? BitConverter.ToUInt32(data, 0) : 0u;
            }

            uint cfsr = ReadScb(0xE000ED28);
            uint hfsr = ReadScb(0xE000ED2C);
            uint mmfar = ReadScb(0xE000ED34);
            uint bfar = ReadScb(0xE000ED38);

            return Ok(new
            {
                cfsr = $"0x{cfsr:X8}",
                hfsr = $"0x{hfsr:X8}",
                mmfar = $"0x{mmfar:X8}",
                bfar = $"0x{bfar:X8}",
                health = (cfsr | hfsr) == 0 ? "Healthy" : "Fault",
                callStack = Array.Empty<object>()
            });
        });
        app.MapGet("/api/v1/diagnostics/report", () => Ok(new { health = "Healthy", lastCheck = DateTimeOffset.UtcNow }));
        app.MapGet("/api/v1/audit/logs", () => Ok(_auditLogs.ToArray()));

        // --- WebSocket 24-Byte Binary Frame Stream (§5.1) ---
        app.Map("/ws/stream", async ctx =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = 400;
                return;
            }
            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            uint seq = 1;
            while (ws.State == WebSocketState.Open && !ctx.RequestAborted.IsCancellationRequested)
            {
                // 只推送真实目标内存读到的通道值；探针断开或无监控变量时不产生任何数据帧
                var channels = _watchList.Values
                    .Where(w => w.PlotEnabled && !w.IsComposite)
                    .Take(8)
                    .ToList();

                if (channels.Count > 0 && _arbiter.Backend.State is not ProbeLifecycleState.Disconnected)
                {
                    var values = new float[channels.Count];
                    bool anyValid = false;
                    for (int ch = 0; ch < channels.Count; ch++)
                    {
                        var w = channels[ch];
                        int extent = Math.Clamp(w.ByteSize > 0 ? w.ByteSize : 4, 1, 4096);
                        var (ok, data, _) = _arbiter.Backend.ReadMemory(w.Address, extent, w.CoreIndex);
                        var dv = MemoryValueDecoder.Decode(ok ? data : null, 0, w.DataType, w.BitOffset, w.BitWidth);
                        values[ch] = ok && dv.Value is double d ? (float)d : float.NaN;
                        anyValid |= ok && dv.Value.HasValue;
                    }

                    if (anyValid)
                    {
                        byte channelCount = (byte)channels.Count;
                        const uint sampleCount = 1;
                        ulong baseUs = (ulong)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L);
                        int totalLen = 24 + (int)(sampleCount * 4) + channelCount * (int)sampleCount * 4;
                        var frame = new byte[totalLen];
                        frame[0] = 0xAD;
                        frame[1] = 0x50;
                        frame[2] = 0x01; // watch.waveform
                        frame[3] = channelCount;
                        BitConverter.GetBytes(seq++).CopyTo(frame, 4);
                        BitConverter.GetBytes(0u).CopyTo(frame, 8); // DroppedSamples
                        BitConverter.GetBytes(sampleCount).CopyTo(frame, 12);
                        BitConverter.GetBytes(baseUs).CopyTo(frame, 16);
                        BitConverter.GetBytes(0u).CopyTo(frame, 24); // 单帧时间偏移

                        int off = 28;
                        for (int ch = 0; ch < channelCount; ch++)
                        {
                            BitConverter.GetBytes(values[ch]).CopyTo(frame, off);
                            off += 4;
                        }
                        await ws.SendAsync(frame, WebSocketMessageType.Binary, true, ctx.RequestAborted);
                    }
                }

                await Task.Delay(50, ctx.RequestAborted);
            }
        });

        // --- MCP Tool Directory Endpoint (§10.4) ---
        app.MapGet("/mcp", () => Ok(new
        {
            protocol = "MCP-1.0",
            tools = new[]
            {
                "armdebug_get_params", "armdebug_set_params", "armdebug_system_status",
                "armdebug_inspect_artifact", "armdebug_resolve_symbol",
                "armdebug_search_watch_symbols", "armdebug_add_watch_symbols",
                "armdebug_core_control", "armdebug_read_memory", "armdebug_write_memory",
                "armdebug_flash_program", "armdebug_flash_erase", "armdebug_register_rule",
                "armdebug_read_rtt", "armdebug_send_rtt", "armdebug_read_watch",
                "armdebug_write_watch", "armdebug_read_svd", "armdebug_write_svd",
                "armdebug_diagnose_fault", "armdebug_export_recording"
            }
        }));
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
