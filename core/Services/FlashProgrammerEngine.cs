using ArmDebugPro.Core.Models;

namespace ArmDebugPro.Core.Services;

public sealed record FlashStageLog(int Stage, string Title, string Status, double DurationMs, string Detail);

public sealed class FlashProgrammerEngine
{
    private readonly ParameterStore _params;
    private readonly JLinkBusArbiter _arbiter;
    private readonly FlashAlgorithmLoader _algo = new();

    public bool IsBusy { get; private set; }
    public int ProgressPct { get; private set; }

    public FlashProgrammerEngine(ParameterStore paramStore, JLinkBusArbiter arbiter)
    {
        _params = paramStore;
        _arbiter = arbiter;
    }

    public object GetAlgorithmsInfo() => new
    {
        device = _params.Get("probe.device", "STM32H7R7L8"),
        // 片内 Flash 区间只来自已加载的片内算法（DeviceType=1），没有算法时返回 null，不写死容量
        internalFlash = InternalFlashRegion(),
        validSramBounds = new { start = "0x20000000", sizeBytes = 512 * 1024 },
        externalPresets = new[]
        {
            new { id = "W25Q64JV_QSPI", name = "Winbond W25Q64JV (8MB QSPI)", baseAddress = "0x90000000", pageSize = 256, sectorSize = 4096 },
            new { id = "W25Q128JV_QSPI", name = "Winbond W25Q128JV (16MB QSPI)", baseAddress = "0x90000000", pageSize = 256, sectorSize = 4096 },
            new { id = "MX25L6433F_OSPI", name = "Macronix MX25L6433F (8MB OSPI)", baseAddress = "0x90000000", pageSize = 256, sectorSize = 4096 },
            new { id = "MT25QL128ABA", name = "Micron MT25QL128ABA (16MB QSPI)", baseAddress = "0x90000000", pageSize = 256, sectorSize = 4096 },
            new { id = "IS25LP064A", name = "ISSI IS25LP064A (8MB QSPI)", baseAddress = "0x90000000", pageSize = 256, sectorSize = 4096 }
        },
        algorithm = GetAlgorithmState()
    };

    /// <summary>片内 Flash 区间：取已加载的片内算法（DeviceType=1），未加载返回 null（不写死容量）。</summary>
    private object? InternalFlashRegion()
    {
        var onchip = _algo.Algorithms.FirstOrDefault(a => a.DeviceType == 1);
        return onchip is null
            ? null
            : new
            {
                baseAddress = $"0x{onchip.BaseAddress:X8}",
                addressRange = onchip.AddressRange,
                sizeBytes = onchip.DeviceSizeBytes,
                sizeLabel = onchip.SizeLabel,
                sectorSizeBytes = onchip.PageSizeBytes,
                fromAlgorithm = onchip.DeviceName
            };
    }

    /// <summary>下载算法表：未加载时 algorithms 为空数组，不含任何占位信息。</summary>
    public object GetAlgorithmState()
    {
        var list = _algo.Algorithms;
        return new
        {
            loaded = list.Count > 0,
            count = list.Count,
            lastError = _algo.LastError,
            algorithms = list.Select(a => new
            {
                description = a.DeviceName,
                deviceTypeName = a.DeviceTypeName,
                deviceType = a.DeviceType,
                baseAddress = $"0x{a.BaseAddress:X8}",
                deviceSizeBytes = a.DeviceSizeBytes,
                sizeLabel = a.SizeLabel,
                addressRange = a.AddressRange,
                pageSizeBytes = a.PageSizeBytes,
                blankValue = $"0x{a.BlankValue:X2}",
                programTimeoutMs = a.ProgramTimeoutMs,
                eraseTimeoutMs = a.EraseTimeoutMs,
                ramStart = $"0x{a.RamStart:X8}",
                imageSizeBytes = a.ImageSizeBytes,
                loadedToTarget = a.LoadedToTarget,
                loadMessage = a.LoadMessage,
                fileName = a.FileName,
                filePath = a.FilePath,
                fileSizeBytes = a.FileSizeBytes,
                sha256 = a.Sha256,
                entryPoints = a.EntryPoints.Select(e => new { name = e.Name, address = e.AddressHex }).ToArray()
            }).ToArray()
        };
    }

    public (bool Ok, string? ErrorCode, string Message, object Result) RemoveAlgorithm(int index)
    {
        if (!_algo.Remove(index))
            return (false, ErrorCodes.InvalidFlmAlgo, $"算法索引 {index} 不存在", new { message = $"算法索引 {index} 不存在" });

        return (true, null, "已移除下载算法", new { message = "已移除下载算法", algorithm = GetAlgorithmState() });
    }

    public (bool Ok, string? ErrorCode, string Message, object Result) LoadAlgorithm(string path, bool loadToTarget)
    {
        var (ok, err, msg, _) = _algo.Load(path, loadToTarget, _arbiter, _params);
        return ok
            ? (true, null, msg, new { message = msg, algorithm = GetAlgorithmState() })
            : (false, err, msg, new { message = msg });
    }

    public async Task<(bool Ok, string? ErrorCode, string Message, object Result)> ProgramAsync(
        string targetScope, string eraseMode, bool verify, bool resetAndRun)
    {
        const string busyMsg = "另一个烧录会话正在进行。";
        if (IsBusy)
            return (false, ErrorCodes.FlashExclusiveBusy, busyMsg, new { message = busyMsg });

        const string offlineMsg = "探针未连接：请先连接 J-Link 再执行烧录。";
        if (_arbiter.Backend.State is ProbeLifecycleState.Disconnected)
            return (false, ErrorCodes.TargetDisconnected, offlineMsg, new { message = offlineMsg });

        var algs = _algo.Algorithms;
        if (algs.Count == 0)
        {
            const string noAlgoMsg = "未加载下载算法：请先在「2. 下载算法」中添加对应的 .FLM 文件。";
            return (false, ErrorCodes.InvalidFlmAlgo, noAlgoMsg, new { message = noAlgoMsg });
        }

        // 算法已就绪，但真实的擦除/编程/校验调用尚未接通，不返回伪造结果
        await Task.Yield();
        const string notImplementedMsg = "下载算法已就绪，但真实擦除/编程调用尚未接通（未实现 Flash 算法执行流程）。";
        return (false, ErrorCodes.FlashProgramFailed, notImplementedMsg, new
        {
            message = notImplementedMsg,
            algorithms = algs.Select(a => a.DeviceName).ToArray(),
            loadedToTarget = algs.Select(a => a.LoadedToTarget).ToArray(),
            targetScope,
            eraseMode,
            verify,
            resetAndRun
        });
    }

    public async Task<(bool Ok, string? ErrorCode, string Message, object Result)> EraseAsync(string targetScope, string eraseMode)
    {
        const string busyMsg = "另一个擦除会话正在进行。";
        if (IsBusy) return (false, ErrorCodes.FlashExclusiveBusy, busyMsg, new { message = busyMsg });

        const string offlineMsg = "探针未连接：请先连接 J-Link 再执行擦除。";
        if (_arbiter.Backend.State is ProbeLifecycleState.Disconnected)
            return (false, ErrorCodes.TargetDisconnected, offlineMsg, new { message = offlineMsg });

        await Task.Yield();
        const string notImplementedMsg = "Flash 擦除尚未实现真实 J-Link 下载流程，已拒绝返回伪造结果。";
        return (false, ErrorCodes.FlashEraseFailed, notImplementedMsg, new
        {
            message = notImplementedMsg,
            targetScope,
            eraseMode
        });
    }
}
