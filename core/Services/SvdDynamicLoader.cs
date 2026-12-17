using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

namespace ArmDebugPro.Core.Services;

public sealed record SvdBitField(string Name, int BitOffset, int BitWidth, string Description);
public sealed record SvdRegister(string Name, uint Offset, uint ResetValue, string Access, List<SvdBitField> Fields);
public sealed record SvdPeripheral(string Name, ulong BaseAddress, string GroupName, List<SvdRegister> Registers);

public sealed class SvdDynamicLoader
{
    private readonly string _cacheDir;
    public List<SvdPeripheral> LoadedPeripherals { get; private set; } = new();
    public string SourceMode { get; private set; } = "BuiltinFamily";

    public SvdDynamicLoader()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _cacheDir = Path.Combine(localAppData, "ARMDebugPro", "svd-cache");
        Directory.CreateDirectory(_cacheDir);
    }

    public (bool Ok, int PeripheralCount, string? Error) LoadFromXml(string svdPath)
    {
        if (string.IsNullOrWhiteSpace(svdPath) || !File.Exists(svdPath))
            return (false, 0, $"SVD file not found: {svdPath}");

        try
        {
            var bytes = File.ReadAllBytes(svdPath);
            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var cacheFile = Path.Combine(_cacheDir, $"{sha}.json");

            if (File.Exists(cacheFile))
            {
                var cached = JsonSerializer.Deserialize<List<SvdPeripheral>>(File.ReadAllText(cacheFile));
                if (cached is { Count: > 0 })
                {
                    LoadedPeripherals = cached;
                    SourceMode = "ExternalXml";
                    return (true, cached.Count, null);
                }
            }

            var doc = XDocument.Parse(System.Text.Encoding.UTF8.GetString(bytes));
            var peripherals = new List<SvdPeripheral>();
            foreach (var pNode in doc.Descendants("peripheral"))
            {
                var name = pNode.Element("name")?.Value?.Trim();
                var baseStr = pNode.Element("baseAddress")?.Value?.Trim();
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(baseStr)) continue;
                ulong baseAddr = ParseHexOrDec(baseStr);
                var group = pNode.Element("groupName")?.Value?.Trim() ?? "PERIPH";
                var regs = new List<SvdRegister>();

                foreach (var rNode in pNode.Descendants("register"))
                {
                    var rName = rNode.Element("name")?.Value?.Trim();
                    if (string.IsNullOrEmpty(rName)) continue;
                    uint off = (uint)ParseHexOrDec(rNode.Element("addressOffset")?.Value ?? "0");
                    uint reset = (uint)ParseHexOrDec(rNode.Element("resetValue")?.Value ?? "0");
                    var acc = rNode.Element("access")?.Value?.Trim() ?? "read-write";
                    var fields = new List<SvdBitField>();

                    foreach (var fNode in rNode.Descendants("field"))
                    {
                        var fName = fNode.Element("name")?.Value?.Trim();
                        if (string.IsNullOrEmpty(fName)) continue;
                        int bitOff = (int)ParseHexOrDec(fNode.Element("bitOffset")?.Value ?? "0");
                        int bitWid = (int)ParseHexOrDec(fNode.Element("bitWidth")?.Value ?? "1");
                        var desc = fNode.Element("description")?.Value?.Trim() ?? "";
                        fields.Add(new SvdBitField(fName, bitOff, bitWid, desc));
                    }
                    regs.Add(new SvdRegister(rName, off, reset, acc, fields));
                }
                peripherals.Add(new SvdPeripheral(name, baseAddr, group, regs));
            }

            LoadedPeripherals = peripherals;
            SourceMode = "ExternalXml";
            File.WriteAllText(cacheFile, JsonSerializer.Serialize(peripherals));
            return (true, peripherals.Count, null);
        }
        catch (Exception ex)
        {
            return (false, 0, ex.Message);
        }
    }

    private static ulong ParseHexOrDec(string raw)
    {
        var s = raw.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return Convert.ToUInt64(s[2..], 16);
        return ulong.TryParse(s, out var v) ? v : 0;
    }
}
