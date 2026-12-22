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
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace ArmDebugPro.Core.Gateway;

public sealed partial class KestrelGatewayHost
{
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
                // --headless 模式由网关直接托管内嵌前端静态资源；WebView2 模式仍由虚拟主机提供
                if (!string.IsNullOrWhiteSpace(_staticWebRoot) && Directory.Exists(_staticWebRoot))
                {
                    var provider = new PhysicalFileProvider(_staticWebRoot);
                    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
                    app.UseStaticFiles(new StaticFileOptions { FileProvider = provider });
                }

                app.UseWebSockets();

                // Security middleware: Block cross-site Origin (allow embedded WebView2 virtual host & headless same-origin) & enforce Bearer Token
                app.Use(async (ctx, next) =>
                {
                    var origin = ctx.Request.Headers.Origin.ToString();
                    if (!string.IsNullOrEmpty(origin))
                    {
                        if (IsTrustedUiOrigin(origin))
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
                                     IsTrustedUiOrigin(origin);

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

    /// <summary>内嵌 WebView2 虚拟主机，或 headless 模式下与网关同端口的前端页面 Origin。</summary>
    private bool IsTrustedUiOrigin(string origin)
    {
        if (origin.Equals(LocalUiOrigin, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.IsNullOrWhiteSpace(_staticWebRoot) || _boundPort <= 0) return false;
        return Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttp
            && uri.Port == _boundPort
            && (uri.Host.Equals("127.0.0.1", StringComparison.Ordinal) ||
                uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase));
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
}
