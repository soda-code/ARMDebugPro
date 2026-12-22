namespace ArmDebugPro.Core.Services;

public sealed record ArtifactSegment(
    string Name,
    ulong Vma,
    ulong Lma,
    ulong Size,
    string Flags,
    uint Crc32,
    string RouteTarget);

public sealed record SymbolFieldInfo(
    string Name,
    string FullPath,
    string DataType,
    ulong Address,
    int Offset,
    int Size,
    int BitOffset = 0,
    int BitWidth = 0);

public sealed record ArtifactSymbol(
    string Name,
    string SourceType, // DWARF | SYM | MAP
    ulong Address,
    int Size,
    string TypeName,
    bool IsComposite,
    bool IsAddressable,
    string SourceFile,
    List<SymbolFieldInfo>? Children = null);

public sealed record ArtifactSummary(
    string FilePath,
    string Format,
    string Toolchain,
    string Architecture,
    string Endianness,
    string DwarfVersion,
    string Sha256,
    ulong? RttControlBlockAddress,
    int SymbolCount,
    int TypeCount,
    ulong FlashUsedBytes,
    ulong RamUsedBytes,
    bool CacheHit,
    DateTimeOffset ParsedAt,
    List<ArtifactSegment> Segments);
