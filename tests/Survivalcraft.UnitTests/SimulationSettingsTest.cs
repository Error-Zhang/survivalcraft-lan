using Survivalcraft.Simulation.Configuration;
using System.Reflection;
using Engine;
using Engine.Graphics;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SimulationSettingsTest {
    [Fact]
    public void DefaultsMatchTheCurrentSimulationContract() {
        SimulationSettings settings = SimulationSettingsDefaults.Create();

        Assert.Equal(128, settings.VisibilityRange);
        Assert.Equal(7.5f, settings.CreativeReach);
        Assert.Equal(0.33f, settings.CreativeDigTime);
        Assert.Equal(10f, settings.LowFpsToTimeDeceleration);
        Assert.True(settings.MultithreadedTerrainUpdate);
    }

    [Fact]
    public void InvalidSimulationValuesAreRejected() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationSettings { VisibilityRange = 0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationSettings { CreativeReach = float.NaN }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationSettings { CreativeDigTime = 0f }.Validate());
    }
}

public sealed class ServerRuntimeOptionsTest {
    [Fact]
    public void DefaultsMatchTheDedicatedServerContract() {
        ServerRuntimeOptions options = ServerRuntimeOptionsDefaults.Create();

        Assert.Equal(28887, options.ServerPort);
        Assert.Equal(4096, options.NetworkChunkSize);
        Assert.True(options.AllowLanConnection);
        Assert.StartsWith("https://", options.CenterServerUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidServerOptionsAreRejected() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServerRuntimeOptions { ServerPort = 65536 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServerRuntimeOptions { NetworkChunkSize = 0 }.Validate());
        Assert.Throws<ArgumentException>(() => new ServerRuntimeOptions { CenterServerUrl = "file:///tmp/server" }.Validate());
    }
}

public sealed class RuntimeConfigurationSnapshotTest {
    [Fact]
    public void DefaultsContainValidatedSimulationAndServerSettings() {
        RuntimeConfigurationSnapshot snapshot = RuntimeConfigurationSnapshotDefaults.Create();

        Assert.Equal(128, snapshot.Simulation.VisibilityRange);
        Assert.Equal(28887, snapshot.Server.ServerPort);
    }

    [Fact]
    public void NullConfigurationPartsAreRejected() {
        Assert.Throws<ArgumentNullException>(() => new RuntimeConfigurationSnapshot(null, ServerRuntimeOptionsDefaults.Create()).Validate());
        Assert.Throws<ArgumentNullException>(() => new RuntimeConfigurationSnapshot(SimulationSettingsDefaults.Create(), null).Validate());
    }

    [Fact]
    public void FactoryMergesOverridesWithValidatedDefaults() {
        RuntimeConfigurationSnapshot snapshot = RuntimeConfigurationSnapshotFactory.Create(
            new RuntimeConfigurationOverrides {
                VisibilityRange = 256,
                NetworkChunkSize = 8192,
                CenterServerUrl = "https://example.test"
            });

        Assert.Equal(256, snapshot.Simulation.VisibilityRange);
        Assert.Equal(8192, snapshot.Server.NetworkChunkSize);
        Assert.Equal("https://example.test", snapshot.Server.CenterServerUrl);
        Assert.Equal(7.5f, snapshot.Simulation.CreativeReach);
        Assert.Equal(28887, snapshot.Server.ServerPort);
    }

    [Fact]
    public void FactoryRejectsInvalidOverrides() {
        Assert.Throws<ArgumentOutOfRangeException>(() => RuntimeConfigurationSnapshotFactory.Create(
            new RuntimeConfigurationOverrides { VisibilityRange = 0 }));
        Assert.Throws<ArgumentException>(() => RuntimeConfigurationSnapshotFactory.Create(
            new RuntimeConfigurationOverrides { CenterServerUrl = "file:///tmp/server" }));
    }
}

public sealed class RuntimeConfigurationStoreTest {
    [Fact]
    public void ReplacePublishesTheCompleteSnapshot() {
        RuntimeConfigurationStore store = new(RuntimeConfigurationSnapshotDefaults.Create());
        RuntimeConfigurationSnapshot next = new(
            new SimulationSettings { VisibilityRange = 256 },
            new ServerRuntimeOptions { ServerPort = 28900 });

        store.Replace(next);

        Assert.Same(next, store.Current);
        Assert.Equal(256, store.Current.Simulation.VisibilityRange);
        Assert.Equal(28900, store.Current.Server.ServerPort);
    }
}

public sealed class SettingsManagerRegressionTest {
    [Fact]
    public void ProjectRuntimeUsesTheApplicationConfigurationStore() {
        int previousVisibilityRange = SettingsManager.VisibilityRange;
        float previousCreativeReach = SettingsManager.CreativeReach;
        try {
            SettingsManager.VisibilityRange = 256;
            SettingsManager.CreativeReach = 9f;
            GameRuntimeServices.ConfigureApplicationFromSettings();

            GameRuntimeServices runtime = GameRuntimeServices.CreateForProject(null);
            SettingsManager.VisibilityRange = 320;

            Assert.Equal(320, runtime.SimulationSettings.VisibilityRange);
            Assert.Equal(9f, runtime.SimulationSettings.CreativeReach);
        }
        finally {
            SettingsManager.VisibilityRange = previousVisibilityRange;
            SettingsManager.CreativeReach = previousCreativeReach;
            GameRuntimeServices.ConfigureApplicationFromSettings();
        }
    }

    [Fact]
    public void ScreenshotSizeCustomStoresTheClampedValue() {
        FieldInfo backingField = typeof(SettingsManager).GetField("m_screenshotSizeCustom", BindingFlags.Static | BindingFlags.NonPublic);
        Point2 originalSize = (Point2)backingField.GetValue(null);
        int originalMaxTextureSize = GLWrapper.GL_MAX_TEXTURE_SIZE;
        try {
            GLWrapper.GL_MAX_TEXTURE_SIZE = 4096;
            SettingsManager.ScreenshotSizeCustom = new Point2(8192, 100);
            Assert.Equal(new Point2(4096, 120), SettingsManager.ScreenshotSizeCustom);
        }
        finally {
            GLWrapper.GL_MAX_TEXTURE_SIZE = originalMaxTextureSize;
            backingField.SetValue(null, originalSize);
        }
    }
}
