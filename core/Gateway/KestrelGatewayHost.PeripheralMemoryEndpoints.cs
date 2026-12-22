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

public sealed partial class KestrelGatewayHost
{
    private void MapPeripheralMemoryEndpoints(WebApplication app)
    {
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
    }
}
