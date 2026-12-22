using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using ArmDebugPro.Core.Gateway;
using ArmDebugPro.Core.Models;
using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public sealed class GatewaySecurityTests : IClassFixture<GatewaySecurityTests.GatewayFixture>
{
    private readonly GatewayFixture _fx;
    public GatewaySecurityTests(GatewayFixture fx) => _fx = fx;

    [Fact]
    public async Task ReadOnly_BlocksExternalHardwareWriteEndpoints()
    {
        var cases = new (HttpMethod Method, string Path, string Body)[]
        {
            (HttpMethod.Post, "/api/v1/registers/write", """{"address":"0x20000000","value":"0x1"}"""),
            (HttpMethod.Post, "/api/v1/svd/registers/write", """{"address":"0x58020000","value":"0x1"}"""),
            (HttpMethod.Post, "/api/v1/core/registers/write", """{"index":0,"value":"0x1"}"""),
            (HttpMethod.Post, "/api/v1/memory/write", """{"address":"0x20000000","data":"01020304"}"""),
            (HttpMethod.Post, "/api/v1/flash/program", "{}"),
            (HttpMethod.Post, "/api/v1/flash/erase", "{}"),
            (HttpMethod.Post, "/api/v1/watch/write", """{"path":"g_motor.state","value":"1"}"""),
            (HttpMethod.Patch, "/api/v1/params", """{"updates":{"probe.speedKhz":1000}}"""),
            (HttpMethod.Patch, "/api/v1/params", """{"updates":{"flash.external.algoFlmPath":"C:\\evil.flm"}}"""),
        };

        foreach (var (method, path, body) in cases)
        {
            using var req = new HttpRequestMessage(method, path)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            using var res = await _fx.Client.SendAsync(req);
            var json = await res.Content.ReadAsStringAsync();
            Assert.True(res.StatusCode == HttpStatusCode.Forbidden, $"{method} {path} => {(int)res.StatusCode}: {json}");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            Assert.False(root.GetProperty("ok").GetBoolean(), path);
            Assert.Equal(ErrorCodes.SecurityModeRestricted, root.GetProperty("error").GetProperty("code").GetString());
            Assert.Equal("ReadOnly", root.GetProperty("securityMode").GetString());
        }
    }

    [Fact]
    public async Task ReadOnly_AllowsReadEndpointsWithBearerToken()
    {
        using var res = await _fx.Client.GetAsync("/api/v1/params/schema");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("ReadOnly", doc.RootElement.GetProperty("securityMode").GetString());
    }

    [Fact]
    public async Task ApiRequest_WithoutBearerToken_Returns401()
    {
        using var anonymous = new HttpClient { BaseAddress = _fx.Client.BaseAddress };
        using var res = await anonymous.GetAsync("/api/v1/params");
        var json = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(ErrorCodes.SecurityModeRestricted, doc.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task CrossOriginBrowserRequest_IsBlocked()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/params");
        req.Headers.TryAddWithoutValidation("Origin", "https://evil.example");
        using var res = await _fx.Client.SendAsync(req);
        var json = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(ErrorCodes.SecurityModeRestricted, doc.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task OccupiedPreferredPort_FallsBackToFreePort_AndWritesActualEndpoint()
    {
        var root = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var blocker = new TcpListener(IPAddress.Loopback, 0);
        JLinkBusArbiter? arbiter = null;
        BuildArtifactParserEngine? artifacts = null;
        KestrelGatewayHost? host = null;
        try
        {
            blocker.Start();
            int occupiedPort = ((IPEndPoint)blocker.LocalEndpoint).Port;

            var parameters = new ParameterStore(Path.Combine(root, "draft"));
            parameters.Patch(new Dictionary<string, object?>
            {
                ["gateway.securityMode"] = "ReadOnly",
                ["gateway.port"] = occupiedPort,
            }, isLocalUi: true);
            arbiter = new JLinkBusArbiter(parameters);
            artifacts = new BuildArtifactParserEngine(parameters);
            var sessionDir = Path.Combine(root, "session");
            host = new KestrelGatewayHost(
                parameters, arbiter, artifacts, new SvdDynamicLoader(),
                new FlashProgrammerEngine(parameters, arbiter), new EdgeRuleEngine(),
                sessionDir);

            await host.StartAsync();

            Assert.NotEqual(occupiedPort, host.Port);
            Assert.InRange(host.Port, 1, 65535);
            Assert.True(File.Exists(Path.Combine(sessionDir, "session.json")));
            using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(sessionDir, "session.json")));
            Assert.Equal(host.Port, new Uri(doc.RootElement.GetProperty("endpoint").GetString()!).Port);
            Assert.Equal(host.BearerToken, doc.RootElement.GetProperty("token").GetString());
        }
        finally
        {
            blocker.Stop();
            if (host is not null) await host.DisposeAsync();
            artifacts?.Dispose();
            arbiter?.Dispose();
            try { Directory.Delete(root, recursive: true); } catch { /* ignore cleanup errors */ }
        }
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void SessionFile_IsAtomicAndRestrictedToCurrentUserAndSystem()
    {
        var sessionPath = Path.Combine(_fx.SessionDirectory, "session.json");
        Assert.True(File.Exists(sessionPath));
        Assert.False(File.Exists(sessionPath + ".tmp"));

        using var doc = JsonDocument.Parse(File.ReadAllText(sessionPath));
        Assert.Equal(_fx.Host.BearerToken, doc.RootElement.GetProperty("token").GetString());
        Assert.Equal(_fx.Host.Port, new Uri(doc.RootElement.GetProperty("endpoint").GetString()!).Port);

        var security = new FileInfo(sessionPath).GetAccessControl();
        Assert.True(security.AreAccessRulesProtected);
        var currentUser = WindowsIdentity.GetCurrent().User;
        Assert.NotNull(currentUser);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .ToList();
        Assert.NotEmpty(rules);
        Assert.All(rules, rule =>
        {
            Assert.Contains(rule.IdentityReference, new[] { currentUser!, system });
            Assert.Equal(AccessControlType.Allow, rule.AccessControlType);
        });
        Assert.Contains(rules, rule => rule.IdentityReference.Equals(currentUser));
        Assert.Contains(rules, rule => rule.IdentityReference.Equals(system));
    }

    public sealed class GatewayFixture : IAsyncLifetime
    {
        private string _root = "";
        public string SessionDirectory => Path.Combine(_root, "session");
        public KestrelGatewayHost Host { get; private set; } = null!;
        public HttpClient Client { get; private set; } = null!;
        private ParameterStore _params = null!;
        private JLinkBusArbiter _arbiter = null!;
        private BuildArtifactParserEngine _artifacts = null!;

        public async Task InitializeAsync()
        {
            _root = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _params = new ParameterStore(Path.Combine(_root, "draft"));
            _params.Patch(new Dictionary<string, object?>
            {
                ["gateway.securityMode"] = "ReadOnly",
                ["gateway.port"] = GetFreePort(),
            }, isLocalUi: true);
            _arbiter = new JLinkBusArbiter(_params);
            _artifacts = new BuildArtifactParserEngine(_params);
            Host = new KestrelGatewayHost(
                _params, _arbiter, _artifacts, new SvdDynamicLoader(),
                new FlashProgrammerEngine(_params, _arbiter), new EdgeRuleEngine(),
                SessionDirectory);
            await Host.StartAsync();

            Client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{Host.Port}") };
            Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Host.BearerToken);
        }

        public async Task DisposeAsync()
        {
            Client?.Dispose();
            if (Host is not null) await Host.DisposeAsync();
            _artifacts?.Dispose();
            _arbiter?.Dispose();
            try { Directory.Delete(_root, recursive: true); } catch { /* ignore cleanup errors */ }
        }

        private static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}
