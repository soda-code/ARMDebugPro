using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public sealed class ParameterStoreTests
{
    [Fact]
    public async Task PollInterval_PersistsToArmprojDraftAndRestores()
    {
        var dir = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new ParameterStore(dir);
            store.Patch(new Dictionary<string, object?>
            {
                ["watch.pollIntervalMs"] = 250,
            }, isLocalUi: true);

            var draft = Path.Combine(dir, "last-session.armproj");
            var deadline = DateTime.UtcNow.AddSeconds(3);
            while (DateTime.UtcNow < deadline)
            {
                if (File.Exists(draft) && File.ReadAllText(draft).Contains("250", StringComparison.Ordinal)) break;
                await Task.Delay(50);
            }
            Assert.True(File.Exists(draft));
            Assert.Contains("watch.pollIntervalMs", File.ReadAllText(draft));

            var restored = new ParameterStore(dir);
            Assert.Equal(250, restored.Get("watch.pollIntervalMs", 120));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore cleanup errors */ }
        }
    }

    [Fact]
    public void LegacyDefaultPollInterval_IsNormalizedByPatchValidation()
    {
        var dir = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new ParameterStore(dir);
            var (ok, errorCode, message, applied) = store.Patch(new Dictionary<string, object?>
            {
                ["watch.pollIntervalMs"] = 1,
            }, isLocalUi: true);
            Assert.True(ok, message ?? errorCode);
            Assert.Equal(1, Convert.ToInt32(applied["watch.pollIntervalMs"]));
            Assert.Equal(1, store.Get("watch.pollIntervalMs", 120));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore cleanup errors */ }
        }
    }
}
