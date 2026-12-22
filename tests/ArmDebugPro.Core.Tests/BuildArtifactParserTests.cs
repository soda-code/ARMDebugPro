using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public class BuildArtifactParserTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public void IntelHex_LoadsSegment()
    {
        using var engine = new BuildArtifactParserEngine(new ParameterStore());

        var (ok, summary, errorCode, message) = engine.LoadArtifact(Fixture("sample.hex"));

        Assert.True(ok, message ?? errorCode);
        Assert.NotNull(summary);
        Assert.Equal("IHEX", summary!.Format);
        Assert.Contains(summary.Segments, s => s.Lma == 0x08000000UL && s.Size == 4);
        Assert.Equal(4UL, summary.FlashUsedBytes);
    }

    [Fact]
    public void MalformedElf_ReturnsParseError()
    {
        using var engine = new BuildArtifactParserEngine(new ParameterStore());

        var (ok, summary, errorCode, message) = engine.LoadArtifact(Fixture("malformed_trunc.elf"));

        Assert.False(ok);
        Assert.Null(summary);
        Assert.False(string.IsNullOrWhiteSpace(errorCode));
        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public void MissingArtifact_ReturnsInvalidElfFile()
    {
        using var engine = new BuildArtifactParserEngine(new ParameterStore());

        var (ok, summary, errorCode, _) = engine.LoadArtifact(Fixture("not_exists.elf"));

        Assert.False(ok);
        Assert.Null(summary);
        Assert.Equal(ArmDebugPro.Core.Models.ErrorCodes.InvalidElfFile, errorCode);
    }

    [Fact]
    public void MinimalElf32_SymtabIsParsedBySectionReader()
    {
        var dir = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var elfPath = Path.Combine(dir, "minimal.elf");
            File.WriteAllBytes(elfPath, BuildMinimalElf32WithSymtab());

            using var engine = new BuildArtifactParserEngine(new ParameterStore(Path.Combine(dir, "draft")));
            var (ok, summary, errorCode, message) = engine.LoadArtifact(elfPath);

            Assert.True(ok, message ?? errorCode);
            Assert.NotNull(summary);
            Assert.Equal("ELF32", summary!.Format);
            Assert.Equal(0x20000400UL, summary.RttControlBlockAddress);
            Assert.Equal(2, summary.SymbolCount); // FUNC 符号 main 被过滤，仅余 counter 与 _SEGGER_RTT

            var symbols = engine.SearchSymbols("", 0, "all", false, false, 100, true);
            Assert.Contains(symbols, s => s.Name == "counter" && s.Address == 0x20000000UL && s.Size == 4);
            Assert.Contains(symbols, s => s.Name == "_SEGGER_RTT" && s.Address == 0x20000400UL);
            Assert.DoesNotContain(symbols, s => s.Name == "main");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore cleanup errors */ }
        }
    }

    private static byte[] BuildMinimalElf32WithSymtab()
    {
        // 最小 ELF32 LE：无程序头，含 .strtab / .symtab / .shstrtab，用于验证流式节表解析
        byte[] strtab = BuildBytes(
            "\0main\0counter\0_SEGGER_RTT\0");
        byte[] shstrtab = BuildBytes(
            "\0.shstrtab\0.strtab\0.symtab\0");

        const int headerSize = 52;
        const int strtabOffset = headerSize;
        int symtabOffset = Align4(strtabOffset + strtab.Length);
        byte[] symtab = new byte[16 * 4];
        WriteSym(symtab, 1, 1, 0x08000101, 4, 0x02);      // STT_FUNC
        WriteSym(symtab, 2, 6, 0x20000000, 4, 0x11);      // STT_OBJECT
        WriteSym(symtab, 3, 14, 0x20000400, 16, 0x11);
        int shstrOffset = Align4(symtabOffset + symtab.Length);
        int shoff = Align4(shstrOffset + shstrtab.Length);

        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true);
        // ELF header
        bw.Write(new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F', 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
        bw.Write((ushort)2);       // e_type ET_EXEC
        bw.Write((ushort)40);      // e_machine ARM
        bw.Write((uint)1);         // e_version
        bw.Write((uint)0);         // e_entry
        bw.Write((uint)0);         // e_phoff
        bw.Write((uint)shoff);     // e_shoff
        bw.Write((uint)0);         // e_flags
        bw.Write((ushort)52);      // e_ehsize
        bw.Write((ushort)0);       // e_phentsize
        bw.Write((ushort)0);       // e_phnum
        bw.Write((ushort)40);      // e_shentsize
        bw.Write((ushort)4);       // e_shnum
        bw.Write((ushort)3);       // e_shstrndx

        WriteAt(ms, strtabOffset, strtab);
        WriteAt(ms, symtabOffset, symtab);
        WriteAt(ms, shstrOffset, shstrtab);
        WriteAt(ms, shoff, new byte[40]); // section 0: SHT_NULL
        WriteShdr(ms, shoff + 40, name: 11, type: 3, offsetData: strtabOffset, size: strtab.Length, link: 0, entsize: 0);
        WriteShdr(ms, shoff + 80, name: 19, type: 2, offsetData: symtabOffset, size: symtab.Length, link: 1, entsize: 16);
        WriteShdr(ms, shoff + 120, name: 1, type: 3, offsetData: shstrOffset, size: shstrtab.Length, link: 0, entsize: 0);
        return ms.ToArray();
    }

    private static byte[] BuildBytes(string s)
    {
        var bytes = new byte[s.Length];
        for (int i = 0; i < s.Length; i++) bytes[i] = (byte)s[i];
        return bytes;
    }

    private static int Align4(int n) => (n + 3) & ~3;

    private static void WriteSym(byte[] table, int index, uint name, uint value, uint size, byte info)
    {
        int o = index * 16;
        BitConverter.TryWriteBytes(table.AsSpan(o, 4), name);
        BitConverter.TryWriteBytes(table.AsSpan(o + 4, 4), value);
        BitConverter.TryWriteBytes(table.AsSpan(o + 8, 4), size);
        table[o + 12] = info;
    }

    private static void WriteAt(Stream s, int offset, byte[] data)
    {
        s.Position = offset;
        s.Write(data, 0, data.Length);
    }

    private static void WriteShdr(Stream s, int offset, uint name, uint type, int offsetData, int size, uint link, uint entsize)
    {
        s.Position = offset;
        using var bw = new BinaryWriter(s, System.Text.Encoding.UTF8, leaveOpen: true);
        bw.Write(name);
        bw.Write(type);
        bw.Write((uint)0);          // sh_flags
        bw.Write((uint)0);          // sh_addr
        bw.Write((uint)offsetData); // sh_offset
        bw.Write((uint)size);
        bw.Write(link);
        bw.Write((uint)0);          // sh_info
        bw.Write((uint)4);          // sh_addralign
        bw.Write(entsize);
    }
}
