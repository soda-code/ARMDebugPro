namespace ArmDebugPro.Core.Services;

/// <summary>编译产物（ELF/AXF/MAP/HEX/SREC）解析与符号索引接口。</summary>
public interface IBuildArtifactParser : IDisposable
{
    (bool Ok, ArtifactSummary? Summary, string? ErrorCode, string? Message) LoadArtifact(
        string filePath, int coreIndex = 0, ulong? baseAddress = null, string? mapPath = null);
    ArtifactSummary? GetSummary(int coreIndex = 0);
    IReadOnlyList<ArtifactSymbol> SearchSymbols(
        string? query, int coreIndex = 0, string source = "all", bool onlyAddressable = true,
        bool onlyRam = false, int limit = 100, bool includeCode = false);
    ArtifactSymbol? GetSymbolType(string symbolName, int coreIndex = 0);
    object ResolveAddr2Line(ulong address, int coreIndex = 0);
    (int FilesRemoved, long BytesFreed) ClearCache();
}
