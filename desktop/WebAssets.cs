using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace ArmDebugPro.Desktop;

public static class WebAssets
{
    private const string ResourcePrefix = "web/";

    public static string ExtractToVersionedFolder()
    {
        var asm = Assembly.GetExecutingAssembly();
        var files = DiscoverFiles(asm);
        // 只改前端资源（不动 C#）时 MVID 不变，因此把资源内容摘要也并入指纹，
        // 否则会命中旧缓存目录、继续加载上一版界面。
        var hashInput = $"{asm.GetName().Version}-{asm.ManifestModule.ModuleVersionId}-{ResourceDigest(asm, files)}";
        var buildHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hashInput)))[..12].ToLowerInvariant();

        var webRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ARMDebugPro", "web");
        var targetDir = Path.Combine(webRoot, buildHash);
        Directory.CreateDirectory(targetDir);

        foreach (var (resName, relPath) in files)
        {
            using var stream = asm.GetManifestResourceStream(resName)
                ?? throw new InvalidOperationException($"缺少内嵌资源: {resName}");
            var outFile = Path.Combine(targetDir, relPath);
            Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
            // 目录名已包含资源内容摘要：同名文件存在即内容一致，跳过重复写盘。
            if (File.Exists(outFile) && new FileInfo(outFile).Length == stream.Length) continue;
            using var fs = File.Create(outFile);
            stream.CopyTo(fs);
        }

        // 虚拟主机首屏依赖这两个入口，缺失时明确失败，避免白屏排障困难。
        if (!File.Exists(Path.Combine(targetDir, "index.html")) ||
            !File.Exists(Path.Combine(targetDir, "assets", "js", "main.js")))
        {
            throw new InvalidOperationException($"Web 资源释放不完整: {targetDir}");
        }

        _ = Task.Run(() => CleanupOldCaches(webRoot, buildHash));
        return targetDir;
    }

    private static (string ResourceName, string RelativePath)[] DiscoverFiles(Assembly asm)
    {
        var files = new List<(string ResourceName, string RelativePath)>();
        foreach (var rawName in asm.GetManifestResourceNames())
        {
            // MSBuild 在 Windows 下可能把 %(RecursiveDir) 的反斜杠写入资源名，统一归一化为 '/'。
            var normalized = rawName.Replace('\\', '/');
            if (!normalized.StartsWith(ResourcePrefix, StringComparison.Ordinal)) continue;
            var rel = normalized[ResourcePrefix.Length..];
            if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..", StringComparison.Ordinal)) continue;
            var relPath = Path.Combine(rel.Split('/', StringSplitOptions.RemoveEmptyEntries));
            files.Add((rawName, relPath));
        }
        return files
            .OrderBy(f => f.RelativePath.Replace('\\', '/'), StringComparer.Ordinal)
            .ToArray();
    }

    private static string ResourceDigest(Assembly asm, (string ResourceName, string RelativePath)[] files)
    {
        // 流式摘要：避免把全部内嵌前端资源先拼进 MemoryStream 再 ToArray()（启动期双份临时分配）
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[64 * 1024];
        foreach (var (resName, _) in files)
        {
            using var s = asm.GetManifestResourceStream(resName);
            if (s is null) continue;
            int read;
            while ((read = s.Read(buffer, 0, buffer.Length)) > 0) sha.AppendData(buffer, 0, read);
        }
        return Convert.ToHexString(sha.GetHashAndReset());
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
