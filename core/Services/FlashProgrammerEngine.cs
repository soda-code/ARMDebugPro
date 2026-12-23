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
        string targetScope, string eraseMode, bool verify, bool resetAndRun, string? artifactPath = null)
    {
        const string busyMsg = "另一个烧录会话正在进行。";
        if (IsBusy)
            return (false, ErrorCodes.FlashExclusiveBusy, busyMsg, new { message = busyMsg });

        const string offlineMsg = "探针未连接：请先连接 J-Link 再执行烧录。";
        if (_arbiter.Backend.State is ProbeLifecycleState.Disconnected)
            return (false, ErrorCodes.TargetDisconnected, offlineMsg, new { message = offlineMsg });

        if (string.IsNullOrWhiteSpace(artifactPath) || !File.Exists(artifactPath))
        {
            const string noFileMsg = "未找到可下载的编译产物：请先加载 .elf / .axf / .hex / .bin 镜像。";
            return (false, ErrorCodes.InvalidElfFile, noFileMsg, new { message = noFileMsg });
        }

        IsBusy = true;
        ProgressPct = 0;
        string? tempHex = null;
        try
        {
            var prep = await Task.Run(() => PrepareDownloadFile(artifactPath, targetScope));
            if (!prep.Ok)
                return (false, ErrorCodes.FlashProgramFailed, prep.Error ?? "准备下载文件失败", new { message = prep.Error });

            tempHex = prep.TempFile;
            var backend = _arbiter.Backend;
            var jlink = backend as JLinkProbeBackend;
            if (jlink is not null)
            {
                // 烧录/擦除期间切到用户所选真实器件以启用 J-Link 内置 Flash 算法，完成后恢复低内存内核连接
                var (exactOk, exactErr) = jlink.EnterExactDeviceMode();
                if (!exactOk)
                {
                    var exactMsg = $"切换烧录器件失败：{exactErr}";
                    return (false, ErrorCodes.FlashProgramFailed, exactMsg, new { message = exactMsg });
                }
            }
            try
            {
                var (eraseOk, eraseErr) = eraseMode == "Chip"
                    ? await Task.Run(() => backend.EraseChip())
                    : (true, null);
                if (!eraseOk)
                {
                    var msg = $"全片擦除失败：{eraseErr}";
                    return (false, ErrorCodes.FlashEraseFailed, msg, new { message = msg });
                }

                ProgressPct = 5;
                var (dlOk, dlErr) = await Task.Run(() => backend.DownloadFile(prep.FilePath, prep.Address));
                if (!dlOk)
                {
                    var msg = $"程序下载失败：{dlErr}";
                    return (false, ErrorCodes.FlashProgramFailed, msg, new
                    {
                        message = msg,
                        filePath = artifactPath,
                        targetScope,
                        eraseMode
                    });
                }

                // 下载完成后按需复位运行，否则保持暂停
                if (resetAndRun)
                    backend.CoreControl("reset");
                else
                    backend.CoreControl("halt");

                ProgressPct = 100;
                var okMsg = $"下载完成：{Path.GetFileName(artifactPath)}（{prep.Description}，{prep.Bytes} B）";
                return (true, null, okMsg, new
                {
                    message = okMsg,
                    filePath = artifactPath,
                    downloadFile = Path.GetFileName(prep.FilePath),
                    bytes = prep.Bytes,
                    segments = prep.Segments,
                    targetScope,
                    eraseMode,
                    verify,
                    resetAndRun,
                    engine = "JLinkNative"
                });
            }
            finally
            {
                jlink?.ExitExactDeviceMode();
            }
        }
        finally
        {
            if (tempHex is not null)
            {
                try { File.Delete(tempHex); } catch { /* ignore */ }
            }
            IsBusy = false;
        }
    }

    public async Task<(bool Ok, string? ErrorCode, string Message, object Result)> EraseAsync(string targetScope, string eraseMode)
    {
        const string busyMsg = "另一个擦除会话正在进行。";
        if (IsBusy) return (false, ErrorCodes.FlashExclusiveBusy, busyMsg, new { message = busyMsg });

        const string offlineMsg = "探针未连接：请先连接 J-Link 再执行擦除。";
        if (_arbiter.Backend.State is ProbeLifecycleState.Disconnected)
            return (false, ErrorCodes.TargetDisconnected, offlineMsg, new { message = offlineMsg });

        if (targetScope == "ExternalOnly")
        {
            const string scopeMsg = "J-Link 原生全片擦除仅支持片内 Flash；片外 Flash 请直接执行下载（按需扇区擦除）。";
            return (false, ErrorCodes.FlashEraseFailed, scopeMsg, new { message = scopeMsg });
        }

        IsBusy = true;
        ProgressPct = 0;
        try
        {
            var (ok, err) = await Task.Run(() => _arbiter.Backend.EraseChip());
            if (!ok)
            {
                var msg = $"擦除失败：{err}";
                return (false, ErrorCodes.FlashEraseFailed, msg, new { message = msg, targetScope, eraseMode });
            }
            ProgressPct = 100;
            return (true, null, "片内 Flash 整片擦除完成", new { message = "片内 Flash 整片擦除完成", targetScope, eraseMode });
        }
        finally
        {
            IsBusy = false;
        }
    }

    private sealed record DownloadPrep(string FilePath, uint Address, int Bytes, string Description, List<object> Segments, bool Ok, string? Error, string? TempFile = null);

    /// <summary>把 .elf/.axf/.out/.hex 按下载范围转换为 J-Link 可下载的 Intel HEX；.bin 直接透传。</summary>
    private DownloadPrep PrepareDownloadFile(string artifactPath, string targetScope)
    {
        var ext = Path.GetExtension(artifactPath).ToLowerInvariant();
        try
        {
            if (ext == ".bin")
            {
                ulong baseAddr = ParseBaseAddress(_params.Get("flash.binBaseAddress", "0x08000000"));
                if (!IsFlashAddress(baseAddr, targetScope))
                    return FailPrep($"BIN 起始地址 0x{baseAddr:X8} 不在当前下载范围内");
                var len = (int)new FileInfo(artifactPath).Length;
                return new DownloadPrep(artifactPath, (uint)baseAddr, len, $"BIN @ 0x{baseAddr:X8}",
                    new List<object> { new { address = $"0x{baseAddr:X8}", size = len } }, true, null);
            }

            if (ext is ".hex" or ".ihex")
            {
                var segments = ParseIntelHex(artifactPath);
                var filtered = segments.Where(s => IsFlashAddress(s.Address, targetScope)).ToList();
                if (filtered.Count == 0)
                    return FailPrep("HEX 中没有落在当前下载范围内的 Flash 数据");
                var hex = BuildIntelHex(filtered);
                var tmp = WriteTempHex(hex);
                return new DownloadPrep(tmp, 0, filtered.Sum(s => s.Data.Length), "HEX",
                    filtered.Select(s => (object)new { address = $"0x{s.Address:X8}", size = s.Data.Length }).ToList(), true, null, tmp);
            }

            if (ext is ".elf" or ".axf" or ".out")
            {
                var segments = ParseElfLoadSegments(artifactPath);
                var filtered = segments.Where(s => IsFlashAddress(s.Address, targetScope)).ToList();
                if (filtered.Count == 0)
                    return FailPrep("镜像中没有落在当前下载范围内的 Flash 段（可能仅包含 RAM 数据，或下载范围不匹配）");
                var hex = BuildIntelHex(filtered);
                var tmp = WriteTempHex(hex);
                return new DownloadPrep(tmp, 0, filtered.Sum(s => s.Data.Length), "ELF/AXF",
                    filtered.Select(s => (object)new { address = $"0x{s.Address:X8}", size = s.Data.Length }).ToList(), true, null, tmp);
            }

            if (ext is ".srec" or ".s19" or ".mot")
            {
                var len = (int)new FileInfo(artifactPath).Length;
                return new DownloadPrep(artifactPath, 0, len, ext.TrimStart('.').ToUpperInvariant(),
                    new List<object>(), true, null);
            }

            return FailPrep($"不支持的下载文件格式：{ext}");
        }
        catch (Exception ex)
        {
            return FailPrep($"解析下载文件失败：{ex.Message}");
        }
    }

    private static DownloadPrep FailPrep(string error)
        => new("", 0, 0, "", new List<object>(), false, error);

    private static ulong ParseBaseAddress(string raw)
    {
        var s = (raw ?? "").Trim().Replace("0x", "", StringComparison.OrdinalIgnoreCase).Replace("_", "");
        return ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var v) ? v : 0x08000000UL;
    }

    /// <summary>片内 Flash 0x08000000~0x0FFFFFFF；片外 QSPI/OSPI Flash 0x90000000~0x9FFFFFFF。</summary>
    private static bool IsFlashAddress(ulong address, string scope)
    {
        bool internalFlash = address >= 0x08000000UL && address < 0x10000000UL;
        bool externalFlash = address >= 0x90000000UL && address < 0xA0000000UL;
        return scope switch
        {
            "InternalOnly" => internalFlash,
            "ExternalOnly" => externalFlash,
            _ => internalFlash || externalFlash
        };
    }

    private sealed record HexSegment(ulong Address, byte[] Data);

    private static List<HexSegment> ParseElfLoadSegments(string elfPath)
    {
        var b = File.ReadAllBytes(elfPath);
        if (b.Length < 0x34 || b[0] != 0x7F || b[1] != (byte)'E' || b[2] != (byte)'L' || b[3] != (byte)'F')
            throw new InvalidDataException("不是 ELF 文件");
        bool is64 = b[4] == 2;
        if (b[5] != 1) throw new InvalidDataException("仅支持小端 ELF");

        uint U32(int o) => BitConverter.ToUInt32(b, o);
        ulong U64(int o) => BitConverter.ToUInt64(b, o);
        ulong phoff = is64 ? U64(0x20) : U32(0x1C);
        ushort phentsize = is64 ? BitConverter.ToUInt16(b, 0x36) : BitConverter.ToUInt16(b, 0x2A);
        ushort phnum = is64 ? BitConverter.ToUInt16(b, 0x38) : BitConverter.ToUInt16(b, 0x2C);
        if (phoff == 0 || phnum == 0 || phentsize < (is64 ? 56 : 32))
            throw new InvalidDataException("ELF 缺少程序头表");

        var list = new List<HexSegment>();
        for (int i = 0; i < phnum; i++)
        {
            long o = (long)phoff + i * phentsize;
            if (o < 0 || o + (is64 ? 56 : 32) > b.Length) break;
            uint pType = U32((int)o);
            if (pType != 1) continue; // PT_LOAD
            ulong pOffset, pVaddr, pPaddr, pFilesz;
            if (is64)
            {
                pOffset = U64((int)o + 8);
                pVaddr = U64((int)o + 16);
                pPaddr = U64((int)o + 24);
                pFilesz = U64((int)o + 32);
            }
            else
            {
                pOffset = U32((int)o + 4);
                pVaddr = U32((int)o + 8);
                pPaddr = U32((int)o + 12);
                pFilesz = U32((int)o + 16);
            }
            if (pFilesz == 0) continue;
            if (pOffset + pFilesz > (ulong)b.Length)
                throw new InvalidDataException("ELF 段超出文件长度");
            ulong addr = pPaddr != 0 ? pPaddr : pVaddr;
            var data = new byte[pFilesz];
            Buffer.BlockCopy(b, (int)pOffset, data, 0, (int)pFilesz);
            list.Add(new HexSegment(addr, data));
        }
        return list;
    }

    private static List<HexSegment> ParseIntelHex(string hexPath)
    {
        var result = new List<HexSegment>();
        ulong upper = 0;
        var current = new List<(ulong Addr, byte Value)>();
        void Flush()
        {
            if (current.Count == 0) return;
            // 连续地址合并为一个段
            int start = 0;
            while (start < current.Count)
            {
                ulong baseAddr = current[start].Addr;
                int end = start + 1;
                while (end < current.Count && current[end].Addr == current[end - 1].Addr + 1) end++;
                var data = new byte[end - start];
                for (int i = start; i < end; i++) data[i - start] = current[i].Value;
                result.Add(new HexSegment(baseAddr, data));
                start = end;
            }
            current.Clear();
        }

        foreach (var raw in File.ReadLines(hexPath))
        {
            var line = raw.Trim();
            if (!line.StartsWith(':')) continue;
            byte[] rec;
            try
            {
                rec = Convert.FromHexString(line.Substring(1));
            }
            catch { throw new InvalidDataException("HEX 记录格式错误"); }
            if (rec.Length < 5) continue;
            int len = rec[0];
            if (rec.Length < 5 + len) continue;
            byte sum = 0;
            for (int i = 0; i < 4 + len; i++) sum += rec[i];
            if ((byte)(sum + rec[4 + len]) != 0) throw new InvalidDataException("HEX 校验和错误");
            int type = rec[3];
            ulong addr16 = ((ulong)rec[1] << 8) | rec[2];
            if (type == 1) break;
            if (type == 0)
            {
                for (int i = 0; i < len; i++) current.Add((upper + addr16 + (ulong)i, rec[4 + i]));
            }
            else if (type == 2 && len >= 2)
            {
                upper = (((ulong)rec[4] << 8) | rec[5]) << 4;
            }
            else if (type == 4 && len >= 2)
            {
                upper = (((ulong)rec[4] << 8) | rec[5]) << 16;
            }
            else if (type == 3 || type == 5)
            {
                // 起始地址记录不参与数据
            }
        }
        Flush();
        return result;
    }

    private static string BuildIntelHex(List<HexSegment> segments)
    {
        var sb = new System.Text.StringBuilder();
        ulong currentUpper = ulong.MaxValue;
        foreach (var seg in segments.OrderBy(s => s.Address))
        {
            int offset = 0;
            while (offset < seg.Data.Length)
            {
                ulong addr = seg.Address + (ulong)offset;
                ulong upper = addr >> 16;
                if (upper != currentUpper)
                {
                    currentUpper = upper;
                    var ext = new byte[] { 0x02, 0x00, 0x00, 0x04, (byte)(upper >> 8), (byte)(upper & 0xFF), 0 };
                    byte sum = 0;
                    for (int i = 0; i < 6; i++) sum += ext[i];
                    ext[6] = (byte)(-sum & 0xFF);
                    sb.Append(':').Append(Convert.ToHexString(ext)).Append("\r\n");
                }
                int n = Math.Min(16, seg.Data.Length - offset);
                var rec = new byte[5 + n];
                rec[0] = (byte)n;
                rec[1] = (byte)((addr >> 8) & 0xFF);
                rec[2] = (byte)(addr & 0xFF);
                rec[3] = 0x00;
                Array.Copy(seg.Data, offset, rec, 4, n);
                byte total = 0;
                for (int i = 0; i < 4 + n; i++) total += rec[i];
                rec[4 + n] = (byte)(-total & 0xFF);
                sb.Append(':').Append(Convert.ToHexString(rec)).Append("\r\n");
                offset += n;
            }
        }
        sb.Append(":00000001FF\r\n");
        return sb.ToString();
    }

    private static string WriteTempHex(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"armdebugpro_dl_{Guid.NewGuid():N}.hex");
        File.WriteAllText(path, content, new System.Text.UTF8Encoding(false));
        return path;
    }
}
