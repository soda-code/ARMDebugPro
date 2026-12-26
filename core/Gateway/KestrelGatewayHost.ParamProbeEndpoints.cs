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
    private void MapParamProbeEndpoints(WebApplication app)
    {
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
            AddAuditLog(new { ts = DateTime.Now.ToString("HH:mm:ss.fff"), source = IsLocalUi(ctx) ? "UI" : "API", level = "INFO", message = $"PATCH params ({applied.Count} keys)" });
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
            var (ok, err, msg, applied) = _params.Patch(dict, false, IsLocalUi(ctx), skipReadOnly: true);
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
            rawVariableCount = Interlocked.Read(ref _lastRawVariableCount),
            coalescedBatchCount = Interlocked.Read(ref _lastCoalescedBatchCount),
            savedReads = Math.Max(0,
                Interlocked.Read(ref _lastRawVariableCount) - Interlocked.Read(ref _lastCoalescedBatchCount)),
            flashProgressPct = _flash.ProgressPct,
            artifact = _artifacts.GetSummary(0)
        }));

        // GET /system/memory —— 内存构成诊断：把「占用高」拆成工作集 / 私有提交 / 托管堆 / 原生部分，
        // 避免只盯任务管理器一个数字而误判优化方向。仅在被查询时采集，无常驻开销。
        app.MapGet("/api/v1/system/memory", () =>
        {
            var proc = System.Diagnostics.Process.GetCurrentProcess();
            var gi = GC.GetGCMemoryInfo();
            long ws = proc.WorkingSet64;
            long priv = proc.PrivateMemorySize64;
            long heap = GC.GetTotalMemory(false);
            return Ok(new
            {
                workingSetMB = Math.Round(ws / 1048576.0, 1),
                privateMB = Math.Round(priv / 1048576.0, 1),
                managedHeapMB = Math.Round(heap / 1048576.0, 1),
                gcCommittedMB = Math.Round(gi.TotalCommittedBytes / 1048576.0, 1),
                gcFragmentedMB = Math.Round(gi.FragmentedBytes / 1048576.0, 1),
                // 私有提交里扣掉托管堆，剩下的就是 native（J-Link DLL、WebView2、WinForms/GDI）
                nativeMB = Math.Round((priv - heap) / 1048576.0, 1),
                gen0Collections = GC.CollectionCount(0),
                gen1Collections = GC.CollectionCount(1),
                gen2Collections = GC.CollectionCount(2),
                pauseTimePct = Math.Round(gi.PauseTimePercentage, 2),
                gcLatencyMode = System.Runtime.GCSettings.LatencyMode.ToString(),
                threads = proc.Threads.Count,
                handles = proc.HandleCount
            });
        });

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
    }
}
