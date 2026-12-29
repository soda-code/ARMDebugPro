using System.Text.Json;
using ArmDebugPro.Core.Models;

namespace ArmDebugPro.Core.Services;

public sealed record ParamMeta(
    string Key,
    string Type,
    object? DefaultValue,
    bool ReadOnly = false,
    string? EnumSource = null,
    string[]? AllowedValues = null,
    double? Min = null,
    double? Max = null,
    string? Description = null);

public sealed class ParameterStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ParamMeta> _schema = new(StringComparer.Ordinal);
    private readonly string _draftPath;
    private readonly object _draftGate = new();
    private Timer? _draftTimer;

    // 复用序列化配置：每次保存草稿都 new JsonSerializerOptions 会重复走反射元数据缓存
    private static readonly JsonSerializerOptions DraftJsonOptions = new() { WriteIndented = true };

    private const int CurrentDraftSchema = 2;
    private const string DraftSchemaKey = "__schemaVersion";

    // v2 将高频缓冲默认值收敛为低内存配置；升级旧草稿时仅当值仍等于旧默认值才迁移，
    // 用户显式改过的值保留，且迁移后随下次保存写入 v2，不再重复迁移。
    private static readonly Dictionary<string, (object? Legacy, object? Current)> LegacyDefaultMigration = new(StringComparer.Ordinal)
    {
        ["recorder.enabled"] = (true, false),
        ["recorder.ringBufferMinutes"] = (10, 5),
        ["rtt.maxBufferLines"] = (100000, 15000)
    };

    public event Action<IReadOnlyDictionary<string, object?>>? ParametersChanged;

    public ParameterStore(string? draftDirectory = null)
    {
        string dir;
        if (string.IsNullOrWhiteSpace(draftDirectory))
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            dir = Path.Combine(localAppData, "ARMDebugPro");
        }
        else
        {
            dir = draftDirectory;
        }
        Directory.CreateDirectory(dir);
        _draftPath = Path.Combine(dir, "last-session.armproj");
        InitializeDefaults();
        TryRestoreDraft();
    }

    private void Register(ParamMeta meta)
    {
        _schema[meta.Key] = meta;
        _values[meta.Key] = meta.DefaultValue;
    }

    private void InitializeDefaults()
    {
        // probe.*
        Register(new("probe.projectPath", "string", "STM32H743_Motor.armproj"));
        Register(new("probe.vendor", "string", "STMicroelectronics"));
        Register(new("probe.device", "string", "STM32F103C8"));
        Register(new("probe.deviceFamily", "string", "stm32f1", ReadOnly: true));
        Register(new("probe.coreIndex", "int", 0, Min: 0, Max: 3));
        Register(new("probe.ampSyncHalt", "bool", false));
        Register(new("probe.serialNumber", "string", "601012345"));
        Register(new("probe.dllDir", "string", @"C:\Program Files\SEGGER\JLink"));
        Register(new("probe.interface", "string", "SWD", AllowedValues: new[] { "SWD", "JTAG" }));
        Register(new("probe.speedKhz", "int", 4000, Min: 1, Max: 50000));
        Register(new("probe.resetMode", "string", "Normal", AllowedValues: new[] { "Normal", "ConnectUnderReset", "CoreReset" }));
        Register(new("probe.targetPower", "bool", false));
        Register(new("probe.autoConnect", "bool", true));

        // bus.* & recorder.*
        Register(new("bus.lowIntrusionMode", "bool", true));
        Register(new("bus.utilizationWarnThreshold", "int", 75, Min: 50, Max: 95));
        Register(new("bus.maxTimeSliceMs", "int", 5, Min: 1, Max: 20));
        Register(new("recorder.enabled", "bool", false));
        Register(new("recorder.ringBufferMinutes", "int", 5, Min: 1, Max: 60));

        // symbols.*
        Register(new("symbols.elfPath", "string", "build/motor_foc.elf"));
        Register(new("symbols.mapPath", "string", "build/motor_foc.map"));
        Register(new("symbols.core1ElfPath", "string", ""));
        Register(new("symbols.core1MapPath", "string", ""));
        Register(new("symbols.svdPath", "string", "STM32F103.svd"));
        Register(new("symbols.svdSourceMode", "string", "BuiltinFamily", ReadOnly: true, AllowedValues: new[] { "ExternalXml", "BuiltinFamily" }));
        Register(new("symbols.symbolSourcePriority", "string", "Auto", AllowedValues: new[] { "Auto", "ElfFirst", "MapFirst", "Merge" }));
        Register(new("symbols.dwarfParseMode", "string", "FullDwarf", AllowedValues: new[] { "FullDwarf", "SymtabOnly" }));
        Register(new("symbols.demangleCpp", "bool", true));
        Register(new("symbols.autoLocateRttFromElf", "bool", true));
        Register(new("symbols.autoReloadElf", "bool", true));
        Register(new("symbols.hotReloadDebounceMs", "int", 400, Min: 100, Max: 5000));
        Register(new("symbols.cacheEnabled", "bool", true));
        Register(new("symbols.coalesceGapBytes", "int", 64, Min: 0, Max: 1024));

        // mem.*
        Register(new("mem.viewAddress", "string", "0x20000000"));
        Register(new("mem.viewLength", "int", 256, Min: 64, Max: 16384));
        Register(new("mem.wordWidth", "int", 8, AllowedValues: new[] { "8", "16", "32" }));
        Register(new("mem.endianness", "string", "Little", AllowedValues: new[] { "Little", "Big" }));
        Register(new("mem.xipGuardEnabled", "bool", true));
        Register(new("mem.autoPollEnabled", "bool", false));
        Register(new("mem.pollIntervalMs", "int", 500, Min: 100, Max: 5000));

        // flash.*
        Register(new("flash.targetScope", "string", "All", AllowedValues: new[] { "All", "InternalOnly", "ExternalOnly" }));
        Register(new("flash.eraseMode", "string", "Sector", AllowedValues: new[] { "Sector", "Chip", "None" }));
        Register(new("flash.skipUnchangedSectors", "bool", true));
        Register(new("flash.verifyAfterWrite", "bool", true));
        Register(new("flash.resetAndRunAfterFlash", "bool", true));
        Register(new("flash.internal.enabled", "bool", true));
        Register(new("flash.internal.images", "array", new[]
        {
            new { path = "build/motor_foc.elf", baseAddress = "0x08000000", coreIndex = 0, enabled = true }
        }));
        Register(new("flash.external.enabled", "bool", false));
        Register(new("flash.external.algoSource", "string", "BuiltinPreset", AllowedValues: new[] { "BuiltinPreset", "CustomFlm" }));
        Register(new("flash.external.algoPresetId", "string", "W25Q64JV_QSPI"));
        Register(new("flash.external.algoFlmPath", "string", ""));
        Register(new("flash.external.baseAddress", "string", "0x90000000"));
        Register(new("flash.external.algoRamStart", "string", "0x20000000"));
        Register(new("flash.external.algoRamSize", "int", 16384, Min: 4096, Max: 524288));
        Register(new("flash.external.imageSourceMode", "string", "SplitFromMainElf", AllowedValues: new[] { "SplitFromMainElf", "StandaloneFile" }));
        Register(new("flash.external.firmwarePath", "string", ""));
        Register(new("flash.external.fileOffset", "string", "0x00000000"));

        // rtt.*
        Register(new("rtt.searchMode", "string", "Auto"));
        Register(new("rtt.controlBlockAddress", "string", "0x20000400"));
        Register(new("rtt.pollIntervalMs", "int", 10, Min: 1, Max: 100));
        Register(new("rtt.activeChannel", "int", 0, Min: 0, Max: 15));
        Register(new("rtt.logLevelFilter", "string", "ALL"));
        Register(new("rtt.regexFilter", "string", ""));
        Register(new("rtt.autoScroll", "bool", true));
        Register(new("rtt.maxBufferLines", "int", 15000, Min: 1000, Max: 100000));
        Register(new("rtt.macros", "array", new[] { "status", "motor start", "motor stop", "pid dump" }));
        Register(new("rtt.pinnedMacros", "array", new[] { "status", "motor stop" }));

        // watch.*
        Register(new("watch.pollIntervalMs", "int", 120, Min: 1, Max: 5000));
        Register(new("watch.bufferDepth", "int", 10000, Min: 500, Max: 100000));
        Register(new("watch.viewMode", "string", "Waveform", AllowedValues: new[] { "Waveform", "Table", "Replay" }));
        Register(new("watch.triggerMode", "string", "FreeRun", AllowedValues: new[] { "FreeRun", "RisingEdge", "FallingEdge", "Threshold" }));
        Register(new("watch.triggerSymbol", "string", "g_motor.foc.id_ref"));
        Register(new("watch.triggerThreshold", "float", 10.0));
        Register(new("watch.preTriggerRatio", "float", 0.2, Min: 0.0, Max: 0.9));

        // svd.*
        Register(new("svd.selectedPeripheral", "string", "TIM1", EnumSource: "/api/v1/svd/peripherals"));
        Register(new("svd.pinnedPeripherals", "array", new[] { "TIM1", "GPIOA", "RCC" }));
        Register(new("svd.viewMode", "string", "RegisterTable", AllowedValues: new[] { "RegisterTable", "BitFieldEditor" }));
        Register(new("svd.selectedRegister", "string", "CR1"));
        Register(new("svd.autoPollEnabled", "bool", true));
        Register(new("svd.pollIntervalMs", "int", 100, Min: 20, Max: 5000));
        Register(new("svd.skipReadToClear", "bool", true));
        Register(new("svd.skipUnclockedPeripherals", "bool", true));
        Register(new("svd.diffMode", "string", "None", AllowedValues: new[] { "None", "Snapshot", "ResetValue" }));

        // diag.*, logs.*, gateway.*, ui.*
        Register(new("diag.viewMode", "string", "Troubleshoot", AllowedValues: new[] { "Troubleshoot", "EdgeRules", "AuditLogs" }));
        Register(new("diag.autoPollEnabled", "bool", false));
        Register(new("diag.pollIntervalMs", "int", 500, Min: 50, Max: 5000));
        Register(new("logs.pollIntervalMs", "int", 100, Min: 10, Max: 1000));
        Register(new("gateway.port", "int", 5080, Min: 1024, Max: 65535));
        Register(new("gateway.securityMode", "string", "ReadOnly", AllowedValues: new[] { "ReadOnly", "AllowList", "FullAutomation" }));
        Register(new("ui.activePage", "string", "rtt", AllowedValues: new[] { "rtt", "watch", "svd", "memory", "flash", "net", "diag", "settings" }));
        Register(new("ui.sidebarCollapsed", "bool", false));
        Register(new("ui.sidebarGrouped", "bool", true));
        Register(new("ui.navShortcutsEnabled", "bool", true));
        Register(new("ui.inactivePageThrottleMs", "int", 1000, Min: 100, Max: 10000));
    }

    public string SecurityMode
    {
        get
        {
            lock (_gate) return _values.TryGetValue("gateway.securityMode", out var v) ? v?.ToString() ?? "ReadOnly" : "ReadOnly";
        }
    }

    public T Get<T>(string key, T fallback)
    {
        lock (_gate)
        {
            if (!_values.TryGetValue(key, out var raw) || raw is null) return fallback;
            if (raw is T typed) return typed;
            try
            {
                if (raw is JsonElement je)
                    return je.Deserialize<T>() ?? fallback;
                return (T)Convert.ChangeType(raw, typeof(T));
            }
            catch { return fallback; }
        }
    }

    public Dictionary<string, object?> Query(string? prefix = null, string[]? keys = null)
    {
        lock (_gate)
        {
            IEnumerable<KeyValuePair<string, object?>> seq = _values;
            if (!string.IsNullOrWhiteSpace(prefix))
                seq = seq.Where(kv => kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (keys is { Length: > 0 })
            {
                var set = new HashSet<string>(keys, StringComparer.Ordinal);
                seq = seq.Where(kv => set.Contains(kv.Key));
            }
            return seq.ToDictionary(kv => kv.Key, kv => kv.Value);
        }
    }

    public object GetSchema()
    {
        lock (_gate)
        {
            var list = _schema.Values.ToList();
            list.Add(new ParamMeta("watch.symbols[*].*", "object", null, Description: "Wildcard template for per-symbol watch settings"));
            return list;
        }
    }

    public (bool Ok, string? ErrorCode, string? Message, Dictionary<string, object?> Applied) Patch(
        IDictionary<string, object?> updates,
        bool dryRun = false,
        bool isLocalUi = false,
        bool skipReadOnly = false)
    {
        lock (_gate)
        {
            var mode = SecurityMode;
            var staged = new Dictionary<string, object?>(StringComparer.Ordinal);

            foreach (var (key, rawVal) in updates)
            {
                // Security mode enforcement for external callers
                if (!isLocalUi)
                {
                    if (key == "gateway.securityMode")
                        return (false, ErrorCodes.SecurityModeRestricted, "External API cannot modify gateway.securityMode.", new());

                    if (mode == "ReadOnly" &&
                        !(key.StartsWith("ui.") || key.StartsWith("rtt.") || key.StartsWith("mem.")))
                        return (false, ErrorCodes.SecurityModeRestricted, $"ReadOnly mode blocks modifying '{key}'.", new());

                    if (mode == "AllowList" &&
                        (key == "flash.external.algoFlmPath" || key == "probe.dllDir"))
                        return (false, ErrorCodes.SecurityModeRestricted, $"AllowList mode blocks modifying '{key}'.", new());
                }

                if (_schema.TryGetValue(key, out var meta))
                {
                    if (meta.ReadOnly)
                    {
                        // 导入快照时跳过只读/派生参数（如 probe.deviceFamily），其余场景仍拒绝写入
                        if (skipReadOnly) continue;
                        return (false, ErrorCodes.InvalidParamRange, $"Parameter '{key}' is read-only.", new());
                    }

                    object? normalized;
                    try
                    {
                        normalized = NormalizeValue(rawVal, meta);
                    }
                    catch (Exception)
                    {
                        return (false, ErrorCodes.InvalidParamRange,
                            $"Value for '{key}' cannot be converted to type '{meta.Type}'.", new());
                    }
                    if (!ValidateMeta(normalized, meta, out var errMsg))
                        return (false, ErrorCodes.InvalidParamRange, errMsg, new());

                    staged[key] = normalized;
                }
                else if (key.StartsWith("watch.symbols['", StringComparison.Ordinal))
                {
                    staged[key] = rawVal is JsonElement je ? JsonElementToPrimitive(je) : rawVal;
                }
                else
                {
                    return (false, ErrorCodes.InvalidParamRange, $"Unknown parameter key '{key}'.", new());
                }
            }

            // Atomic device family derivation
            if (staged.TryGetValue("probe.device", out var devObj) && devObj is string devName)
            {
                var fam = DeriveDeviceFamily(devName);
                staged["probe.deviceFamily"] = fam;
                staged["svd.diffMode"] = "None";
            }

            if (!dryRun)
            {
                foreach (var (k, v) in staged) _values[k] = v;
                ScheduleDraftSave();
                ParametersChanged?.Invoke(staged);
            }

            return (true, null, null, staged);
        }
    }

    public void Reset(string? prefix = null)
    {
        lock (_gate)
        {
            foreach (var (k, meta) in _schema)
            {
                if (string.IsNullOrWhiteSpace(prefix) || k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    _values[k] = meta.DefaultValue;
            }
            ScheduleDraftSave();
        }
    }

    private static object? JsonElementToPrimitive(JsonElement je) => je.ValueKind switch
    {
        JsonValueKind.String => je.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => je.TryGetInt64(out var l) ? (object)l : je.GetDouble(),
        JsonValueKind.Null => null,
        _ => je.Clone()
    };

    private static object? NormalizeValue(object? raw, ParamMeta meta)
    {
        var v = raw is JsonElement je ? JsonElementToPrimitive(je) : raw;
        if (v is null) return null;
        return meta.Type switch
        {
            "int" => Convert.ToInt32(v),
            "float" => Convert.ToDouble(v),
            "bool" => Convert.ToBoolean(v),
            "string" => v.ToString(),
            _ => v
        };
    }

    private static bool ValidateMeta(object? val, ParamMeta meta, out string error)
    {
        error = string.Empty;
        if (meta.AllowedValues is { Length: > 0 } && val is not null)
        {
            var s = val.ToString() ?? "";
            if (!meta.AllowedValues.Contains(s, StringComparer.OrdinalIgnoreCase))
            {
                error = $"Value '{s}' is not allowed for '{meta.Key}'.";
                return false;
            }
        }
        if ((meta.Min.HasValue || meta.Max.HasValue) && val is not null)
        {
            var num = Convert.ToDouble(val);
            if (meta.Min.HasValue && num < meta.Min.Value)
            {
                error = $"Value {num} for '{meta.Key}' is below minimum {meta.Min.Value}.";
                return false;
            }
            if (meta.Max.HasValue && num > meta.Max.Value)
            {
                error = $"Value {num} for '{meta.Key}' exceeds maximum {meta.Max.Value}.";
                return false;
            }
        }
        return true;
    }

    public static string DeriveDeviceFamily(string device)
    {
        var d = device.ToUpperInvariant();
        if (d.StartsWith("STM32H7")) return "stm32h7";
        if (d.StartsWith("STM32H5") || d.StartsWith("STM32U5") || d.StartsWith("STM32L5") || d.StartsWith("STM32WB") || d.StartsWith("STM32WL")) return "stm32h5";
        if (d.StartsWith("STM32F4") || d.StartsWith("STM32F7") || d.StartsWith("STM32G4") || d.StartsWith("STM32L4")) return "stm32f4";
        if (d.StartsWith("STM32")) return "stm32f1";
        if (d.StartsWith("GD32")) return "gd32";
        if (d.StartsWith("NRF")) return "nrf";
        if (d.StartsWith("LPC")) return "lpc";
        if (d.StartsWith("MK")) return "kinetis";
        if (d.StartsWith("MIMXRT") || d.StartsWith("MCX")) return "imxrt";
        if (d.StartsWith("ATSAM") || d.StartsWith("SAM") || d.StartsWith("PIC32")) return "sam";
        if (d.StartsWith("TM4C") || d.StartsWith("MSP") || d.StartsWith("CC")) return "ti";
        if (d.StartsWith("R7FA")) return "renesas";
        if (d.StartsWith("XMC") || d.StartsWith("CY8C")) return "infineon";
        if (d.StartsWith("EF")) return "silabs";
        return "stm32f1";
    }

    private void ScheduleDraftSave()
    {
        // 复用一个 Timer、只推迟到期时间：原先每次参数变更都 Dispose + new，
        // 连续调参（拖动读取速率、改波特率）时会不断创建线程池对象
        lock (_draftGate)
        {
            if (_draftTimer is null)
                _draftTimer = new Timer(_ => SaveDraftNow(), null, 500, Timeout.Infinite);
            else
                _draftTimer.Change(500, Timeout.Infinite);
        }
    }

    private void SaveDraftNow()
    {
        try
        {
            Dictionary<string, object?> snap;
            lock (_gate) snap = new Dictionary<string, object?>(_values);
            snap[DraftSchemaKey] = CurrentDraftSchema;
            var json = JsonSerializer.Serialize(snap, DraftJsonOptions);
            File.WriteAllText(_draftPath, json);
        }
        catch { /* ignore background draft write failures */ }
    }

    private void TryRestoreDraft()
    {
        try
        {
            if (!File.Exists(_draftPath)) return;
            var json = File.ReadAllText(_draftPath);
            var map = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            if (map is null) return;
            int schema = 0;
            if (map.TryGetValue(DraftSchemaKey, out var schemaEl) && schemaEl.TryGetInt32(out var schemaVal))
                schema = schemaVal;
            foreach (var (k, je) in map)
            {
                if (k == DraftSchemaKey) continue;
                if (_schema.TryGetValue(k, out var meta) && !meta.ReadOnly)
                {
                    var norm = NormalizeValue(je, meta);
                    if (ValidateMeta(norm, meta, out _))
                    {
                        if (schema < CurrentDraftSchema
                            && LegacyDefaultMigration.TryGetValue(k, out var migration)
                            && Equals(norm, migration.Legacy))
                        {
                            norm = migration.Current;
                        }
                        _values[k] = norm;
                    }
                }
            }
            // probe.deviceFamily 为只读派生参数，草稿里不会恢复；按恢复后的器件重新派生，
            // 避免默认族变更或用户曾切换器件时 status.deviceFamily 与实际器件不一致。
            if (_values.TryGetValue("probe.device", out var devObj) && devObj is string devName && !string.IsNullOrWhiteSpace(devName))
                _values["probe.deviceFamily"] = DeriveDeviceFamily(devName);
        }
        catch { /* fallback to clean defaults */ }
    }
}
