using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using ArmDebugPro.Core.Models;
using ArmDebugPro.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace ArmDebugPro.Core.Gateway;

/// <summary>
/// 现场采集式操作确认请求：确认弹框不再提供「确定 / 取消」按钮，
/// 由网关持续采集变量（符号 / 监控列表）、内存（显式地址）与内核寄存器，
/// 依据期望值或数值变化自动判定是否继续。
/// </summary>
public sealed record HumanActionConfirmRequest(
    string Kind,
    string Title,
    string Message,
    int TimeoutMs,
    IReadOnlyList<HumanActionVariableSnapshot>? Variables = null,
    int PollIntervalMs = 200,
    string Mode = "change");

/// <summary>
/// 自动确认模式下推送给界面的事件（不需要人工点击）：
/// <c>show</c> 弹出提示框、<c>progress</c> 刷新实测值与匹配状态、<c>close</c> 关闭提示框。
/// </summary>
public sealed record HumanActionAutoEvent(
    string Phase,
    string Id,
    HumanActionConfirmRequest Request,
    IReadOnlyList<HumanActionVariableSnapshot> Variables,
    bool AllMatched,
    int ElapsedMs,
    string? Reason);

/// <summary>确认框附带的观测项在弹框时刻的真实读取结果（符号表 / 监控列表 / 显式地址 / 内核寄存器）。</summary>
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

/// <summary>自动确认结果。<see cref="TimedOut"/> 为 true 表示等待超时（按失败结束，不当通过）。</summary>
public sealed record HumanActionConfirmResult(bool Confirmed, bool TimedOut, string? Reason);

public sealed partial class KestrelGatewayHost
{
    /// <summary>
    /// 自动确认模式的界面通知（不等待点击）。为 null 时（headless）端点仍按变量/内存/寄存器自动判定，
    /// 只是没有可视提示，因此自动化脚本在无界面环境下同样可用。
    /// </summary>
    public Action<HumanActionAutoEvent>? HumanActionAutoUi { get; set; }

    /// <summary>正在进行的自动确认会话 id。</summary>
    private readonly ConcurrentDictionary<string, byte> _autoConfirmActive = new();

    /// <summary>已被脚本显式中止的自动确认会话 id（轮询循环每轮检查一次）。</summary>
    private readonly ConcurrentDictionary<string, byte> _autoConfirmCancelled = new();

    /// <summary>
    /// 中止一个进行中的自动确认（由 API 触发；界面已无取消按钮）。
    /// 只有会话确实在跑才返回 true，避免对不存在的 id 报告成功、也不留下永不清理的标记。
    /// </summary>
    public bool CancelAutoConfirm(string id) =>
        !string.IsNullOrWhiteSpace(id)
        && _autoConfirmActive.ContainsKey(id)
        && _autoConfirmCancelled.TryAdd(id, 0);

    /// <summary>供桌面宿主写入一条审计日志（如确认框已送达界面）。</summary>
    public void LogAudit(string source, string level, string message) =>
        AddAuditLog(new { ts = DateTime.Now.ToString("HH:mm:ss.fff"), source, level, message });

    /// <summary>一次确认框最多附带的观测项数，避免弹框渲染与读取开销过大。</summary>
    private const int MaxConfirmVariables = 48;

    /// <summary>默认采集时最多带入的监控变量数（寄存器另行补充）。</summary>
    private const int MaxDefaultWatchVariables = 16;

    private sealed record VariableSpec(
        string Name,
        ulong? Address,
        string? Type,
        int? Size,
        string? Expect,
        string Compare,
        string Source,
        int BitOffset = 0,
        int BitWidth = 0,
        int? RegisterIndex = null);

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

    /// <summary>一轮读取内复用同一份寄存器快照，避免每个寄存器各自触发一次 DLL 批量读取。</summary>
    private sealed class RegisterReadCache
    {
        public bool Loaded { get; set; }
        public IReadOnlyList<CoreRegister>? Registers { get; set; }
        public string? Error { get; set; }
    }

    private void MapUserConfirmEndpoints(WebApplication app)
    {
        // --- 现场采集自动确认 ---
        // 语义：调用即阻塞，网关按「变量 / 内存 / 寄存器」自动判定，满足条件立即放行，超时按失败结束。
        // 观测项来源（可组合）：
        //   variables：符号名 / 监控变量 / @地址 / reg:寄存器，可带 =期望值；
        //   memory：显式内存地址（0x...）；
        //   registers：内核寄存器（R0-R15 / xPSR / MSP / PSP）；
        //   均未给出时默认组合「监控列表变量 + 内核寄存器」。
        // 判定规则：只要存在期望值，就要求全部期望值满足；否则以「任一项相对基线发生变化」作为判定通过。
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
            int timeoutMs = 60000;
            if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("timeoutMs", out var to) && to.TryGetInt32(out var tv))
                timeoutMs = Math.Clamp(tv, 1000, 600000);
            int pollIntervalMs = 200;
            if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("pollIntervalMs", out var pi) && pi.TryGetInt32(out var piv))
                pollIntervalMs = Math.Clamp(piv, 50, 5000);

            // 弹框前：解析观测项（变量 / 内存 / 寄存器）并从目标读取真实值作为基线
            var specs = ParseConfirmSpecs(body);
            if (specs.Count == 0)
                return Fail(400, ErrorCodes.InvalidParamRange,
                    "没有可采集的观测项：请添加变量（如 g_flag=1）、内存（如 @0x20000000:u32=0x1234）或寄存器（如 reg:R0=0x20000000）。");

            bool expectMode = specs.Any(s => s.Expect is not null);
            var before = ReadAll(specs);

            // 变化检测模式必须有可读基线，否则无从判断；直接报错而不是空转到超时
            if (!expectMode && !before.Any(r => r.Valid))
                return Fail(409, ErrorCodes.ConfirmFailed,
                    "自动确认缺少判定依据：变量 / 内存 / 寄存器均不可读（请确认探针已连接、内核已 Halt，或改用带期望值的写法）。");

            var req = new HumanActionConfirmRequest(kind, title, message, timeoutMs,
                before.Select(ToSnapshot).ToList(), pollIntervalMs, expectMode ? "expect" : "change");

            // 允许调用方自带 id，便于脚本侧直接 confirm-cancel 中止
            var requestedId = GetStr(body, "id");
            var autoId = string.IsNullOrWhiteSpace(requestedId)
                ? "auto-" + Guid.NewGuid().ToString("N")
                : requestedId;
            var ui = HumanActionAutoUi;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool matched = false, cancelled = false;
            List<VariableRead> after = before;

            // 先登记再通知界面：界面/脚本一拿到 id 就取消也能命中
            _autoConfirmActive[autoId] = 0;
            ui?.Invoke(new HumanActionAutoEvent("show", autoId, req,
                before.Select(ToSnapshot).ToList(), false, 0, null));

            try
            {
                while (true)
                {
                    after = ReadAll(specs);
                    matched = expectMode
                        ? AllExpectMatched(specs, after)
                        : AnyValueChanged(before, after);
                    int elapsed = (int)sw.ElapsedMilliseconds;

                    // 每轮都把实测值推给界面，避免「弹出后一直显示旧值」的错觉
                    ui?.Invoke(new HumanActionAutoEvent("progress", autoId, req,
                        after.Select(ToSnapshot).ToList(), matched, elapsed, null));

                    if (matched) break;
                    if (_autoConfirmCancelled.TryRemove(autoId, out _)) { cancelled = true; break; }
                    if (elapsed >= timeoutMs) break;
                    await Task.Delay(pollIntervalMs);
                }
            }
            finally
            {
                _autoConfirmActive.TryRemove(autoId, out _);
                _autoConfirmCancelled.TryRemove(autoId, out _);
            }

            string reason = matched
                ? (expectMode ? "auto-confirmed" : "auto-changed")
                : cancelled
                    ? "auto-cancelled"
                    : "auto-timeout";
            var result = new HumanActionConfirmResult(matched, !matched && !cancelled, reason);
            int elapsedMs = (int)sw.ElapsedMilliseconds;

            ui?.Invoke(new HumanActionAutoEvent("close", autoId, req,
                after.Select(ToSnapshot).ToList(), matched, elapsedMs, reason));

            // 前后对比：区分「本来就这样」和「操作后变化」，结果随响应返回供自动化断言
            var analysis = new List<object>(specs.Count);
            int matchedCount = 0, expectCount = 0, changedCount = 0;

            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                var b = before[i];
                var a = after[i];
                bool valid = a.Valid || b.Valid;
                bool? varMatched = null;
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
                    varMatched = CompareVariableValue(spec.Expect, spec.Compare, pick.Value, pick.Display);
                    status = varMatched.Value ? "OK" : "MISMATCH";
                }

                bool changed = b.Valid && a.Valid
                    && (b.Value != a.Value || !string.Equals(b.Display, a.Display, StringComparison.Ordinal));
                if (changed) changedCount++;
                if (spec.Expect is not null)
                {
                    expectCount++;
                    if (status == "OK") matchedCount++;
                }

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
                    matched = varMatched,
                    status,
                    error
                });
            }

            bool allMatched = matchedCount == expectCount;
            if (expectMode)
            {
                AddAuditLog(new
                {
                    ts = DateTime.Now.ToString("HH:mm:ss.fff"),
                    source = "UI",
                    level = result.Confirmed ? "INFO" : "WARN",
                    message = result.Confirmed
                        ? $"自动确认通过（期望值达标）: {title}，{matchedCount}/{expectCount} 项符合预期"
                        : cancelled
                            ? $"自动确认已取消: {title}"
                            : $"自动确认超时未满足: {title}，{matchedCount}/{expectCount} 项符合预期"
                });
            }
            else
            {
                AddAuditLog(new
                {
                    ts = DateTime.Now.ToString("HH:mm:ss.fff"),
                    source = "UI",
                    level = result.Confirmed ? "INFO" : "WARN",
                    message = result.Confirmed
                        ? $"自动确认通过（检测到变量/内存/寄存器变化）: {title}，{changedCount} 项变化"
                        : cancelled
                            ? $"自动确认已取消: {title}"
                            : $"自动确认超时（未检测到变化）: {title}"
                });
            }

            return Ok(new
            {
                id = autoId,
                confirmed = result.Confirmed,
                timedOut = result.TimedOut,
                reason = result.Reason,
                mode = req.Mode,
                elapsedMs,
                allMatched,
                matchedCount,
                expectCount,
                changedCount,
                variables = analysis
            });
        });

        // 脚本主动中止进行中的自动确认（界面已无取消按钮）
        app.MapPost("/api/v1/ui/confirm-cancel", async (HttpContext ctx) =>
        {
            string? id = ctx.Request.Query["id"];
            if (string.IsNullOrWhiteSpace(id))
            {
                var raw = await new StreamReader(ctx.Request.Body).ReadToEndAsync();
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(raw);
                        id = GetStr(doc.RootElement, "id");
                    }
                    catch { return Fail(400, ErrorCodes.InvalidParamRange, "Invalid JSON body."); }
                }
            }
            if (string.IsNullOrWhiteSpace(id))
                return Fail(400, ErrorCodes.InvalidParamRange, "缺少要中止的自动确认 id。");

            return Ok(new { id, cancelled = CancelAutoConfirm(id) });
        });
    }

    // --- 观测项来源：变量（符号 / 监控列表）、内存（显式地址）、寄存器 ---

    private List<VariableSpec> ParseConfirmSpecs(JsonElement body)
    {
        var specs = new List<VariableSpec>();
        bool hasExplicit = false;

        // 显式变量：符号名 / @地址 / reg:寄存器（字符串或对象）
        if (body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("variables", out var vars)
            && vars.ValueKind == JsonValueKind.Array)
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
            hasExplicit |= specs.Count > 0;
        }

        // 显式内存地址：0x... 或 @0x...
        if (body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("memory", out var mem)
            && mem.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in mem.EnumerateArray())
            {
                var spec = el.ValueKind switch
                {
                    JsonValueKind.String => ParseMemorySpec(el.GetString()),
                    JsonValueKind.Object => ParseVariableSpecObject(el),
                    _ => null
                };
                if (spec is not null && spec.Address is not null)
                {
                    specs.Add(spec);
                    hasExplicit = true;
                }
                if (specs.Count >= MaxConfirmVariables) return specs;
            }
        }

        // 显式内核寄存器：R0-R15 / xPSR / MSP / PSP
        if (body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("registers", out var regs)
            && regs.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in regs.EnumerateArray())
            {
                var spec = el.ValueKind switch
                {
                    JsonValueKind.String => ParseRegisterSpecString(el.GetString()),
                    JsonValueKind.Object => ParseRegisterSpecObject(el),
                    _ => null
                };
                if (spec is not null)
                {
                    specs.Add(spec);
                    hasExplicit = true;
                }
                if (specs.Count >= MaxConfirmVariables) return specs;
            }
        }

        if (hasExplicit) return specs;

        // 未显式给出观测项：自动结合「监控变量 + 内核寄存器」做现场采集
        bool includeWatch = !(body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("includeWatch", out var iw)
            && iw.ValueKind == JsonValueKind.False);
        if (includeWatch)
        {
            foreach (var w in _watchList.Values
                         .OrderBy(w => w.Path, StringComparer.Ordinal)
                         .Take(MaxDefaultWatchVariables))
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
        }

        bool includeRegisters = !(body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("includeRegisters", out var ir)
            && ir.ValueKind == JsonValueKind.False);
        if (includeRegisters) AddDefaultRegisterSpecs(specs);

        return specs;
    }

    /// <summary>未显式指定观测项时补充内核寄存器；目标未暂停（寄存器不可读）时自动跳过。</summary>
    private void AddDefaultRegisterSpecs(List<VariableSpec> specs)
    {
        var (ok, regs, _) = _arbiter.Backend.GetCoreRegisters(0);
        if (!ok || regs is null) return;
        foreach (var r in regs)
            specs.Add(new VariableSpec(CanonicalRegisterName(r.Index), null, "u32", 4,
                null, "eq", "register", 0, 0, r.Index));
    }

    /// <summary>字符串规格：<c>NAME[=期望]</c> / <c>@ADDR[:TYPE][=期望]</c> / <c>reg:REG[=期望]</c>（运算符 = != &gt;= &lt;= &gt; &lt; ~）。</summary>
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

        // 寄存器：reg:R0 / $R0（显式前缀，避免与同名符号混淆）
        if (left.StartsWith("reg:", StringComparison.OrdinalIgnoreCase) || left.StartsWith("$", StringComparison.Ordinal))
            return ParseRegisterSpec(left, expect, compare, "register");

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

    /// <summary>memory 数组的字符串项：必须给出地址（0x... / @0x...），来源标记为 memory。</summary>
    private static VariableSpec? ParseMemorySpec(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = raw.Trim();
        if (!text.StartsWith("@", StringComparison.Ordinal)
            && !text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return null;
        var spec = ParseVariableSpecString(text);
        return spec is null ? null : spec with { Source = "memory" };
    }

    private static VariableSpec? ParseVariableSpecObject(JsonElement el)
    {
        string? source = el.TryGetProperty("source", out var src) && src.ValueKind == JsonValueKind.String
            ? src.GetString()
            : null;
        if (string.Equals(source, "register", StringComparison.OrdinalIgnoreCase)
            || el.TryGetProperty("register", out _))
            return ParseRegisterSpecObject(el);

        string? name = el.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        string? addrRaw = el.TryGetProperty("address", out var ad) && ad.ValueKind == JsonValueKind.String ? ad.GetString() : null;
        ulong? address = TryParseAddress(addrRaw, out var parsed) ? parsed : null;
        string? type = el.TryGetProperty("type", out var ty) && ty.ValueKind == JsonValueKind.String ? ty.GetString() : null;
        int? size = el.TryGetProperty("size", out var sz) && sz.TryGetInt32(out var szv) && szv > 0 ? szv : null;
        string? expect = ReadExpectText(el);
        string? compareRaw = el.TryGetProperty("compare", out var cp) && cp.ValueKind == JsonValueKind.String ? cp.GetString() : null;

        var (expectValue, compare) = SplitExpectOperator(expect, compareRaw);
        if (string.IsNullOrWhiteSpace(name) && address is null) return null;
        string specSource = address is not null
            ? (string.Equals(source, "memory", StringComparison.OrdinalIgnoreCase) ? "memory" : "address")
            : "symbol";
        return new VariableSpec(name ?? "", address, type, size, expectValue, compare, specSource);
    }

    private static VariableSpec? ParseRegisterSpecObject(JsonElement el)
    {
        string? name = el.TryGetProperty("register", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() : null;
        if (string.IsNullOrWhiteSpace(name)
            && el.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
            name = n.GetString();
        string? expect = ReadExpectText(el);
        string? compareRaw = el.TryGetProperty("compare", out var cp) && cp.ValueKind == JsonValueKind.String ? cp.GetString() : null;
        var (expectValue, compare) = SplitExpectOperator(expect, compareRaw);
        return ParseRegisterSpec(name, expectValue, compare, "register");
    }

    private static string? ReadExpectText(JsonElement el) =>
        el.TryGetProperty("expect", out var ex)
            ? ex.ValueKind switch
            {
                JsonValueKind.String => ex.GetString(),
                JsonValueKind.Number => ex.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => null
            }
            : null;

    // ARM Cortex-M 内核寄存器别名（编号与 SEGGER J-Link 一致：0-15=R0-R15, 16=xPSR, 17=MSP, 18=PSP）
    private static readonly Dictionary<string, int> RegisterIndexByName = BuildRegisterIndexMap();

    private static Dictionary<string, int> BuildRegisterIndexMap()
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i <= 15; i++) map[$"R{i}"] = i;
        map["SP"] = 13;
        map["LR"] = 14;
        map["PC"] = 15;
        map["XPSR"] = 16;
        map["MSP"] = 17;
        map["PSP"] = 18;
        return map;
    }

    private static string CanonicalRegisterName(int index) => index switch
    {
        >= 0 and <= 12 => $"R{index}",
        13 => "SP",
        14 => "LR",
        15 => "PC",
        16 => "xPSR",
        17 => "MSP",
        18 => "PSP",
        _ => $"R{index}"
    };

    private static VariableSpec? ParseRegisterSpec(string? rawName, string? expect, string compare, string source)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return null;
        var name = rawName.Trim();
        if (name.StartsWith("$", StringComparison.Ordinal)) name = name[1..].Trim();
        if (name.StartsWith("reg:", StringComparison.OrdinalIgnoreCase)) name = name[4..].Trim();
        if (!RegisterIndexByName.TryGetValue(name, out int index)) return null;
        return new VariableSpec(CanonicalRegisterName(index), null, "u32", 4, expect, compare, source, 0, 0, index);
    }

    /// <summary>registers 数组的字符串项：<c>R0</c> / <c>R0=期望</c>。</summary>
    private static VariableSpec? ParseRegisterSpecString(string? raw)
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
        return ParseRegisterSpec(left, expect, compare, "register");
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

    // --- 读取：一轮内多个观测项共享同一份寄存器快照 ---

    private List<VariableRead> ReadAll(List<VariableSpec> specs)
    {
        var cache = new RegisterReadCache();
        return specs.Select(s => ResolveAndReadVariable(s, cache)).ToList();
    }

    /// <summary>解析变量地址与类型，并从目标内存实时读取解码；寄存器走内核寄存器读取。失败时给出状态与错误码。</summary>
    private VariableRead ResolveAndReadVariable(VariableSpec spec, RegisterReadCache registerCache)
    {
        if (spec.RegisterIndex is int registerIndex)
            return ReadRegister(spec, registerIndex, registerCache);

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

    /// <summary>读取一个内核寄存器。目标运行中/未连接时后端直接返回错误码，不会弹出 J-Link 原生错误框。</summary>
    private VariableRead ReadRegister(VariableSpec spec, int registerIndex, RegisterReadCache cache)
    {
        if (!cache.Loaded)
        {
            cache.Loaded = true;
            var (ok, regs, err) = _arbiter.Backend.GetCoreRegisters(0);
            cache.Registers = ok ? regs : null;
            cache.Error = ok ? null : (err ?? ErrorCodes.RegisterReadFailed);
        }

        var reg = cache.Registers?.FirstOrDefault(r => r.Index == registerIndex);
        if (reg is null)
        {
            return new VariableRead(spec, spec.Name, null, "u32", 4, false, null, "--",
                cache.Error ?? ErrorCodes.RegisterReadFailed, "READ_FAILED");
        }

        return new VariableRead(spec, spec.Name, null, "u32", 4, true, reg.Value,
            $"0x{reg.Value:X8}", null, "OK");
    }

    private static HumanActionVariableSnapshot ToSnapshot(VariableRead r) =>
        new(r.Name, r.Address, r.Type, r.Spec.Expect, r.Spec.Compare, r.Display, r.Value,
            r.Valid, r.Status, r.Error, r.Spec.Source);

    /// <summary>判定所有「带期望值」的观测项是否都已满足——期望值模式下的放行条件。</summary>
    private static bool AllExpectMatched(List<VariableSpec> specs, List<VariableRead> reads)
    {
        for (int i = 0; i < specs.Count; i++)
        {
            var spec = specs[i];
            if (spec.Expect is null) continue;
            var r = reads[i];
            if (!r.Valid) return false;
            if (!CompareVariableValue(spec.Expect, spec.Compare, r.Value, r.Display)) return false;
        }
        return true;
    }

    /// <summary>变化检测模式：任一可读观测项相对基线发生变化即视为操作已生效。</summary>
    private static bool AnyValueChanged(List<VariableRead> before, List<VariableRead> after)
    {
        for (int i = 0; i < before.Count && i < after.Count; i++)
        {
            var b = before[i];
            var a = after[i];
            if (!b.Valid || !a.Valid) continue;
            if (b.Value != a.Value) return true;
            if (!string.Equals(b.Display, a.Display, StringComparison.Ordinal)) return true;
        }
        return false;
    }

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
