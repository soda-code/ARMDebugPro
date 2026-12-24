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
    private void MapRealtimeEndpoints(WebApplication app)
    {
        // --- WebSocket 24-Byte Binary Frame Stream (§5.1) ---
        app.Map("/ws/stream", async ctx =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = 400;
                return;
            }
            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            // 同时监听请求中止与网关关闭信号：窗口关闭时立即结束推送循环并关闭 WebSocket，
            // 否则 Kestrel 优雅停止会一直等待该长连接，导致进程退不掉
            using var wsCts = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, _shutdownCts.Token);
            var ct = wsCts.Token;
            uint seq = 1;
            try
            {
                while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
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
                            await ws.SendAsync(frame, WebSocketMessageType.Binary, true, ct);
                        }
                    }

                    await Task.Delay(50, ct);
                }
            }
            catch (OperationCanceledException) { /* 正常关闭 */ }
            catch (WebSocketException) { /* 客户端已断开 */ }
            try
            {
                if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "shutdown", CancellationToken.None);
            }
            catch { /* ignore */ }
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
}
