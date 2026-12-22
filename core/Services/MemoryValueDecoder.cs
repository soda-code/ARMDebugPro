using System.Globalization;
using System.Text.RegularExpressions;

namespace ArmDebugPro.Core.Services;

/// <summary>
/// 按 DWARF / MAP 符号类型解码目标内存字节（小端）。
/// 支持标量（u8..u64 / i8..i64 / f32 / f64 / bool / char / 指针）、位域（bit[h:l] 或 bitOffset+bitWidth）
/// 与数组 / 结构体等聚合类型（返回尺寸摘要而非虚假数值）。
/// </summary>
public static class MemoryValueDecoder
{
    private static readonly Regex ArrayRx = new(@"^\[(?<n>\d+)\]$|^(?<base>.*?)\s*\[(?<n2>\d+)\]$", RegexOptions.Compiled);
    private static readonly Regex BitTypeRx = new(@"^bit\s*\[\s*(?<hi>\d+)\s*:\s*(?<lo>\d+)\s*\]$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public sealed record DecodedValue(bool Valid, double? Value, string Display, string? Error);

    /// <summary>数组元素个数（非数组返回 1）。</summary>
    public static int ArrayLength(string? type)
    {
        var m = ArrayRx.Match((type ?? "").Trim());
        if (!m.Success) return 1;
        var raw = m.Groups["n"].Success ? m.Groups["n"].Value : m.Groups["n2"].Value;
        return int.TryParse(raw, out var n) && n > 0 ? n : 1;
    }

    /// <summary>单个元素（去掉数组维度后）的字节宽度。</summary>
    public static int ElementSize(string? type)
    {
        // 数组维度在 TotalSize 中单独乘算，元素宽度必须去掉 [N] 后再判断
        var t = Normalize(StripArray(type));
        if (t.Length == 0) return 4;
        if (t.EndsWith("*")) return 4;                       // ARM32 指针
        if (t.Contains("**")) return 4;
        if (BitTypeRx.IsMatch(t)) return 4;

        return t switch
        {
            "bool" or "_bool" or "boolean" => 1,
            "char" or "int8" or "int8_t" or "u8" or "uint8" or "uint8_t" or "unsigned char" or "byte" => 1,
            "short" or "int16" or "int16_t" or "u16" or "uint16" or "uint16_t" or "unsigned short" or "wchar_t" => 2,
            "f32" or "float" or "single" => 4,
            "i32" or "int" or "int32" or "int32_t" or "s32" or "long" or "unsigned int" or "unsigned long" or "u32" or "uint32" or "uint32_t" => 4,
            "f64" or "double" or "f64_t" => 8,
            "i64" or "int64" or "int64_t" or "s64" or "long long" or "unsigned long long" or "u64" or "uint64" or "uint64_t" => 8,
            _ => 4
        };
    }

    /// <summary>整个变量的字节数（数组 = 元素宽 × 长度）。</summary>
    public static int TotalSize(string? type, int fallback = 4)
    {
        var len = ArrayLength(type);
        var elem = ElementSize(type);
        var size = len * elem;
        return size > 0 ? size : Math.Max(1, fallback);
    }

    public static (int BitOffset, int BitWidth) ParseBitField(string? type, int bitOffset = 0, int bitWidth = 0)
    {
        if (bitWidth > 0) return (Math.Max(0, bitOffset), bitWidth);
        var m = BitTypeRx.Match((type ?? "").Trim());
        if (!m.Success) return (0, 0);
        int hi = int.Parse(m.Groups["hi"].Value, CultureInfo.InvariantCulture);
        int lo = int.Parse(m.Groups["lo"].Value, CultureInfo.InvariantCulture);
        return (lo, Math.Max(1, hi - lo + 1));
    }

    /// <summary>从 <paramref name="buf"/> 的 <paramref name="offset"/> 处按类型解码。</summary>
    public static DecodedValue Decode(byte[]? buf, int offset, string? type, int bitOffset = 0, int bitWidth = 0)
    {
        if (buf is null || offset < 0 || offset >= buf.Length)
            return new DecodedValue(false, null, "--", "out_of_range");

        var t = Normalize(type);
        var (bo, bw) = ParseBitField(type, bitOffset, bitWidth);
        if (bw > 0)
        {
            int need = Math.Min(4, buf.Length - offset);
            ulong raw = ReadUInt(buf, offset, need);
            ulong mask = bw >= 64 ? ulong.MaxValue : ((1UL << bw) - 1);
            ulong bits = (raw >> bo) & mask;
            return new DecodedValue(true, bits, bits.ToString(CultureInfo.InvariantCulture), null);
        }

        if (ArrayLength(type) > 1)
        {
            int len = ArrayLength(type);
            int elem = ElementSize(type);
            var first = DecodeScalar(buf, offset, StripArray(type));
            var head = first.Valid && first.Value is not null ? $"/ 首项 {first.Display}" : "";
            return new DecodedValue(true, null, $"[{len}]{head}", null);
        }

        if (t is "" or "void" or "unknown")
            return new DecodedValue(false, null, "--", "unknown_type");

        // 结构体 / 联合体等聚合类型：无法从名字解码，只报告尺寸
        if (!IsScalar(t))
        {
            int sz = Math.Max(1, Math.Min(buf.Length - offset, ElementSize(t)));
            return new DecodedValue(true, null, $"{{{sz} 字节}}", null);
        }

        var d = DecodeScalar(buf, offset, t);
        if (!d.Valid) return d;
        return d with { Display = Format(t, d.Value) };
    }

    private static DecodedValue DecodeScalar(byte[] buf, int offset, string? rawType)
    {
        var t = Normalize(rawType);
        int avail = buf.Length - offset;
        if (t.EndsWith("*") || t.Contains("**"))
        {
            if (avail < 4) return new DecodedValue(false, null, "--", "short_read");
            uint p = BitConverter.ToUInt32(buf, offset);
            return new DecodedValue(true, p, $"0x{p:X8}", null);
        }

        int size = ElementSize(t);
        if (avail < size) return new DecodedValue(false, null, "--", "short_read");

        switch (t)
        {
            case "f32": case "float": case "single":
                return new DecodedValue(true, Math.Round(BitConverter.ToSingle(buf, offset), 4), "", null);
            case "f64": case "double":
                return new DecodedValue(true, Math.Round(BitConverter.ToDouble(buf, offset), 6), "", null);
            case "bool": case "_bool": case "boolean":
                return new DecodedValue(true, buf[offset] != 0 ? 1 : 0, "", null);
            case "char": case "int8": case "int8_t":
                return new DecodedValue(true, (sbyte)buf[offset], "", null);
            case "byte": case "u8": case "uint8": case "uint8_t": case "unsigned char":
                return new DecodedValue(true, buf[offset], "", null);
            case "short": case "int16": case "int16_t":
                return new DecodedValue(true, BitConverter.ToInt16(buf, offset), "", null);
            case "u16": case "uint16": case "uint16_t": case "unsigned short": case "wchar_t":
                return new DecodedValue(true, BitConverter.ToUInt16(buf, offset), "", null);
            case "i32": case "int": case "int32": case "int32_t": case "s32": case "long":
                return new DecodedValue(true, BitConverter.ToInt32(buf, offset), "", null);
            case "i64": case "int64": case "int64_t": case "s64": case "long long":
                return new DecodedValue(true, BitConverter.ToInt64(buf, offset), "", null);
            case "u64": case "uint64": case "uint64_t": case "unsigned long long":
                return new DecodedValue(true, BitConverter.ToUInt64(buf, offset), "", null);
            default:
                return new DecodedValue(true, BitConverter.ToUInt32(buf, offset), "", null);
        }
    }

    private static string Format(string type, double? v)
    {
        if (v is null) return "--";
        if (type is "f32" or "float" or "single" or "f64" or "double")
            return v.Value.ToString("0.####", CultureInfo.InvariantCulture);
        if (v.Value >= 1e9 || v.Value <= -1e9)
            return v.Value.ToString("0", CultureInfo.InvariantCulture);
        return v.Value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static bool IsScalar(string t) => t switch
    {
        "bool" or "_bool" or "boolean" or "char" or "int8" or "int8_t" or "u8" or "uint8" or "uint8_t" or "unsigned char" or "byte"
        or "short" or "int16" or "int16_t" or "u16" or "uint16" or "uint16_t" or "unsigned short" or "wchar_t"
        or "f32" or "float" or "single" or "i32" or "int" or "int32" or "int32_t" or "s32" or "long" or "unsigned int" or "unsigned long" or "u32" or "uint32" or "uint32_t"
        or "f64" or "double" or "i64" or "int64" or "int64_t" or "s64" or "long long" or "unsigned long long" or "u64" or "uint64" or "uint64_t" => true,
        _ => false
    };

    private static string StripArray(string? type) => Regex.Replace((type ?? "").Trim(), @"\s*\[\s*\d+\s*\]", "");

    private static string Normalize(string? type)
    {
        var t = (type ?? "").Trim();
        if (t.Length == 0) return "";
        t = Regex.Replace(t, @"\b(const|volatile|register|static|struct|union|enum|class)\b", "", RegexOptions.IgnoreCase).Trim();
        t = Regex.Replace(t, @"\s+", " ");
        t = Regex.Replace(t, @"^bit\s*\[", "bit[", RegexOptions.IgnoreCase);
        return t.ToLowerInvariant();
    }

    private static ulong ReadUInt(byte[] buf, int offset, int bytes)
    {
        ulong v = 0;
        for (int i = 0; i < bytes && offset + i < buf.Length; i++)
            v |= (ulong)buf[offset + i] << (8 * i);
        return v;
    }
}
