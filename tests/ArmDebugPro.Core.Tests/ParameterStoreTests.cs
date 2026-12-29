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
    public void Defaults_UseStm32F103DeviceAndFamily()
    {
        var dir = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new ParameterStore(dir);
            Assert.Equal("STM32F103C8", store.Get("probe.device", ""));
            Assert.Equal("stm32f1", store.Get("probe.deviceFamily", ""));
            Assert.Equal("STM32F103.svd", store.Get("symbols.svdPath", ""));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore cleanup errors */ }
        }
    }

    [Fact]
    public void RestoredDraft_ReDerivesDeviceFamilyFromDevice()
    {
        var dir = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "last-session.armproj"), """
                { "probe.device": "STM32H7R7L8", "probe.deviceFamily": "stm32f1" }
                """);
            var store = new ParameterStore(dir);
            Assert.Equal("STM32H7R7L8", store.Get("probe.device", ""));
            Assert.Equal("stm32h7", store.Get("probe.deviceFamily", ""));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore cleanup errors */ }
        }
    }

    [Fact]
    public void Defaults_UseLowMemoryBufferConfiguration()
    {
        var dir = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new ParameterStore(dir);
            Assert.Equal(15000, store.Get("rtt.maxBufferLines", 0));
            Assert.Equal(10000, store.Get("watch.bufferDepth", 0));
            Assert.False(store.Get("recorder.enabled", true));
            Assert.Equal(5, store.Get("recorder.ringBufferMinutes", 0));
            Assert.Equal("FullDwarf", store.Get("symbols.dwarfParseMode", ""));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore cleanup errors */ }
        }
    }

    [Fact]
    public void LegacyDraft_OldBufferDefaults_AreMigratedOnce()
    {
        var dir = Path.Combine(Path.GetTempPath(), "armdebugpro-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // 旧版草稿没有 __schemaVersion，且保存了旧默认值
            File.WriteAllText(Path.Combine(dir, "last-session.armproj"), """
                {
                  "recorder.enabled": true,
                  "recorder.ringBufferMinutes": 10,
                  "rtt.maxBufferLines": 100000,
                  "watch.pollIntervalMs": 250
                }
                """);
            var migrated = new ParameterStore(dir);
            Assert.False(migrated.Get("recorder.enabled", true));
            Assert.Equal(5, migrated.Get("recorder.ringBufferMinutes", 0));
            Assert.Equal(15000, migrated.Get("rtt.maxBufferLines", 0));
            Assert.Equal(250, migrated.Get("watch.pollIntervalMs", 0));

            // v2 草稿里用户显式设置为 true/10 的值不再被迁移
            File.WriteAllText(Path.Combine(dir, "last-session.armproj"), """
                {
                  "__schemaVersion": 2,
                  "recorder.enabled": true,
                  "recorder.ringBufferMinutes": 10,
                  "rtt.maxBufferLines": 100000
                }
                """);
            var restored = new ParameterStore(dir);
            Assert.True(restored.Get("recorder.enabled", false));
            Assert.Equal(10, restored.Get("recorder.ringBufferMinutes", 0));
            Assert.Equal(100000, restored.Get("rtt.maxBufferLines", 0));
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
