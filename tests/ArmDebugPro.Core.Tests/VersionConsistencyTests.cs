using System.Xml.Linq;

namespace ArmDebugPro.Core.Tests;

public sealed class VersionConsistencyTests
{
    private const string ProductVersion = "V1.0.03.R";
    private const string ClrVersion = "1.0.3";

    [Fact]
    public void Version_IsConsistentAcrossProjectsIndexAndActiveSpecs()
    {
        var root = FindRepoRoot();
        var index = File.ReadAllText(Path.Combine(root, "index.html"));
        Assert.Contains($"<title>ARMDebugPro {ProductVersion}</title>", index);
        Assert.DoesNotContain("V1.0.01.R", index);
        Assert.DoesNotContain("V1.0.02.R", index);

        foreach (var rel in new[] { "core/ArmDebugPro.Core.csproj", "desktop/ArmDebugPro.Desktop.csproj" })
        {
            var doc = XDocument.Load(Path.Combine(root, rel));
            var prop = doc.Root!.Element("PropertyGroup")!;
            Assert.StartsWith(ClrVersion, prop.Element("Version")!.Value);
            Assert.StartsWith(ClrVersion, prop.Element("AssemblyVersion")!.Value);
            Assert.StartsWith(ClrVersion, prop.Element("FileVersion")!.Value);
            Assert.Equal(ProductVersion, prop.Element("InformationalVersion")!.Value);
        }

        foreach (var rel in new[] { "docs/armdebugpro_v4_12.md", "docs/spec-ui.md", "docs/devices.md", "docs/spec-api.md", "docs/CHANGELOG.md" })
        {
            Assert.Contains(ProductVersion, File.ReadAllText(Path.Combine(root, rel)));
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ARMDebugPro.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("ARMDebugPro.sln not found above test output directory");
    }
}
