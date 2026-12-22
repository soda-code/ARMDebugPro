using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace ArmDebugPro.Desktop;

public static class WebAssets
{
    private static readonly (string ResourceName, string RelativePath)[] Files =
    {
        ("web/index.html", "index.html"),
        ("web/assets/theme.css", Path.Combine("assets", "theme.css")),
        ("web/assets/modules/api.js", Path.Combine("assets", "modules", "api.js")),
        ("web/assets/modules/data.js", Path.Combine("assets", "modules", "data.js")),
        ("web/assets/modules/mcu_presets.js", Path.Combine("assets", "modules", "mcu_presets.js")),
        ("web/assets/modules/svd_families.js", Path.Combine("assets", "modules", "svd_families.js")),
        ("web/assets/modules/svd_extensions.js", Path.Combine("assets", "modules", "svd_extensions.js")),
        ("web/assets/modules/app.js", Path.Combine("assets", "modules", "app.js"))
    };

    public static string ExtractToVersionedFolder()
    {
        var asm = Assembly.GetExecutingAssembly();
        // 只改前端资源（不动 C#）时 MVID 不变，因此把资源内容摘要也并入指纹，
        // 否则会命中旧缓存目录、继续加载上一版界面。
        var hashInput = $"{asm.GetName().Version}-{asm.ManifestModule.ModuleVersionId}-{ResourceDigest(asm)}";
        var buildHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hashInput)))[..12].ToLowerInvariant();

        var webRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ARMDebugPro", "web");
        var targetDir = Path.Combine(webRoot, buildHash);
        Directory.CreateDirectory(targetDir);

        foreach (var (resName, relPath) in Files)
        {
            using var stream = asm.GetManifestResourceStream(resName)
                ?? throw new InvalidOperationException($"缺少内嵌资源: {resName}");
            var outFile = Path.Combine(targetDir, relPath);
            Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
            // 目录名已包含资源内容摘要：同名文件存在即内容一致，跳过重复写盘（热启动少一次 300 KB IO）
            if (File.Exists(outFile) && new FileInfo(outFile).Length == stream.Length) continue;
            using var fs = File.Create(outFile);
            stream.CopyTo(fs);
        }

        _ = Task.Run(() => CleanupOldCaches(webRoot, buildHash));
        return targetDir;
    }

    private static string ResourceDigest(Assembly asm)
    {
        using var sha = SHA256.Create();
        using var all = new MemoryStream();
        foreach (var (resName, _) in Files)
        {
            using var s = asm.GetManifestResourceStream(resName);
            if (s is null) continue;
            s.CopyTo(all);
        }
        return Convert.ToHexString(sha.ComputeHash(all.ToArray()));
    }

    private static void CleanupOldCaches(string webRoot, string activeHash)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-7);
            foreach (var dir in Directory.GetDirectories(webRoot))
            {
                var name = Path.GetFileName(dir);
                if (string.Equals(name, activeHash, StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.GetLastWriteTimeUtc(dir) < cutoff)
                    Directory.Delete(dir, true);
            }
        }
        catch { /* ignore cleanup errors */ }
    }
}
