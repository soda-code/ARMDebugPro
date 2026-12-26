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
    // MCU 滴答符号的解析结果缓存：产物重新加载（sha256 变化）时自动失效。
    // 避免每次采样都线性扫描符号表。
    private ArtifactSymbol? _mcuTickSymbol;
    private string? _mcuTickSymbolSha;

    // 滴答采样限流：快照接口高频轮询时不必每次都占用一次 USB 往返。
    // 50ms 间隔在 1kHz 滴答下约 ±2% 精度，足够 mcuTickHz 显示；低频轮询（如 2Hz）完全不受影响。
    private const int McuTickMinIntervalMs = 50;
    private readonly object _mcuTickGate = new();
    private DateTime _mcuTickLastReadUtc = DateTime.MinValue;
    private uint _mcuTickCachedValue;
    private ulong? _mcuTickCachedAddress;

    // MCU 端 SysTick 采样，由 /watch/snapshot 与 /watch/timing 共同驱动。
    // 原先只在 /watch/timing 里入队：前端若只轮询快照，5 秒窗口内样本不足 2 个，
    // mcuTickHz 会长期为 0（首次查询必然为 0）。
    private (uint Tick, ulong? Address) SampleMcuTick()
    {
        var sym = ResolveMcuTickSymbol();
        if (sym is null) return (0, null);

        var nowUtc = DateTime.UtcNow;
        lock (_mcuTickGate)
        {
            // 限流窗口内复用上次读数，连 USB 都不发；锁只保护字段，不覆盖读操作
            if ((nowUtc - _mcuTickLastReadUtc).TotalMilliseconds < McuTickMinIntervalMs)
                return (_mcuTickCachedValue, _mcuTickCachedAddress);
            _mcuTickLastReadUtc = nowUtc; // 先占位：并发请求在本次读完成前直接复用缓存
        }

        var (ok, data, _) = _arbiter.Backend.ReadMemory(sym.Address, 4, 0);
        uint tick = ok && data.Length >= 4 ? BitConverter.ToUInt32(data, 0) : 0;

        lock (_mcuTickGate)
        {
            _mcuTickCachedAddress = sym.Address;
            if (tick != 0) _mcuTickCachedValue = tick;
        }

        // 符号表加载前读到的 0 不入窗口，否则 (0 -> 真实值) 会被当成一次异常跳变
        if (tick == 0) return (0, sym.Address);

        if (_mcuTickSamples.TryPeek(out var last) && last.Tick != 0)
        {
            double dt = (nowUtc - last.Ts).TotalSeconds;
            long diff = tick >= last.Tick
                ? (long)(tick - last.Tick)
                : (long)tick + 0x100000000L - last.Tick;
            if (dt > 0 && diff / dt > 100_000) _mcuTickSamples.Clear(); // 异常跳变：重置窗口
        }

        _mcuTickSamples.Enqueue((nowUtc, tick));
        while (_mcuTickSamples.Count > 400) _mcuTickSamples.TryDequeue(out _);
        return (tick, sym.Address);
    }

    private ArtifactSymbol? ResolveMcuTickSymbol()
    {
        string? sha = _artifacts.GetSummary(0)?.Sha256;
        if (!string.Equals(sha, _mcuTickSymbolSha, StringComparison.Ordinal))
        {
            _mcuTickSymbolSha = sha;
            _mcuTickSymbol = _artifacts.SearchSymbols("uwTick", 0, "all", true, false, 32)
                .FirstOrDefault(s => s.Name == "uwTick");
        }
        return _mcuTickSymbol;
    }

    private void MapWatchEndpoints(WebApplication app)
    {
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

            // 按内核分组后按地址排序合并相邻区间，一次 JLINKARM_ReadMem 读取多个变量，减少 USB/主机往返；
            // 合并块限制在 4096 B 以内且不跨 512MB 内存区域，避免误触发外设读清或分配过大缓冲。
            foreach (var coreGroup in items.GroupBy(w => w.CoreIndex))
            {
                var spans = coreGroup.Select(w =>
                {
                    var (start, end) = WatchReadCoalescer.ItemRange(w);
                    return new WatchReadSpan(start, end, w);
                }).ToList();
                var batches = WatchReadCoalescer.Coalesce(spans, gapBytes, WatchReadCoalescer.DefaultMaxChunkBytes);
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

            // 顺带推进 MCU 滴答采样窗口：mcuTickHz 不再依赖 /watch/timing 是否被轮询
            SampleMcuTick();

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

            // MCU 端 SysTick：采样与统计解耦，队列由 SampleMcuTick 统一维护
            var (mcuTick, mcuTickAddr) = SampleMcuTick();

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
                mcuTickAddress = mcuTickAddr.HasValue ? $"0x{mcuTickAddr.Value:X8}" : null,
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
    }
}
