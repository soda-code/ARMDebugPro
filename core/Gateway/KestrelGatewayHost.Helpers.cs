using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using ArmDebugPro.Core.Models;
using ArmDebugPro.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArmDebugPro.Core.Gateway;

public sealed partial class KestrelGatewayHost
{
    private static string ArmRegName(int index) => index switch
    {
        15 => "PC (R15)",
        >= 0 and <= 12 => $"R{index}",
        _ => $"reg[{index}]"
    };

    private static bool TryParseAddress(string? raw, out ulong address)
    {
        address = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var text = raw.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) text = text[2..];
        return ulong.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out address);
    }

    // 允许 "0x..." / 十进制 / 纯十六进制串（如 "58020000"）三种写法
    private static bool TryParseNumber(string? raw, out ulong value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var text = raw.Trim().Replace("_", "").Replace(" ", "");
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(text[2..], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value);
        if (ulong.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value)) return true;
        return text.All(Uri.IsHexDigit) &&
               ulong.TryParse(text, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value);
    }

    private static uint widthMask(int width) => width switch { 1 => 0x000000FFu, 2 => 0x0000FFFFu, _ => 0xFFFFFFFFu };

    // 统一读一个 1/2/4 字节寄存器（内存映射空间都用 ReadMemory 实现）
    private (bool Ok, uint Value, byte[] Bytes, string? Error) ReadRegisterWord(ulong address, int width, int coreIndex)
    {
        var (ok, data, err) = _arbiter.Backend.ReadMemory(address, width, coreIndex);
        if (!ok || data.Length < width)
            return (false, 0, Array.Empty<byte>(), err ?? ErrorCodes.RegisterReadFailed);
        uint value = width switch
        {
            1 => data[0],
            2 => BitConverter.ToUInt16(data, 0),
            _ => BitConverter.ToUInt32(data, 0)
        };
        return (true, value, data, null);
    }

    // SVD 语义定位：外设名 + 寄存器名 → 绝对地址（外部 .svd 或内置族经 /svd/peripherals 载入后才可用）
    private bool TryResolveSvdRegister(string? periphName, string? regName, out ulong address)
    {
        address = 0;
        if (string.IsNullOrWhiteSpace(periphName) || string.IsNullOrWhiteSpace(regName)) return false;
        var periph = _svd.LoadedPeripherals.FirstOrDefault(p => string.Equals(p.Name, periphName, StringComparison.OrdinalIgnoreCase));
        if (periph is null) return false;
        var reg = periph.Registers.FirstOrDefault(r => string.Equals(r.Name, regName, StringComparison.OrdinalIgnoreCase));
        if (reg is null) return false;
        address = periph.BaseAddress + reg.Offset;
        return true;
    }
}
