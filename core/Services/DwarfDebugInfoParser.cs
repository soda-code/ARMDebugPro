using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

/// <summary>
/// DWARF v2~v5 调试信息解析器。
/// 读取 .debug_info / .debug_abbrev / .debug_str / .debug_line_str /
/// .debug_str_offsets / .debug_addr，重建全局变量的类型树，展开结构体、
/// 联合体、位域与定长数组成员，供「变量监视」逐成员读取真实内存。
/// </summary>
internal sealed class DwarfDebugInfoParser
{
    public sealed record VariableInfo(
        string Name,
        ulong Address,
        string TypeName,
        int ByteSize,
        bool IsComposite,
        List<SymbolFieldInfo> Fields);

    public sealed record ParseResult(
        List<VariableInfo> Variables,
        string Version,
        int TypeCount,
        int CuCount);

    private const int MaxDepth = 6;       // 嵌套结构体递归深度上限
    private const int MaxArrayExpand = 16; // 数组展开前 N 项（与规格 §3.2 一致）
    private const int MaxFields = 512;     // 单个变量的成员总数上限

    // DWARF tag
    private const int TagArrayType = 0x01;
    private const int TagClassType = 0x02;
    private const int TagEnumerationType = 0x04;
    private const int TagMember = 0x0d;
    private const int TagPointerType = 0x0f;
    private const int TagReferenceType = 0x10;
    private const int TagStructureType = 0x13;
    private const int TagSubroutineType = 0x15;
    private const int TagTypedef = 0x16;
    private const int TagUnionType = 0x17;
    private const int TagSubrangeType = 0x21;
    private const int TagBaseType = 0x24;
    private const int TagConstType = 0x26;
    private const int TagVariable = 0x34;
    private const int TagVolatileType = 0x35;
    private const int TagRestrictType = 0x37;
    private const int TagInterfaceType = 0x38;
    private const int TagUnspecifiedType = 0x3b;
    private const int TagRvalueReferenceType = 0x42;
    private const int TagAtomicType = 0x47;

    // DWARF attribute
    private const int AtLocation = 0x02;
    private const int AtName = 0x03;
    private const int AtByteSize = 0x0b;
    private const int AtBitOffset = 0x0c;
    private const int AtBitSize = 0x0d;
    private const int AtLowerBound = 0x22;
    private const int AtUpperBound = 0x2f;
    private const int AtCount = 0x37;
    private const int AtDataMemberLocation = 0x38;
    private const int AtDataType = 0x49;
    private const int AtDataBitOffset = 0x6b;
    private const int AtStrOffsetsBase = 0x72;
    private const int AtAddrBase = 0x73;

    // DWARF form
    private const int FormAddr = 0x01;
    private const int FormBlock2 = 0x03;
    private const int FormBlock4 = 0x04;
    private const int FormData2 = 0x05;
    private const int FormData4 = 0x06;
    private const int FormData8 = 0x07;
    private const int FormString = 0x08;
    private const int FormBlock = 0x09;
    private const int FormBlock1 = 0x0a;
    private const int FormData1 = 0x0b;
    private const int FormFlag = 0x0c;
    private const int FormSdata = 0x0d;
    private const int FormStrp = 0x0e;
    private const int FormUdata = 0x0f;
    private const int FormRefAddr = 0x10;
    private const int FormRef1 = 0x11;
    private const int FormRef2 = 0x12;
    private const int FormRef4 = 0x13;
    private const int FormRef8 = 0x14;
    private const int FormRefUdata = 0x15;
    private const int FormIndirect = 0x16;
    private const int FormSecOffset = 0x17;
    private const int FormExprLoc = 0x18;
    private const int FormFlagPresent = 0x19;
    private const int FormStrx = 0x1a;
    private const int FormAddrx = 0x1b;
    private const int FormRefSup4 = 0x1c;
    private const int FormStrpSup = 0x1d;
    private const int FormData16 = 0x1e;
    private const int FormLineStrp = 0x1f;
    private const int FormRefSig8 = 0x20;
    private const int FormImplicitConst = 0x21;
    private const int FormLoclistx = 0x22;
    private const int FormRnglistx = 0x23;
    private const int FormRefSup8 = 0x24;
    private const int FormStrx1 = 0x25;
    private const int FormStrx2 = 0x26;
    private const int FormStrx3 = 0x27;
    private const int FormStrx4 = 0x28;
    private const int FormAddrx1 = 0x29;
    private const int FormAddrx2 = 0x2a;
    private const int FormAddrx3 = 0x2b;
    private const int FormAddrx4 = 0x2c;

    private readonly bool _is64;
    private readonly bool _le;
    private readonly Dictionary<string, byte[]> _sections = new(StringComparer.Ordinal);

    // 仅加载 DWARF 解析实际引用的调试节，避免把整个 ELF（含代码/数据段）复制进托管堆
    private static readonly HashSet<string> NeededSections = new(StringComparer.Ordinal)
    {
        ".debug_info", ".debug_abbrev", ".debug_str", ".debug_line_str", ".debug_str_offsets", ".debug_addr"
    };

    private int _typeCount;
    private int _cuCount;

    public DwarfDebugInfoParser(byte[] elf, bool is64, bool le)
    {
        _is64 = is64;
        _le = le;
        LoadSections(EnumerateSections(elf, is64, le), (offset, size) =>
        {
            if (offset < 0 || size <= 0 || offset > elf.Length || size > elf.Length - offset) return null;
            var raw = new byte[size];
            Buffer.BlockCopy(elf, (int)offset, raw, 0, (int)size);
            return raw;
        });
    }

    /// <summary>直接从 ELF 文件按节表读取调试节，避免为解析 DWARF 先把整个镜像读入内存。</summary>
    public DwarfDebugInfoParser(string elfPath, bool is64, bool le)
    {
        _is64 = is64;
        _le = le;
        using var fs = new FileStream(elfPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        LoadSections(EnumerateSections(fs, is64, le), (offset, size) => ReadFileSection(fs, offset, size));
    }

    /// <summary>粗判镜像是否带 .debug_info（不解析，仅用于避免无谓开销）。</summary>
    public static bool HasDebugInfo(byte[] elf, bool is64, bool le)
    {
        try
        {
            foreach (var s in EnumerateSections(elf, is64, le))
                if (s.Name == ".debug_info" && s.Size > 0) return true;
        }
        catch { /* 非标准节表：直接放弃 DWARF */ }
        return false;
    }

    public static bool HasDebugInfo(string elfPath, bool is64, bool le)
    {
        try
        {
            using var fs = new FileStream(elfPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            foreach (var s in EnumerateSections(fs, is64, le))
                if (s.Name == ".debug_info" && s.Size > 0) return true;
        }
        catch { /* 非标准节表：直接放弃 DWARF */ }
        return false;
    }

    public ParseResult Parse()
    {
        var variables = new List<VariableInfo>();
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        int version = 0;

        if (!_sections.TryGetValue(".debug_info", out var info) || info.Length == 0)
            return new ParseResult(variables, "None", 0, 0);
        if (!_sections.TryGetValue(".debug_abbrev", out var abbrev) || abbrev.Length == 0)
            return new ParseResult(variables, "None", 0, 0);

        var r = new ByteReader(info, 0, info.Length, _le);
        while (!r.Eof)
        {
            int cuStart = r.Pos;
            uint initial;
            try { initial = r.U32(); }
            catch (EndOfStreamException) { break; }

            bool dwarf64 = initial == 0xffffffff;
            long unitLen = dwarf64 ? (long)r.U64() : initial;
            if (unitLen <= 0 || unitLen > info.Length || unitLen > int.MaxValue - r.Pos) break;
            int cuEnd = r.Pos + (int)unitLen;
            if (cuEnd > info.Length || cuEnd <= r.Pos) break;

            try
            {
                int cuVersion = r.U16();
                int unitType = 1;
                int addrSize;
                ulong abbrevOff;
                if (cuVersion >= 5)
                {
                    unitType = r.U8();
                    addrSize = r.U8();
                    abbrevOff = dwarf64 ? r.U64() : r.U32();
                }
                else
                {
                    abbrevOff = r.U32();
                    addrSize = r.U8();
                }
                if (addrSize is not (1 or 2 or 4 or 8)) addrSize = 4;

                // 类型单元（DW_UT_type / split_type）不含全局变量，跳过
                if (unitType is 2 or 6)
                {
                    r.Pos = cuEnd;
                    continue;
                }

                var cu = new DwarfCu
                {
                    Start = cuStart,
                    End = cuEnd,
                    Version = cuVersion,
                    AddrSize = addrSize,
                    Is64 = dwarf64,
                    OffsetSize = dwarf64 ? 8 : 4,
                    StrOffsetsBase = cuVersion >= 5 ? 8 : 0,
                    AddrBase = cuVersion >= 5 ? 8 : 0
                };

                var table = GetAbbrevTable(abbrev, (long)abbrevOff);
                ParseDies(r, cu, table);
                if (cu.Root is null)
                {
                    r.Pos = cuEnd;
                    continue;
                }

                if (cu.Root.Attrs.TryGetValue(AtStrOffsetsBase, out var sob)) cu.StrOffsetsBase = sob.Value;
                if (cu.Root.Attrs.TryGetValue(AtAddrBase, out var ab)) cu.AddrBase = ab.Value;

                _cuCount++;
                if (cuVersion > version) version = cuVersion;
                DwarfLog($"CU@{cuStart} v{cuVersion} addr={addrSize} dies={cu.Dies.Count} root={cu.Root.Tag:x}");

                foreach (var die in cu.Dies.Values)
                {
                    if (IsTypeTag(die.Tag)) _typeCount++;
                    if (die.Tag != TagVariable) continue;
                    var vi = BuildVariable(cu, die);
                    if (vi is null) continue;
                    if (!seenNames.Add(vi.Name)) continue; // 同名静态变量只保留先出现的一份
                    variables.Add(vi);
                }
            }
            catch (Exception ex)
            {
                // 单个 CU 结构异常不影响其它 CU；跳过剩余部分继续
                DwarfLog($"CU@{cuStart} parse failed: {ex.GetType().Name}: {ex.Message}");
            }
            r.Pos = cuEnd;
        }

        var verStr = version > 0 ? $"DWARF v{version}" : "DWARF";
        return new ParseResult(variables, verStr, _typeCount, _cuCount);
    }

    // ---------- ELF 节表 ----------

    private readonly record struct ElfSection(string Name, long Offset, long Size, uint Flags);

    private static List<ElfSection> EnumerateSections(byte[] data, bool is64, bool le)
    {
        var list = new List<ElfSection>();
        if (data.Length < (is64 ? 64 : 52)) return list;
        long shoff = is64 ? (long)ReadU64(data, 40, le) : ReadU32(data, 32, le);
        int shentsize = is64 ? ReadU16(data, 58, le) : ReadU16(data, 46, le);
        int shnum = is64 ? ReadU16(data, 60, le) : ReadU16(data, 48, le);
        int shstrndx = is64 ? ReadU16(data, 62, le) : ReadU16(data, 50, le);
        if (shoff <= 0 || shnum <= 0 || shentsize <= 0) return list;

        long SecOff(int i) => shoff + (long)i * shentsize;
        long NameOff(int i) => is64 ? (long)ReadU32(data, (int)SecOff(i), le) : (long)ReadU32(data, (int)SecOff(i), le);
        long FileOff(int i) => is64 ? (long)ReadU64(data, (int)SecOff(i) + 24, le) : ReadU32(data, (int)SecOff(i) + 16, le);
        long SecSize(int i) => is64 ? (long)ReadU64(data, (int)SecOff(i) + 32, le) : ReadU32(data, (int)SecOff(i) + 20, le);
        uint SecFlags(int i) => is64 ? ReadU32(data, (int)SecOff(i) + 8, le) : ReadU32(data, (int)SecOff(i) + 8, le);

        if (shstrndx >= shnum) return list;
        long strTab = FileOff(shstrndx);

        for (int i = 0; i < shnum; i++)
        {
            long nameOff = strTab + NameOff(i);
            string name = ReadCString(data, (int)nameOff);
            long fo = FileOff(i), sz = SecSize(i);
            if (fo <= 0 || sz <= 0) continue;
            list.Add(new ElfSection(name, fo, sz, SecFlags(i)));
        }
        return list;
    }

    private static List<ElfSection> EnumerateSections(FileStream fs, bool is64, bool le)
    {
        var list = new List<ElfSection>();
        int minEhSize = is64 ? 64 : 52;
        if (fs.Length < minEhSize) return list;
        var eh = new byte[is64 ? 64 : 52];
        if (!TryReadAt(fs, 0, eh)) return list;

        long shoff = is64 ? (long)ReadU64(eh, 40, le) : ReadU32(eh, 32, le);
        int shentsize = is64 ? ReadU16(eh, 58, le) : ReadU16(eh, 46, le);
        int shnum = is64 ? ReadU16(eh, 60, le) : ReadU16(eh, 48, le);
        int shstrndx = is64 ? ReadU16(eh, 62, le) : ReadU16(eh, 50, le);
        int minShEnt = is64 ? 64 : 40;
        if (shoff <= 0 || shnum <= 0 || shentsize < minShEnt || shstrndx >= shnum) return list;

        long tableSize = (long)shentsize * shnum;
        if (tableSize <= 0 || tableSize > 16 * 1024 * 1024 || shoff > fs.Length || tableSize > fs.Length - shoff) return list;
        var shTable = new byte[(int)tableSize];
        if (!TryReadAt(fs, shoff, shTable)) return list;

        int SecOff(int i) => i * shentsize;
        long NameOff(int i) => ReadU32(shTable, SecOff(i), le);
        long FileOff(int i) => is64 ? (long)ReadU64(shTable, SecOff(i) + 24, le) : ReadU32(shTable, SecOff(i) + 16, le);
        long SecSize(int i) => is64 ? (long)ReadU64(shTable, SecOff(i) + 32, le) : ReadU32(shTable, SecOff(i) + 20, le);
        uint SecFlags(int i) => ReadU32(shTable, SecOff(i) + 8, le);

        long strTabOff = FileOff(shstrndx);
        long strTabSize = SecSize(shstrndx);
        if (strTabOff <= 0 || strTabSize <= 0 || strTabSize > 16 * 1024 * 1024
            || strTabOff > fs.Length || strTabSize > fs.Length - strTabOff) return list;
        var strTab = new byte[(int)strTabSize];
        if (!TryReadAt(fs, strTabOff, strTab)) return list;

        for (int i = 0; i < shnum; i++)
        {
            long nameOff = NameOff(i);
            string name = nameOff >= 0 && nameOff < strTab.Length ? ReadCString(strTab, (int)nameOff) : string.Empty;
            long fo = FileOff(i), sz = SecSize(i);
            if (fo <= 0 || sz <= 0) continue;
            list.Add(new ElfSection(name, fo, sz, SecFlags(i)));
        }
        return list;
    }

    private void LoadSections(IEnumerable<ElfSection> sections, Func<long, long, byte[]?> readSection)
    {
        foreach (var s in sections)
        {
            if (!NeededSections.Contains(s.Name)) continue;
            var raw = readSection(s.Offset, s.Size);
            if (raw is null) continue;
            // SHF_COMPRESSED：解压 ELF 压缩节（gABI），失败则保留原样
            if ((s.Flags & 0x800) != 0)
            {
                try { raw = DecompressSection(raw, _is64, _le); }
                catch { /* 保留压缩数据，后续解析失败即忽略该节 */ }
            }
            _sections[s.Name] = raw;
        }
    }

    private static byte[]? ReadFileSection(FileStream fs, long offset, long size)
    {
        if (offset < 0 || size <= 0 || size > int.MaxValue || offset > fs.Length || size > fs.Length - offset) return null;
        var raw = new byte[(int)size];
        return TryReadAt(fs, offset, raw) ? raw : null;
    }

    private static bool TryReadAt(FileStream fs, long offset, byte[] buffer)
    {
        try
        {
            if (offset < 0 || offset > fs.Length || buffer.Length > fs.Length - offset) return false;
            fs.Position = offset;
            fs.ReadExactly(buffer);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] DecompressSection(byte[] raw, bool is64, bool le)
    {
        int hdr = is64 ? 24 : 12;
        if (raw.Length <= hdr) return raw;
        uint type = ReadU32(raw, 0, le);
        if (type != 1) return raw; // ELFCOMPRESS_ZLIB
        long outSize = is64 ? (long)ReadU64(raw, 8, le) : ReadU32(raw, 4, le);
        if (outSize <= 0 || outSize > 512L * 1024 * 1024) return raw;
        using var input = new MemoryStream(raw, hdr, raw.Length - hdr);
        using var z = new ZLibStream(input, CompressionMode.Decompress);
        var outBuf = new byte[outSize];
        int read = 0;
        while (read < outBuf.Length)
        {
            int n = z.Read(outBuf, read, outBuf.Length - read);
            if (n <= 0) break;
            read += n;
        }
        return read == outBuf.Length ? outBuf : outBuf.AsSpan(0, read).ToArray();
    }

    // ---------- 缩写表 / DIE ----------

    private sealed class AbbrevDecl
    {
        public int Tag;
        public bool HasChildren;
        public readonly List<AttrSpec> Specs = new();
    }

    private readonly record struct AttrSpec(int Attr, int Form, long Implicit);

    private sealed class Attr
    {
        public int Form;
        public long Value;
        public string? Str;
        public byte[]? Block;
        public bool IsStrx;
        public bool IsAddrx;
    }

    private sealed class Die
    {
        public int OffsetInCu;
        public int Tag;
        public readonly Dictionary<int, Attr> Attrs = new();
        public readonly List<Die> Children = new();
    }

    private sealed class DwarfCu
    {
        public int Start;
        public int End;
        public int Version;
        public int AddrSize;
        public bool Is64;
        public int OffsetSize;
        public long StrOffsetsBase;
        public long AddrBase;
        public Die? Root;
        public readonly Dictionary<int, Die> Dies = new();
        public readonly Dictionary<int, TypeInfo> TypeCache = new();
    }

    private readonly Dictionary<long, Dictionary<ulong, AbbrevDecl>> _abbrevCache = new();

    private Dictionary<ulong, AbbrevDecl> GetAbbrevTable(byte[] abbrev, long offset)
    {
        if (_abbrevCache.TryGetValue(offset, out var cached)) return cached;
        var map = new Dictionary<ulong, AbbrevDecl>();
        var r = new ByteReader(abbrev, (int)offset, abbrev.Length, _le);
        while (!r.Eof)
        {
            ulong code = r.ULEB();
            if (code == 0) break;
            var decl = new AbbrevDecl { Tag = (int)r.ULEB(), HasChildren = r.U8() != 0 };
            while (true)
            {
                ulong attr = r.ULEB();
                ulong form = r.ULEB();
                long imp = 0;
                if ((int)form == FormImplicitConst) imp = r.SLEB();
                if (attr == 0 && form == 0) break;
                decl.Specs.Add(new AttrSpec((int)attr, (int)form, imp));
            }
            map[code] = decl;
        }
        _abbrevCache[offset] = map;
        return map;
    }

    private void ParseDies(ByteReader r, DwarfCu cu, Dictionary<ulong, AbbrevDecl> table)
    {
        var stack = new Stack<Die>();
        while (r.Pos < cu.End)
        {
            int dieOffset = r.Pos - cu.Start;
            ulong code = r.ULEB();
            if (code == 0)
            {
                if (stack.Count > 0) stack.Pop();
                if (stack.Count == 0) break;
                continue;
            }
            if (!table.TryGetValue(code, out var decl))
                throw new InvalidDataException($"DWARF abbrev code {code} not found");

            var die = new Die { OffsetInCu = dieOffset, Tag = decl.Tag };
            foreach (var spec in decl.Specs)
                die.Attrs[spec.Attr] = ReadAttr(r, spec, cu);

            if (stack.Count > 0) stack.Peek().Children.Add(die);
            else cu.Root = die;

            cu.Dies[die.OffsetInCu] = die;
            if (decl.HasChildren) stack.Push(die);
        }
    }

    private Attr ReadAttr(ByteReader r, AttrSpec spec, DwarfCu cu)
    {
        var a = new Attr { Form = spec.Form };
        switch (spec.Form)
        {
            case FormAddr: a.Value = (long)ReadAddressValue(r, cu.AddrSize, _le); break;
            case FormBlock2: { int n = r.U16(); a.Block = r.Bytes(n); break; }
            case FormBlock4: { int n = (int)r.U32(); a.Block = r.Bytes(n); break; }
            case FormData2: a.Value = r.U16(); break;
            case FormData4: a.Value = r.U32(); break;
            case FormData8: a.Value = (long)r.U64(); break;
            case FormString: a.Str = r.CString(); break;
            case FormBlock: { int n = (int)r.ULEB(); a.Block = r.Bytes(n); break; }
            case FormBlock1: { int n = r.U8(); a.Block = r.Bytes(n); break; }
            case FormData1: a.Value = r.U8(); break;
            case FormFlag: a.Value = r.U8(); break;
            case FormSdata: a.Value = r.SLEB(); break;
            case FormStrp: a.Value = (long)ReadOffsetValue(r, cu); a.Str = ReadSectionCString(".debug_str", a.Value); break;
            case FormLineStrp: a.Value = (long)ReadOffsetValue(r, cu); a.Str = ReadSectionCString(".debug_line_str", a.Value); break;
            case FormUdata: a.Value = (long)r.ULEB(); break;
            case FormRefAddr:
            {
                ulong v = cu.Is64 ? r.U64() : (cu.Version == 2 ? ReadAddressValue(r, cu.AddrSize, _le) : r.U32());
                a.Value = (long)v - cu.Start;
                break;
            }
            case FormRef1: a.Value = r.U8(); break;
            case FormRef2: a.Value = r.U16(); break;
            case FormRef4: a.Value = r.U32(); break;
            case FormRef8: a.Value = (long)r.U64(); break;
            case FormRefUdata: a.Value = (long)r.ULEB(); break;
            case FormIndirect:
            {
                int realForm = (int)r.ULEB();
                return ReadAttr(r, new AttrSpec(spec.Attr, realForm, spec.Implicit), cu);
            }
            case FormSecOffset: a.Value = (long)ReadOffsetValue(r, cu); break;
            case FormExprLoc: { int n = (int)r.ULEB(); a.Block = r.Bytes(n); break; }
            case FormFlagPresent: a.Value = 1; break;
            case FormStrx: a.Value = (long)r.ULEB(); a.IsStrx = true; break;
            case FormAddrx: a.Value = (long)r.ULEB(); a.IsAddrx = true; break;
            case FormRefSup4: r.U32(); break;
            case FormStrpSup: ReadOffsetValue(r, cu); break;
            case FormData16: a.Block = r.Bytes(16); break;
            case FormRefSig8: r.U64(); break;
            case FormImplicitConst: a.Value = spec.Implicit; break;
            case FormLoclistx: a.Value = (long)r.ULEB(); break;
            case FormRnglistx: a.Value = (long)r.ULEB(); break;
            case FormRefSup8: r.U64(); break;
            case FormStrx1: a.Value = r.U8(); a.IsStrx = true; break;
            case FormStrx2: a.Value = r.U16(); a.IsStrx = true; break;
            case FormStrx3: a.Value = r.U8() | (r.U8() << 8) | (r.U8() << 16); a.IsStrx = true; break;
            case FormStrx4: a.Value = r.U32(); a.IsStrx = true; break;
            case FormAddrx1: a.Value = r.U8(); a.IsAddrx = true; break;
            case FormAddrx2: a.Value = r.U16(); a.IsAddrx = true; break;
            case FormAddrx3: a.Value = r.U8() | (r.U8() << 8) | (r.U8() << 16); a.IsAddrx = true; break;
            case FormAddrx4: a.Value = r.U32(); a.IsAddrx = true; break;
            default:
                throw new InvalidDataException($"unsupported DWARF form 0x{spec.Form:x}");
        }
        return a;
    }

    private static ulong ReadOffsetValue(ByteReader r, DwarfCu cu) => cu.Is64 ? r.U64() : r.U32();

    private static ulong ReadAddressValue(ByteReader r, int size, bool le)
    {
        ulong v = 0;
        if (le)
        {
            for (int i = 0; i < size; i++) v |= (ulong)r.U8() << (8 * i);
        }
        else
        {
            for (int i = size - 1; i >= 0; i--) v |= (ulong)r.U8() << (8 * i);
        }
        return v;
    }

    // ---------- 属性读取辅助 ----------

    private string GetStringAttr(DwarfCu cu, Die die, int code)
    {
        if (!die.Attrs.TryGetValue(code, out var a)) return string.Empty;
        if (a.Str is not null) return a.Str;
        if (!a.IsStrx) return string.Empty;

        if (!_sections.TryGetValue(".debug_str_offsets", out var so)) return string.Empty;
        long off = cu.StrOffsetsBase + a.Value * cu.OffsetSize;
        if (off < 0 || off + cu.OffsetSize > so.Length) return string.Empty;
        long strOff = cu.OffsetSize == 8 ? (long)ReadU64(so, (int)off, _le) : ReadU32(so, (int)off, _le);
        return ReadSectionCString(".debug_str", strOff);
    }

    private int GetIntAttr(DwarfCu cu, Die die, int code, int fallback)
    {
        if (!die.Attrs.TryGetValue(code, out var a) || a.Block is not null) return fallback;
        return (int)a.Value;
    }

    private Die? GetTypeRef(DwarfCu cu, Die die)
    {
        if (!die.Attrs.TryGetValue(AtDataType, out var a)) return null;
        return cu.Dies.TryGetValue((int)a.Value, out var target) ? target : null;
    }

    private string ReadSectionCString(string section, long offset)
    {
        if (!_sections.TryGetValue(section, out var sec)) return string.Empty;
        return ReadCString(sec, (int)offset);
    }

    private ulong? ResolveLocation(Attr a, DwarfCu cu)
    {
        if (a.Block is { Length: > 0 })
        {
            var br = new ByteReader(a.Block, 0, a.Block.Length, _le);
            byte op = br.U8();
            switch (op)
            {
                case 0x03: // DW_OP_addr
                    return ReadAddressValue(br, cu.AddrSize, _le);
                case 0xa1: // DW_OP_addrx
                {
                    ulong idx = br.ULEB();
                    return ResolveIndexedAddress(cu, idx);
                }
                case 0x10: // DW_OP_constu（少数工具链用于绝对地址）
                    return br.ULEB();
                default:
                    return null;
            }
        }
        if (a.Form == FormAddr) return (ulong)a.Value;
        if (a.IsAddrx) return ResolveIndexedAddress(cu, (ulong)a.Value);
        return null;
    }

    private ulong ResolveIndexedAddress(DwarfCu cu, ulong index)
    {
        if (!_sections.TryGetValue(".debug_addr", out var sec)) return 0;
        long off = cu.AddrBase + (long)index * cu.AddrSize;
        if (off < 0 || off + cu.AddrSize > sec.Length) return 0;
        ulong v = 0;
        if (_le)
        {
            for (int i = 0; i < cu.AddrSize; i++) v |= (ulong)sec[(int)off + i] << (8 * i);
        }
        else
        {
            for (int i = cu.AddrSize - 1; i >= 0; i--) v |= (ulong)sec[(int)off + i] << (8 * (cu.AddrSize - 1 - i));
        }
        return v;
    }

    // ---------- 类型树 ----------

    private sealed class TypeInfo
    {
        public string Kind = "unknown";
        public string Name = string.Empty;
        public int Size;
        public List<MemberInfo>? Members;
        public TypeInfo? Element;
        public int Count = 1;
        public int ElementSize = 1;
    }

    private sealed class MemberInfo
    {
        public string Name = string.Empty;
        public TypeInfo Type = null!;
        public int ByteOffset;
        public int BitSize;
        public int BitOffset;
        public bool Anonymous;
    }

    private TypeInfo? ResolveType(DwarfCu cu, Die? die, HashSet<int> guard)
    {
        if (die is null) return null;
        if (cu.TypeCache.TryGetValue(die.OffsetInCu, out var cached)) return cached;
        if (!guard.Add(die.OffsetInCu)) return new TypeInfo { Kind = "unknown", Size = 4 };

        TypeInfo ti;
        try
        {
            switch (die.Tag)
            {
                case TagBaseType:
                    ti = new TypeInfo
                    {
                        Kind = "base",
                        Name = GetStringAttr(cu, die, AtName),
                        Size = Math.Max(1, GetIntAttr(cu, die, AtByteSize, 4))
                    };
                    break;

                case TagTypedef:
                {
                    string alias = GetStringAttr(cu, die, AtName);
                    var under = ResolveType(cu, GetTypeRef(cu, die), guard);
                    ti = under is null
                        ? new TypeInfo { Kind = "unknown", Name = alias, Size = 4 }
                        : new TypeInfo
                        {
                            Kind = under.Kind,
                            Name = string.IsNullOrEmpty(alias) ? under.Name : alias,
                            Size = under.Size,
                            Members = under.Members,
                            Element = under.Element,
                            Count = under.Count,
                            ElementSize = under.ElementSize
                        };
                    break;
                }

                case TagConstType:
                case TagVolatileType:
                case TagRestrictType:
                case TagAtomicType:
                {
                    var under = ResolveType(cu, GetTypeRef(cu, die), guard);
                    ti = under ?? new TypeInfo { Kind = "unknown", Size = 4 };
                    break;
                }

                case TagPointerType:
                case TagReferenceType:
                case TagRvalueReferenceType:
                {
                    var pointee = ResolveType(cu, GetTypeRef(cu, die), guard);
                    string pointeeName = pointee is null ? "void" : DisplayName(pointee);
                    ti = new TypeInfo
                    {
                        Kind = "pointer",
                        Element = pointee,
                        Size = 4, // ARM32 指针宽度
                        Name = string.IsNullOrEmpty(pointeeName) ? "void *" : $"{pointeeName} *"
                    };
                    break;
                }

                case TagStructureType:
                case TagClassType:
                case TagUnionType:
                case TagInterfaceType:
                {
                    ti = new TypeInfo
                    {
                        Kind = die.Tag == TagUnionType ? "union" : "struct",
                        Name = GetStringAttr(cu, die, AtName),
                        Size = GetIntAttr(cu, die, AtByteSize, 0),
                        Members = ReadMembers(cu, die, guard)
                    };
                    if (ti.Size <= 0 && ti.Members is { Count: > 0 })
                    {
                        int end = 0;
                        foreach (var m in ti.Members) end = Math.Max(end, m.ByteOffset + Math.Max(1, m.Type.Size));
                        ti.Size = end;
                    }
                    break;
                }

                case TagEnumerationType:
                    ti = new TypeInfo
                    {
                        Kind = "enum",
                        Name = GetStringAttr(cu, die, AtName),
                        Size = Math.Max(1, GetIntAttr(cu, die, AtByteSize, 4))
                    };
                    break;

                case TagArrayType:
                {
                    var elem = ResolveType(cu, GetTypeRef(cu, die), guard);
                    int count = ReadArrayCount(cu, die);
                    int elemSize = elem is null ? 4 : Math.Max(1, elem.Size);
                    ti = new TypeInfo
                    {
                        Kind = "array",
                        Element = elem,
                        Count = count,
                        ElementSize = elemSize,
                        Size = Math.Max(1, elemSize * count),
                        Name = elem is null ? "array" : $"{DisplayName(elem)}[{count}]"
                    };
                    break;
                }

                case TagSubroutineType:
                    ti = new TypeInfo { Kind = "function", Name = "code", Size = 4 };
                    break;

                case TagUnspecifiedType:
                    ti = new TypeInfo { Kind = "unknown", Name = GetStringAttr(cu, die, AtName), Size = 4 };
                    break;

                default:
                {
                    string name = GetStringAttr(cu, die, AtName);
                    int size = GetIntAttr(cu, die, AtByteSize, 0);
                    ti = new TypeInfo { Kind = size > 0 ? "base" : "unknown", Name = name, Size = size > 0 ? size : 4 };
                    break;
                }
            }
        }
        finally
        {
            guard.Remove(die.OffsetInCu);
        }

        cu.TypeCache[die.OffsetInCu] = ti;
        return ti;
    }

    private List<MemberInfo>? ReadMembers(DwarfCu cu, Die composite, HashSet<int> guard)
    {
        var list = new List<MemberInfo>();
        foreach (var child in composite.Children)
        {
            if (child.Tag != TagMember) continue;
            var type = ResolveType(cu, GetTypeRef(cu, child), guard);
            if (type is null) continue;

            string name = GetStringAttr(cu, child, AtName);
            int byteOff = ReadMemberOffset(child);
            int bitSize = Math.Max(0, GetIntAttr(cu, child, AtBitSize, 0));
            int bitOffset = 0;

            if (bitSize > 0)
            {
                int dataBit = GetIntAttr(cu, child, AtDataBitOffset, -1);
                if (dataBit >= 0)
                {
                    byteOff += dataBit / 8;
                    bitOffset = dataBit % 8;
                }
                else
                {
                    int legacy = GetIntAttr(cu, child, AtBitOffset, -1);
                    if (legacy >= 0 && type.Size > 0)
                    {
                        int posFromLsb = type.Size * 8 - legacy - bitSize;
                        if (posFromLsb < 0) posFromLsb = 0;
                        byteOff += posFromLsb / 8;
                        bitOffset = posFromLsb % 8;
                    }
                }
            }

            list.Add(new MemberInfo
            {
                Name = name,
                Type = type,
                ByteOffset = byteOff,
                BitSize = bitSize,
                BitOffset = bitOffset,
                Anonymous = string.IsNullOrEmpty(name)
            });
            if (list.Count >= MaxFields) break;
        }
        return list;
    }

    private static int ReadMemberOffset(Die member)
    {
        if (!member.Attrs.TryGetValue(AtDataMemberLocation, out var a)) return 0;
        if (a.Block is { Length: > 0 })
        {
            var br = new ByteReader(a.Block, 0, a.Block.Length, true);
            byte op = br.U8();
            if (op == 0x23) return (int)br.ULEB(); // DW_OP_plus_uconst
            return 0;
        }
        return (int)a.Value;
    }

    private int ReadArrayCount(DwarfCu cu, Die arrayDie)
    {
        int total = 1;
        foreach (var ch in arrayDie.Children)
        {
            if (ch.Tag != TagSubrangeType) continue;
            int count = GetIntAttr(cu, ch, AtCount, -1);
            if (count < 0)
            {
                int upper = GetIntAttr(cu, ch, AtUpperBound, -1);
                int lower = GetIntAttr(cu, ch, AtLowerBound, 0);
                count = upper >= 0 ? upper - lower + 1 : 1;
            }
            if (count > 0) total *= count;
        }
        return Math.Max(1, total);
    }

    // ---------- 变量与成员落盘 ----------

    private VariableInfo? BuildVariable(DwarfCu cu, Die die)
    {
        string name = GetStringAttr(cu, die, AtName);
        if (string.IsNullOrEmpty(name)) return null;
        if (!die.Attrs.TryGetValue(AtLocation, out var loc)) return null;
        var addr = ResolveLocation(loc, cu);
        if (addr is null or 0) return null;

        var type = ResolveType(cu, GetTypeRef(cu, die), new HashSet<int>());
        if (type is null) return null;

        var fields = new List<SymbolFieldInfo>();
        if (type.Kind is "struct" or "union" && type.Members is { Count: > 0 })
            EmitComposite(type, addr.Value, addr.Value, name, 1, fields);
        else if (type.Kind == "array" && type.Count > 1)
            EmitArray(type, addr.Value, addr.Value, name, 1, fields);

        bool composite = fields.Count > 0;
        string typeName = composite
            ? (string.IsNullOrEmpty(type.Name) ? DisplayName(type) : type.Name)
            : DisplayName(type);
        int size = type.Size > 0 ? type.Size : 4;
        return new VariableInfo(name, addr.Value, typeName, size, composite, fields);
    }

    private void EmitComposite(TypeInfo type, ulong compositeAddr, ulong rootAddr, string prefix, int depth, List<SymbolFieldInfo> output)
    {
        if (type.Members is null) return;
        foreach (var m in type.Members)
        {
            if (output.Count >= MaxFields) return;
            ulong memberAddr = compositeAddr + (ulong)Math.Max(0, m.ByteOffset);
            string childPath = m.Anonymous ? prefix : (prefix.Length > 0 ? $"{prefix}.{m.Name}" : m.Name);

            if (m.Anonymous && m.Type.Kind is "struct" or "union" && m.Type.Members is { Count: > 0 } && depth < MaxDepth)
            {
                EmitComposite(m.Type, memberAddr, rootAddr, prefix, depth + 1, output);
                continue;
            }

            if (m.BitSize > 0)
            {
                output.Add(new SymbolFieldInfo(
                    m.Name, childPath, DisplayScalar(m.Type), memberAddr,
                    (int)(memberAddr - rootAddr), Math.Max(1, m.Type.Size), m.BitOffset, m.BitSize));
                continue;
            }

            if (m.Type.Kind is "struct" or "union" && m.Type.Members is { Count: > 0 } && depth < MaxDepth)
            {
                EmitComposite(m.Type, memberAddr, rootAddr, childPath, depth + 1, output);
                continue;
            }

            if (m.Type.Kind == "array" && m.Type.Count > 1 && m.Type.Element is not null)
            {
                EmitArray(m.Type, memberAddr, rootAddr, childPath, depth + 1, output);
                continue;
            }

            output.Add(new SymbolFieldInfo(
                m.Name, childPath, DisplayScalar(m.Type), memberAddr,
                (int)(memberAddr - rootAddr), Math.Max(1, m.Type.Size), 0, 0));
        }
    }

    private void EmitArray(TypeInfo array, ulong arrayAddr, ulong rootAddr, string prefix, int depth, List<SymbolFieldInfo> output)
    {
        if (array.Element is null) return;
        int count = Math.Min(array.Count, MaxArrayExpand);
        int stride = Math.Max(1, array.ElementSize);
        for (int i = 0; i < count && output.Count < MaxFields; i++)
        {
            ulong elemAddr = arrayAddr + (ulong)(i * stride);
            string path = $"{prefix}[{i}]";
            if (array.Element.Kind is "struct" or "union" && array.Element.Members is { Count: > 0 } && depth < MaxDepth)
            {
                EmitComposite(array.Element, elemAddr, rootAddr, path, depth + 1, output);
            }
            else
            {
                output.Add(new SymbolFieldInfo(
                    $"[{i}]", path, DisplayScalar(array.Element), elemAddr,
                    (int)(elemAddr - rootAddr), stride, 0, 0));
            }
        }
    }

    // ---------- 类型显示名 ----------

    private static string DisplayName(TypeInfo t)
    {
        switch (t.Kind)
        {
            case "array":
                return t.Element is null ? "array" : $"{DisplayName(t.Element)}[{t.Count}]";
            case "pointer":
                return string.IsNullOrEmpty(t.Name) ? "void *" : t.Name;
            case "enum":
                return IntTypeName(t.Size);
            case "function":
                return "code";
            case "struct":
                return string.IsNullOrEmpty(t.Name) ? "struct" : t.Name;
            case "union":
                return string.IsNullOrEmpty(t.Name) ? "union" : t.Name;
            case "base":
                return NormalizeBaseName(t.Name, t.Size);
            default:
                return string.IsNullOrEmpty(t.Name) ? IntTypeName(t.Size) : t.Name;
        }
    }

    private static string DisplayScalar(TypeInfo t) => DisplayName(t);

    private static string IntTypeName(int size) => size switch
    {
        1 => "u8",
        2 => "u16",
        8 => "u64",
        _ => "u32"
    };

    private static readonly HashSet<string> KnownScalarNames = new(StringComparer.Ordinal)
    {
        "bool", "_bool", "boolean", "char", "signed char", "unsigned char", "byte",
        "int8", "int8_t", "u8", "uint8", "uint8_t",
        "short", "short int", "unsigned short", "int16", "int16_t", "u16", "uint16", "uint16_t", "wchar_t",
        "int", "unsigned int", "long", "unsigned long", "signed", "unsigned",
        "int32", "int32_t", "u32", "uint32", "uint32_t", "s32",
        "long long", "unsigned long long", "int64", "int64_t", "u64", "uint64", "uint64_t", "s64",
        "float", "f32", "double", "f64", "single"
    };

    private static string NormalizeBaseName(string name, int size)
    {
        string n = (name ?? string.Empty).Trim().ToLowerInvariant();
        n = Regex.Replace(n, @"\b(const|volatile|register|struct|union|enum|class)\b", string.Empty).Trim();
        n = Regex.Replace(n, @"\s+", " ");
        n = n switch
        {
            "long unsigned int" or "unsigned long int" => "unsigned long",
            "long int" or "long signed int" => "long",
            "short unsigned int" or "unsigned short int" => "unsigned short",
            "short int" or "short signed int" => "short",
            "long long unsigned int" or "unsigned long long int" => "unsigned long long",
            "long long int" or "long long signed int" => "long long",
            "signed char" => "char",
            "unsigned" => "unsigned int",
            "signed" => "int",
            _ => n
        };
        if (n.Length > 0 && KnownScalarNames.Contains(n)) return n;
        return IntTypeName(size);
    }

    private static bool IsTypeTag(int tag) => tag is TagArrayType or TagClassType or TagEnumerationType
        or TagPointerType or TagReferenceType or TagStructureType or TagSubroutineType or TagTypedef
        or TagUnionType or TagBaseType or TagConstType or TagVolatileType or TagRestrictType
        or TagInterfaceType or TagUnspecifiedType or TagRvalueReferenceType or TagAtomicType;

    // ---------- 基础读取 ----------

    private sealed class ByteReader
    {
        private readonly byte[] _d;
        private readonly bool _le;
        public int Pos;
        public readonly int End;

        public ByteReader(byte[] data, int pos, int end, bool le)
        {
            _d = data;
            Pos = pos;
            End = Math.Min(end, data.Length);
            _le = le;
        }

        public bool Eof => Pos >= End;

        public byte U8()
        {
            if (Pos >= End) throw new EndOfStreamException();
            return _d[Pos++];
        }

        public ushort U16()
        {
            if (Pos + 2 > End) throw new EndOfStreamException();
            ushort v = _le ? BinaryPrimitives.ReadUInt16LittleEndian(_d.AsSpan(Pos)) : BinaryPrimitives.ReadUInt16BigEndian(_d.AsSpan(Pos));
            Pos += 2;
            return v;
        }

        public uint U32()
        {
            if (Pos + 4 > End) throw new EndOfStreamException();
            uint v = _le ? BinaryPrimitives.ReadUInt32LittleEndian(_d.AsSpan(Pos)) : BinaryPrimitives.ReadUInt32BigEndian(_d.AsSpan(Pos));
            Pos += 4;
            return v;
        }

        public ulong U64()
        {
            if (Pos + 8 > End) throw new EndOfStreamException();
            ulong v = _le ? BinaryPrimitives.ReadUInt64LittleEndian(_d.AsSpan(Pos)) : BinaryPrimitives.ReadUInt64BigEndian(_d.AsSpan(Pos));
            Pos += 8;
            return v;
        }

        public byte[] Bytes(int n)
        {
            if (n < 0 || Pos + n > End) throw new EndOfStreamException();
            var a = new byte[n];
            Array.Copy(_d, Pos, a, 0, n);
            Pos += n;
            return a;
        }

        public string CString()
        {
            int start = Pos;
            while (Pos < End && _d[Pos] != 0) Pos++;
            string s = Encoding.UTF8.GetString(_d, start, Pos - start);
            if (Pos < End) Pos++;
            return s;
        }

        public ulong ULEB()
        {
            ulong result = 0;
            int shift = 0;
            while (true)
            {
                byte b = U8();
                if (shift < 64) result |= (ulong)(b & 0x7f) << shift;
                shift += 7;
                if ((b & 0x80) == 0) break;
                if (shift > 70) break;
            }
            return result;
        }

        public long SLEB()
        {
            long result = 0;
            int shift = 0;
            byte b;
            do
            {
                b = U8();
                if (shift < 64) result |= (long)(b & 0x7f) << shift;
                shift += 7;
            } while ((b & 0x80) != 0 && shift < 70);
            if (shift < 64 && (b & 0x40) != 0) result |= -1L << shift;
            return result;
        }
    }

    private static ushort ReadU16(byte[] d, int off, bool le)
    {
        if (off < 0 || off + 2 > d.Length) return 0;
        return le ? BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(off)) : BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(off));
    }

    private static uint ReadU32(byte[] d, int off, bool le)
    {
        if (off < 0 || off + 4 > d.Length) return 0;
        return le ? BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(off)) : BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(off));
    }

    private static ulong ReadU64(byte[] d, int off, bool le)
    {
        if (off < 0 || off + 8 > d.Length) return 0;
        return le ? BinaryPrimitives.ReadUInt64LittleEndian(d.AsSpan(off)) : BinaryPrimitives.ReadUInt64BigEndian(d.AsSpan(off));
    }

    // 仅在设置 ARMDEBUG_DWARF_DEBUG=1 时输出诊断，默认零开销
    private static void DwarfLog(string message)
    {
        if (Environment.GetEnvironmentVariable("ARMDEBUG_DWARF_DEBUG") == "1")
            Console.Error.WriteLine("[dwarf] " + message);
    }

    private static string ReadCString(byte[] data, int offset)
    {
        if (offset < 0 || offset >= data.Length) return string.Empty;
        int end = offset;
        while (end < data.Length && data[end] != 0) end++;
        return Encoding.UTF8.GetString(data, offset, end - offset);
    }
}
