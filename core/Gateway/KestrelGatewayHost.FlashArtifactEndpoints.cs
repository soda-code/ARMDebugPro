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
    private void MapFlashArtifactEndpoints(WebApplication app)
    {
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
    }
}
