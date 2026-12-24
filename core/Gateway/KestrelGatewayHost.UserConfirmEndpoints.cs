using System.Globalization;
using System.Text.Json;
using ArmDebugPro.Core.Models;
using ArmDebugPro.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace ArmDebugPro.Core.Gateway;

/// <summary>人工操作确认请求：用于测试流程中「按键/刷卡/触摸屏/重启」等需要人动手的检查点。</summary>
public sealed record HumanActionConfirmRequest(
    string Kind,
    string Title,
    string Message,
    string? ConfirmText,
    string? CancelText,
    int TimeoutMs,
    IReadOnlyList<HumanActionVariableSnapshot>? Variables = null);

/// <summary>确认框附带变量在弹框时刻的真实读取结果（地址来自符号表 / 监控列表 / 显式地址）。</summary>
public sealed record HumanActionVariableSnapshot(
    string Name,
    string? Address,
    string? Type,
    string? Expect,
    string Compare,
    string Display,
    double? Value,
    bool Valid,
    string Status,
    string? Error,
    string Source);

/// <summary>人工操作确认结果。<see cref="TimedOut"/> 为 true 表示超时（按约定自动放行）。</summary>
public sealed record HumanActionConfirmResult(bool Confirmed, bool TimedOut, string? Reason);

public sealed partial class KestrelGatewayHost
{
    /// <summary>
    /// 由桌面宿主（WebView2）注入：向界面弹模态确认框并等待人工点「确定/取消」。
    /// headless 或无界面时为 null，此时端点直接放行（无人可确认）。
    /// </summary>
    public Func<HumanActionConfirmRequest, Task<HumanActionConfirmResult>>? HumanActionConfirmer { get; set; }

    /// <summary>供桌面宿主写入一条审计日志（如确认框已送达界面）。</summary>
    public void LogAudit(string source, string level, string message) =>
        _auditLogs.Enqueue(new { ts = DateTime.Now.ToString("HH:mm:ss.fff"), source, level, message });

    /// <summary>一次确认框最多附带的变量数，避免弹框渲染与读取开销过大。</summary>
    private const int MaxConfirmVariables = 16;

    private sealed record VariableSpec(
        string Name,
        ulong? Address,
        string? Type,
        int? Size,
        string? Expect,
        string Compare,
        string Source,
        int BitOffset = 0,
        int BitWidth = 0);

    private sealed record VariableRead(
        VariableSpec Spec,
        string Name,
        string? Address,
        string Type,
        int Size,
        bool Valid,
        double? Value,
        string Display,
        string? Error,
        string Status);

    private void MapUserConfirmEndpoints(WebApplication app)
    {
        // --- 人工操作确认（human-in-the-loop）---
        // 语义：调用即阻塞，直到人工在界面点「确定/取消」；超时自动放行（仅显式「取消」才中止）。
        // 弹框可附带「现场变量」：弹框前实时读取目标变量（符号名 / 显式地址 / 默认监控变量），
        // 确认后再读一次做前后对比与期望值校验，结果随响应返回，供自动化断言。
        app.MapPost("/api/v1/ui/confirm-human-action", async (HttpContext ctx) =>
        {
            JsonElement body = default;
            var raw = await new StreamReader(ctx.Request.Body).ReadToEndAsync();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                try { using var doc = JsonDocument.Parse(raw); body = doc.RootElement.Clone(); }
                catch { return Fail(400, ErrorCodes.InvalidParamRange, "Invalid JSON body."); }
            }

            string kind = GetStr(body, "kind") ?? "custom";
            string title = GetStr(body, "title") is { Length: > 0 } t ? t : DefaultHumanActionTitle(kind);
            string message = GetStr(body, "message") ?? "";
            string? confirmText = GetStr(body, "confirmText");
            string? cancelText = GetStr(body, "cancelText");
            int timeoutMs = 60000;
            if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("timeoutMs", out var to) && to.TryGetInt32(out var tv))
                timeoutMs = Math.Clamp(tv, 1000, 600000);

            // 弹框前：解析变量规格并从目标读取真实值
            var specs = ParseConfirmVariables(body);
            var before = specs.Select(ResolveAndReadVariable).ToList();

            var req = new HumanActionConfirmRequest(kind, title, message, confirmText, cancelText, timeoutMs,
                before.Select(ToSnapshot).ToList());

            var confirmer = HumanActionConfirmer;
            HumanActionConfirmResult result;
            if (confirmer is null)
            {
                result = new HumanActionConfirmResult(true, false, "no-ui");
            }
            else
            {
                try { result = await confirmer(req); }
                catch (Exception ex)
                {
                    return Fail(500, ErrorCodes.ConfirmFailed, "人工确认界面异常：" + ex.Message);
                }
            }

            // 人工操作完成后再次读取真实变量，做前后对比与期望校验
            var after = specs.Select(ResolveAndReadVariable).ToList();
            var analysis = new List<object>(specs.Count);
            bool allMatched = true;
            int matchedCount = 0, changedCount = 0;

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var b = before[i];
                var a = after[i];
                bool valid = a.Valid || b.Valid;
                bool? matched = null;
                string status;
                string? error = a.Error ?? b.Error;

                if (!valid)
                {
                    status = a.Status == "UNRESOLVED" || b.Status == "UNRESOLVED" ? "UNRESOLVED" : "READ_FAILED";
                }
                else if (spec.Expect is null)
                {
                    status = "OK";
                }
                else
                {
                    var pick = a.Valid ? a : b;
                    matched = CompareVariableValue(spec.Expect, spec.Compare, pick.Value, pick.Display);
                    status = matched.Value ? "OK" : "MISMATCH";
                }

                bool changed = b.Valid && a.Valid
                    && (b.Value != a.Value || !string.Equals(b.Display, a.Display, StringComparison.Ordinal));
                if (changed) changedCount++;
                if (status == "OK") matchedCount++; else allMatched = false;

                analysis.Add(new
                {
                    name = a.Name,
                    address = a.Address,
                    type = a.Type,
                    size = a.Size,
                    expect = spec.Expect,
                    compare = spec.Compare,
                    source = spec.Source,
                    before = new { valid = b.Valid, value = b.Value, display = b.Display, error = b.Error },
                    after = new { valid = a.Valid, value = a.Value, display = a.Display, error = a.Error },
                    changed,
                    matched,
                    status,
                    error
                });
            }

            var varNote = analysis.Count == 0 ? "" : $"，变量 {matchedCount}/{analysis.Count} 符合预期";
            if (confirmer is null)
            {
                _auditLogs.Enqueue(new
                {
                    ts = DateTime.Now.ToString("HH:mm:ss.fff"), source = "API", level = "INFO",
                    message = $"人工确认(无界面自动放行): {title}{varNote}"
                });
            }
            else
            {
                _auditLogs.Enqueue(new
                {
                    ts = DateTime.Now.ToString("HH:mm:ss.fff"), source = "UI", level = "INFO",
                    message = $"人工确认[{kind}] {(result.Confirmed ? "通过" : "取消")}{(result.TimedOut ? "(超时自动放行)" : "")}: {title}{varNote}"
                });
            }

            return Ok(new
            {
                confirmed = result.Confirmed,
                timedOut = result.TimedOut,
                reason = result.Reason,
                allMatched,
                matchedCount,
                changedCount,
                variables = analysis
            });
        });
    }

    // --- 现场变量：规格解析 / 解析地址并读取 / 期望值比较 ---

    private List<VariableSpec> ParseConfirmVariables(JsonElement body)
    {
        var specs = new List<VariableSpec>();
        JsonElement vars = default;
        bool hasArray = body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("variables", out vars)
            && vars.ValueKind == JsonValueKind.Array;

        if (hasArray)
        {
            foreach (var el in vars.EnumerateArray())
            {
                var spec = el.ValueKind switch
                {
                    JsonValueKind.String => ParseVariableSpecString(el.GetString()),
                    JsonValueKind.Object => ParseVariableSpecObject(el),
                    _ => null
                };
                if (spec is not null) specs.Add(spec);
                if (specs.Count >= MaxConfirmVariables) break;
            }
            return specs;
        }

        // 未显式给出 variables 时，默认结合当前监控变量（watch 列表）做现场快照
        bool includeWatch = !(body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("includeWatch", out var iw)
            && iw.ValueKind == JsonValueKind.False);
        if (!includeWatch) return specs;

        foreach (var w in _watchList.Values
                     .OrderBy(w => w.Path, StringComparer.Ordinal)
                     .Take(MaxConfirmVariables))
        {
            specs.Add(new VariableSpec(
                w.Path,
                w.Address,
                string.IsNullOrWhiteSpace(w.DataType) ? "u32" : w.DataType,
                w.ByteSize > 0 ? w.ByteSize : null,
                null,
                "eq",
                "watch",
                w.BitOffset,
                w.BitWidth));
        }
        return specs;
    }

    /// <summary>字符串规格：<c>NAME[=期望]</c> 或 <c>@ADDR[:TYPE][=期望]</c>（运算符 = != &gt;= &lt;= &gt; &lt; ~）。</summary>
    private static VariableSpec? ParseVariableSpecString(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = raw.Trim();

        string left = text;
        string? expect = null;
        string compare = "eq";
        foreach (var op in new[] { "!=", ">=", "<=", "==", "=", ">", "<", "~" })
        {
            int idx = text.IndexOf(op, StringComparison.Ordinal);
            if (idx <= 0) continue;
            left = text[..idx].Trim();
            var expRaw = text[(idx + op.Length)..].Trim();
            expect = expRaw.Length == 0 ? null : expRaw;
            compare = NormalizeCompare(op);
            break;
        }
        if (left.Length == 0) return null;

        if (left.StartsWith("@", StringComparison.Ordinal) || left.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            var addrText = left.StartsWith("@", StringComparison.Ordinal) ? left[1..].Trim() : left;
            string? type = null;
            int colon = addrText.IndexOf(':');
            if (colon > 0)
            {
                type = addrText[(colon + 1)..].Trim();
                addrText = addrText[..colon].Trim();
            }
            if (!TryParseAddress(addrText, out var addr)) return null;
            return new VariableSpec("", addr, string.IsNullOrWhiteSpace(type) ? null : type, null,
                expect, compare, "address");
        }

        return new VariableSpec(left, null, null, null, expect, compare, "symbol");
    }

    private static VariableSpec? ParseVariableSpecObject(JsonElement el)
    {
        string? name = el.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        string? addrRaw = el.TryGetProperty("address", out var ad) && ad.ValueKind == JsonValueKind.String ? ad.GetString() : null;
        ulong? address = TryParseAddress(addrRaw, out var parsed) ? parsed : null;
        string? type = el.TryGetProperty("type", out var ty) && ty.ValueKind == JsonValueKind.String ? ty.GetString() : null;
        int? size = el.TryGetProperty("size", out var sz) && sz.TryGetInt32(out var szv) && szv > 0 ? szv : null;
        string? expect = el.TryGetProperty("expect", out var ex)
            ? ex.ValueKind switch
            {
                JsonValueKind.String => ex.GetString(),
                JsonValueKind.Number => ex.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => null
            }
            : null;
        string? compareRaw = el.TryGetProperty("compare", out var cp) && cp.ValueKind == JsonValueKind.String ? cp.GetString() : null;

        var (expectValue, compare) = SplitExpectOperator(expect, compareRaw);
        if (string.IsNullOrWhiteSpace(name) && address is null) return null;
        return new VariableSpec(name ?? "", address, type, size, expectValue, compare,
            address is not null ? "address" : "symbol");
    }

    /// <summary>把 <c>expect</c> 内嵌的运算符（如 <c>&gt;=100</c>）拆成值与比较方式。</summary>
    private static (string? Expect, string Compare) SplitExpectOperator(string? expect, string? compare)
    {
        var op = NormalizeCompare(compare);
        if (string.IsNullOrWhiteSpace(expect)) return (null, op);
        var text = expect.Trim();
        foreach (var prefix in new[] { "!=", ">=", "<=", "==", "=", ">", "<", "~" })
        {
            if (!text.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var val = text[prefix.Length..].Trim();
            return (val.Length == 0 ? null : val, NormalizeCompare(prefix));
        }
        return (text, op);
    }

    private static string NormalizeCompare(string? raw) => (raw ?? "").Trim().ToLowerInvariant() switch
    {
        "ne" or "!=" or "noteq" or "notequal" => "ne",
        "gt" or ">" => "gt",
        "lt" or "<" => "lt",
        "ge" or ">=" or "gte" => "ge",
        "le" or "<=" or "lte" => "le",
        "contains" or "~" or "in" => "contains",
        _ => "eq"
    };

    /// <summary>解析变量地址与类型，并从目标内存实时读取解码；失败时给出状态与错误码。</summary>
    private VariableRead ResolveAndReadVariable(VariableSpec spec)
    {
        string name = spec.Name;
        string? type = spec.Type;
        int size = spec.Size ?? 0;
        int bitOffset = spec.BitOffset;
        int bitWidth = spec.BitWidth;
        ulong address = 0;
        bool hasAddress = false;

        if (spec.Address is ulong explicitAddr)
        {
            address = explicitAddr;
            hasAddress = true;
            if (string.IsNullOrWhiteSpace(name)) name = $"0x{address:X8}";
        }
        else if (!string.IsNullOrWhiteSpace(name))
        {
            if (_watchList.TryGetValue(name, out var watched))
            {
                address = watched.Address;
                hasAddress = true;
                if (string.IsNullOrWhiteSpace(type)) type = watched.DataType;
                if (size <= 0 && watched.ByteSize > 0) size = watched.ByteSize;
                bitOffset = watched.BitOffset;
                bitWidth = watched.BitWidth;
            }
            else
            {
                var candidates = _artifacts.SearchSymbols(name, 0, "all", true, false, 200, false);
                var sym = candidates.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.Ordinal))
                          ?? candidates.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
                if (sym is not null)
                {
                    address = sym.Address;
                    hasAddress = true;
                    if (string.IsNullOrWhiteSpace(type)) type = sym.TypeName;
                    if (size <= 0 && sym.Size > 0) size = sym.Size;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(type)) type = "u32";
        if (size <= 0) size = MemoryValueDecoder.TotalSize(type, 4);
        size = Math.Clamp(size, 1, 512);

        if (!hasAddress)
        {
            return new VariableRead(spec, name, null, type, size, false, null, "--",
                ErrorCodes.SymbolNotFound, "UNRESOLVED");
        }

        var (ok, data, err) = _arbiter.Backend.ReadMemory(address, size, 0);
        var dv = MemoryValueDecoder.Decode(ok ? data : null, 0, type, bitOffset, bitWidth);
        bool valid = ok && dv.Valid;
        string? error = valid ? null : (ok ? (dv.Error ?? "DECODE_FAILED") : (err ?? "MEMORY_READ_FAILED"));
        return new VariableRead(spec, name, $"0x{address:X8}", type, size, valid, dv.Value,
            valid ? dv.Display : "--", error, valid ? "OK" : "READ_FAILED");
    }

    private static HumanActionVariableSnapshot ToSnapshot(VariableRead r) =>
        new(r.Name, r.Address, r.Type, r.Spec.Expect, r.Spec.Compare, r.Display, r.Value,
            r.Valid, r.Status, r.Error, r.Spec.Source);

    private static bool CompareVariableValue(string expect, string compare, double? value, string display)
    {
        var exp = expect.Trim();
        if (compare == "contains")
            return display.Contains(exp, StringComparison.OrdinalIgnoreCase);

        if (value is double v && TryParseExpectNumber(exp, out var num))
        {
            return compare switch
            {
                "ne" => Math.Abs(v - num) > 1e-9,
                "gt" => v > num,
                "lt" => v < num,
                "ge" => v >= num,
                "le" => v <= num,
                _ => Math.Abs(v - num) <= 1e-9
            };
        }

        bool same = string.Equals(display.Trim(), exp, StringComparison.OrdinalIgnoreCase);
        return compare == "ne" ? !same : same;
    }

    private static bool TryParseExpectNumber(string text, out double value)
    {
        value = 0;
        var t = text.Trim().Replace("_", "");
        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!ulong.TryParse(t[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var u)) return false;
            value = u;
            return true;
        }
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static string? GetStr(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString() : null;

    private static string DefaultHumanActionTitle(string kind) => kind switch
    {
        "button" => "请按下按键",
        "card" => "请刷卡",
        "touch" => "请触摸屏幕",
        "restart" => "请重启设备",
        _ => "需要人工操作"
    };
}
