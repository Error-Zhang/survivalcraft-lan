#nullable enable

using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainLocationPublicationTest {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NotificationSeesLatestCommittedLocationAndAcceptsTheReturnedSection(bool synchronous) {
        using PublicationFixture fixture = new();
        TerrainUpdater updater = fixture.Updater;
        Vector3 first = new(8, 8, 8);
        Vector3 latest = new(24, 40, 8);
        Assert.True(updater.UpdateEvent.WaitOne(0));
        try {
            updater.SetUpdateLocation(0, first, 24, 24);
            updater.SetUpdateLocation(0, latest, 24, 24);
            updater.Update();
            Assert.Empty(fixture.Mod.Notifications);
            Assert.Empty(updater.UpdateLocations);
        }
        finally {
            updater.UpdateEvent.Set();
        }

        if (synchronous) {
            updater.UpdateFullySynchronously();
        }
        else {
            updater.Update();
        }

        Notification notification = Assert.Single(fixture.Mod.Notifications);
        Assert.Equal(latest, notification.Position);
        Assert.Equal(latest, updater.UpdateLocations[0].Position);
        Assert.True(notification.UpdateEventReleased);
        Assert.True(notification.SectionApplied);
        Assert.True(updater.IsNetworkSectionLoaded(VoxelChunk.GetChunkCoordinates(Terrain.ToCell(latest))));
    }

    [Fact]
    public void RemovedPendingLocationDoesNotNotifyTheServer() {
        using PublicationFixture fixture = new();
        fixture.Updater.SetUpdateLocation(0, new Vector3(24, 40, 8), 24, 24);
        fixture.Updater.RemoveUpdateLocation(0);
        fixture.Updater.UpdateFullySynchronously();

        Assert.Empty(fixture.Mod.Notifications);
        Assert.Empty(fixture.Updater.UpdateLocations);
    }

    [Fact]
    public void UpdatingTheLastCenterAloneDoesNotNotifyTheServer() {
        using PublicationFixture fixture = new();
        fixture.Updater.SetUpdateLocation(0, new Vector3(24, 40, 8), 24, 24);
        fixture.Updater.UpdateFullySynchronously();
        fixture.Mod.Notifications.Clear();
        fixture.Updater.SetLastChunksUpdateCenter(0, null);
        fixture.Updater.UpdateFullySynchronously();

        Assert.Empty(fixture.Mod.Notifications);
        Assert.Null(fixture.Updater.UpdateLocations[0].LastChunksUpdateCenter);
    }

    sealed record Notification(Vector3 Position, bool UpdateEventReleased, bool SectionApplied);

    sealed class PublicationMod : ModLoader {
        public List<Notification> Notifications { get; } = [];

        public override void OnNetworkTerrainPlayerLocationUpdate(TerrainUpdater updater, TerrainUpdater.UpdateLocation location) {
            bool eventReleased = updater.UpdateEvent.WaitOne(0);
            bool applied = false;
            if (eventReleased) {
                updater.UpdateEvent.Set();
                Point3 coordinates = VoxelChunk.GetChunkCoordinates(Terrain.ToCell(location.Position));
                Span<int> shafts = stackalloc int[TerrainColumn.Size * TerrainColumn.Size];
                shafts.Clear();
                applied = updater.TryApplyNetworkSection(new VoxelChunk(coordinates), shafts);
            }
            Notifications.Add(new Notification(location.Position, eventReleased, applied));
        }
    }

    sealed class PublicationFixture : IDisposable {
        const string HookName = nameof(ModLoader.OnNetworkTerrainPlayerLocationUpdate);
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly bool m_previousMultithreading = SettingsManager.MultithreadedTerrainUpdate;
        readonly ModsManager.ModHook? m_previousHook;
        readonly Terrain m_terrain = new();

        public PublicationFixture() {
            BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
            WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
            project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings });
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain subsystem = new() { m_project = project, Terrain = m_terrain };
            Updater = new TerrainUpdater(subsystem);

            NetworkManager.IsClientRunningFunc = static () => true;
            SettingsManager.MultithreadedTerrainUpdate = false;
            ModsManager.ModHooks.TryGetValue(HookName, out m_previousHook);
            ModsManager.ModHook hook = new(HookName);
            hook.Add(Mod);
            ModsManager.ModHooks[HookName] = hook;
        }

        public TerrainUpdater Updater { get; }
        public PublicationMod Mod { get; } = new();

        public void Dispose() {
            if (m_previousHook == null) {
                ModsManager.ModHooks.Remove(HookName);
            }
            else {
                ModsManager.ModHooks[HookName] = m_previousHook;
            }
            SettingsManager.MultithreadedTerrainUpdate = m_previousMultithreading;
            NetworkManager.IsClientRunningFunc = m_previousClient;
            Updater.Dispose();
            m_terrain.Dispose();
        }
    }
}
