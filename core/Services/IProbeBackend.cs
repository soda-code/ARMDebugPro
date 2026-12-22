namespace ArmDebugPro.Core.Services;

public enum ProbeLifecycleState
{
    Disconnected,
    Connecting,
    ConnectedRunning,
    ConnectedHalted,
    ConnectedFault,
    Reconnecting
}

public sealed record ProbeInfo(string SerialNumber, string Model, string DllVersion);

public sealed record CoreStatus(int CoreIndex, string Name, string State, uint Pc, uint Sp, uint Lr);

/// <summary>ARM Cortex-M 内核寄存器：Index 为 J-Link 的寄存器编号（0-15=R0-R15, 16=xPSR, 17=MSP, 18=PSP）。</summary>
public sealed record CoreRegister(int Index, string Name, string Group, uint Value);

public interface IProbeBackend
{
    ProbeLifecycleState State { get; }
    double SwdLoadPct { get; }
    int MeasuredWatchHz { get; }
    int MeasuredRttHz { get; }
    string LoadedDllVersion { get; }
    string LoadedDllPath { get; }

    IReadOnlyList<ProbeInfo> EnumerateProbes();
    (bool Ok, string Message) ValidateDllDirectory(string dllDir);
    (bool Ok, string Message) Connect(string device, string iface, int speedKhz, bool resetUnderConnect);
    void Disconnect();
    bool PollConnection();
    (bool Ok, string Message) CoreControl(string action, int coreIndex = 0, bool syncAllCores = false);
    (bool Ok, byte[] Data, string? Error) ReadMemory(ulong address, int length, int coreIndex = 0);
    (bool Ok, string? Error) WriteMemory(ulong address, byte[] data, int coreIndex = 0);
    IReadOnlyList<CoreStatus> GetCoreStatuses();
    (bool Ok, IReadOnlyList<CoreRegister> Registers, string? Error) GetCoreRegisters(int coreIndex = 0);
    /// <summary>写单个 ARM 内核寄存器（R0-R15 / xPSR / MSP / PSP），要求目标已 Halt。</summary>
    (bool Ok, string? Error) WriteCoreRegister(int registerIndex, uint value, int coreIndex = 0);
    /// <summary>调用 J-Link 原生文件下载（自动擦除并编程，支持 .hex/.bin 等；address 仅 .bin 使用）。</summary>
    (bool Ok, string? Error) DownloadFile(string filePath, uint address = 0);
    /// <summary>调用 J-Link 原片擦除（仅片内 Flash）。</summary>
    (bool Ok, string? Error) EraseChip();
}
