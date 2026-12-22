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
    /// 原子写入 session.json：先写临时文件并收紧 ACL，再替换目标文件，
    /// 避免外部工具读到半截 JSON 或其它 Windows 用户读取明文 Bearer Token。
    /// </summary>
    private void WriteSessionFile(int port)
    {
        try
        {
            var dir = _sessionDirectory;
            if (string.IsNullOrWhiteSpace(dir))
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                dir = Path.Combine(home, ".armdebugpro");
            }
            Directory.CreateDirectory(dir);
            var sessionPath = Path.Combine(dir, "session.json");
            var tmpPath = sessionPath + ".tmp";
            var payload = JsonSerializer.Serialize(new
            {
                endpoint = $"http://127.0.0.1:{port}",
                wsEndpoint = $"ws://127.0.0.1:{port}/ws/stream",
                mcpEndpoint = $"http://127.0.0.1:{port}/mcp",
                token = _bearerToken,
                pid = Environment.ProcessId,
                startedAt = DateTimeOffset.UtcNow
            }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(tmpPath, payload);
            HardenSessionFileAcl(tmpPath);
            File.Move(tmpPath, sessionPath, overwrite: true);
            HardenSessionFileAcl(sessionPath);
        }
        catch { /* ignore session file write issues */ }
    }

    private static void HardenSessionFileAcl(string path)
    {
        if (!OperatingSystem.IsWindows()) return;
        try { ApplyWindowsSessionAcl(path); }
        catch { /* 权限收紧失败不阻断网关启动，保持原继承 ACL */ }
    }

    [SupportedOSPlatform("windows")]
    private static void ApplyWindowsSessionAcl(string path)
    {
        var currentUser = WindowsIdentity.GetCurrent().User;
        if (currentUser is null) return;

        var security = new FileSecurity();
        security.SetOwner(currentUser);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            currentUser, FileSystemRights.FullControl, AccessControlType.Allow));
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        security.AddAccessRule(new FileSystemAccessRule(
            system, FileSystemRights.FullControl, AccessControlType.Allow));
        new FileInfo(path).SetAccessControl(security);
    }
}
