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
    private void MapTerminalEndpoints(WebApplication app)
    {
        // --- RTT (§10.3) ---
        app.MapGet("/api/v1/rtt/channels", () => Ok(new[]
        {
            new { id = 0, name = "Ch0 Terminal", active = true },
            new { id = 1, name = "Ch1 Motor Telemetry", active = false }
        }));

        // GET /rtt/logs?channel&levels&regex&sinceSeq&limit —— 支持按通道/等级/正则/序号增量/条数过滤（§10.3）
        app.MapGet("/api/v1/rtt/logs", (int? channel, string? levels, string? regex, long? sinceSeq, int? limit) =>
        {
            IEnumerable<RttLogEntry> q = _rttLogs;
            if (sinceSeq is long s0) q = q.Where(e => e.Seq > s0);
            if (channel is int chn) q = q.Where(e => e.Ch == chn);
            if (!string.IsNullOrWhiteSpace(levels))
            {
                var set = levels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                .Select(x => x.ToUpperInvariant()).ToHashSet();
                q = q.Where(e => set.Contains((e.Level ?? "").ToUpperInvariant()));
            }
            if (!string.IsNullOrWhiteSpace(regex))
            {
                System.Text.RegularExpressions.Regex? re = null;
                try { re = new System.Text.RegularExpressions.Regex(regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
                catch { re = null; }
                if (re is not null) q = q.Where(e => re!.IsMatch(e.Text ?? ""));
            }
            var list = q.ToList();
            int lim = Math.Clamp(limit ?? 500, 1, 5000);
            if (list.Count > lim) list = list.Skip(list.Count - lim).ToList(); // 只保留最新 limit 条
            return Ok(list);
        });

        app.MapPost("/api/v1/rtt/send", async (HttpContext ctx) =>
        {
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body);
            string text = body.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
            _rttLogs.Enqueue(new RttLogEntry(_rttSeq++, DateTime.Now.ToString("HH:mm:ss.fff"), 0, "INFO", $">> {text}"));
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
    }
}
