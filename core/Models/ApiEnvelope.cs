using System.Text.Json.Serialization;

namespace ArmDebugPro.Core.Models;

public static class ErrorCodes
{
    public const string InvalidParamRange = "INVALID_PARAM_RANGE";
    public const string InvalidDeviceId = "INVALID_DEVICE_ID";
    public const string InvalidDllDir = "INVALID_DLL_DIR";
    public const string InvalidElfFile = "INVALID_ELF_FILE";
    public const string InvalidMapFile = "INVALID_MAP_FILE";
    public const string InvalidSvdFile = "INVALID_SVD_FILE";
    public const string InvalidFlmAlgo = "INVALID_FLM_ALGO";
    public const string UnsupportedArtifactFormat = "UNSUPPORTED_ARTIFACT_FORMAT";
    public const string DwarfInfoMissing = "DWARF_INFO_MISSING";
    public const string ArtifactParseFailed = "ARTIFACT_PARSE_FAILED";
    public const string SymbolNotAddressable = "SYMBOL_NOT_ADDRESSABLE";
    public const string SymbolTypeRequired = "SYMBOL_TYPE_REQUIRED";
    public const string SecurityModeRestricted = "SECURITY_MODE_RESTRICTED";
    public const string TargetDisconnected = "TARGET_DISCONNECTED";
    public const string FlashExclusiveBusy = "FLASH_EXCLUSIVE_BUSY";
    public const string XipNotMapped = "XIP_NOT_MAPPED";
    public const string PeripheralClockDisabled = "PERIPHERAL_CLOCK_DISABLED";
    public const string ReadToClearGuarded = "READ_TO_CLEAR_GUARDED";
    public const string SymbolNotFound = "SYMBOL_NOT_FOUND";
    public const string FlashEraseFailed = "FLASH_ERASE_FAILED";
    public const string FlashProgramFailed = "FLASH_PROGRAM_FAILED";
    public const string FlashVerifyFailed = "FLASH_VERIFY_FAILED";
    public const string MemoryAccessFault = "MEMORY_ACCESS_FAULT";
    public const string RegisterReadFailed = "REGISTER_READ_FAILED";
    public const string RegisterWriteFailed = "REGISTER_WRITE_FAILED";
    public const string RegisterVerifyFailed = "REGISTER_VERIFY_FAILED";
    public const string TargetNotHalted = "TARGET_NOT_HALTED";
    public const string RegisterIndexOutOfRange = "ARM_REG_INDEX_OUT_OF_RANGE";
    public const string RegisterWriteUnsupported = "ARM_REG_WRITE_UNSUPPORTED";
    public const string RuleExpressionInvalid = "RULE_EXPRESSION_INVALID";
    public const string ConfirmFailed = "CONFIRM_FAILED";
}

public sealed record ApiError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("details")] object? Details = null);

public sealed record ApiEnvelope<T>(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("timestampUs")] long TimestampUs,
    [property: JsonPropertyName("securityMode")] string SecurityMode,
    [property: JsonPropertyName("data")] T? Data,
    [property: JsonPropertyName("error")] ApiError? Error)
{
    private static long NowUs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
    private static string NewTraceId() => $"tr-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}";

    public static ApiEnvelope<T> Success(T data, string securityMode) =>
        new(true, NewTraceId(), NowUs(), securityMode, data, null);

    public static ApiEnvelope<object?> Fail(string code, string message, string securityMode, object? details = null) =>
        new(false, NewTraceId(), NowUs(), securityMode, null, new ApiError(code, message, details));
}
