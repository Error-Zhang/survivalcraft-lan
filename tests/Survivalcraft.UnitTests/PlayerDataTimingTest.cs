using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PlayerDataTimingTest {
    [Fact]
    public void RemovingPlayerReleasesTerrainDemandAndStopsItsLifecycle() {
        using Terrain world = new();
        Project project = new();
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        SubsystemTerrain terrain = new() { m_project = project, Terrain = world };
        using TerrainUpdater updater = new(terrain);
        terrain.TerrainUpdater = updater;
        SubsystemPlayers players = new() { m_subsystemTerrain = terrain };
        PlayerData leaving = new() { PlayerIndex = 1 };
        PlayerData staying = new() { PlayerIndex = 2 };
        players.AddPlayerDataForTesting(leaving);
        players.AddPlayerDataForTesting(staying);
        int updates = 0;
        leaving.m_stateMachine.AddState("TestPlaying", null, () => updates++, null);
        leaving.m_stateMachine.TransitionTo("TestPlaying");
        leaving.Update();
        updater.SetUpdateLocation(leaving.PlayerIndex, new Vector3(8f, 64f, 8f), 32f, 48f);
        updater.SetUpdateLocation(staying.PlayerIndex, new Vector3(24f, 64f, 24f), 32f, 48f);

        players.RemovePlayerData(leaving);
        leaving.Update();

        Assert.Equal(1, updates);
        Assert.Null(leaving.m_stateMachine.CurrentState);
        Assert.Null(updater.m_pendingLocations[leaving.PlayerIndex]);
        Assert.NotNull(updater.m_pendingLocations[staying.PlayerIndex]);
        Assert.Same(staying, Assert.Single(players.PlayersData));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    public void LoadingWaitUsesElapsedFrameTimeAtDifferentFrameRates(int framesPerSecond) {
        SubsystemUpdate updates = new() { UpdatesPerFrame = 1 };
        SubsystemTime time = new() {
            m_subsystemPlayers = new SubsystemPlayers(),
            m_subsystemUpdate = updates,
            MaxGameTimeDelta = 0.1f,
            GameTimeFactor = 0f
        };
        updates.m_subsystemTime = time;
        PlayerData player = new() { m_subsystemUpdate = updates, m_spawnMode = PlayerSpawnMode.Respawn };
        player.BeginLoadingWait();

        Assert.True(player.ShouldPollPeriodicState());
        Assert.False(player.ShouldPollPeriodicState());
        for (int frame = 1; frame < 2 * framesPerSecond; frame++) {
            updates.Update(1f / framesPerSecond);
        }
        Assert.False(player.IsTimeReadyToSpawn);

        updates.Update(1f / framesPerSecond);

        Assert.True(player.IsTimeReadyToSpawn);
        Assert.True(player.ShouldPollPeriodicState());
        Assert.False(player.ShouldPollPeriodicState());
        Assert.Equal(0d, time.GameTime);
        player.BeginLoadingWait();
        Assert.False(player.IsTimeReadyToSpawn);
    }

    [Fact]
    public void ManualStepsUseTheirDurationForLoadingAndDeathDelay() {
        SubsystemUpdate updates = new() { m_subsystemTime = new SubsystemTime() };
        PlayerData player = new() { m_subsystemUpdate = updates, m_spawnMode = PlayerSpawnMode.Respawn };
        player.BeginLoadingWait();

        Assert.False(player.HasDeathWaitReached);
        typeof(PlayerData).GetField("m_playerDeathTime", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(player, updates.ElapsedUpdateTime);

        for (int tick = 0; tick < 29; tick++) {
            updates.UpdateFixedStep(0.05f);
        }
        Assert.False(player.HasDeathWaitReached);
        Assert.False(player.IsTimeReadyToSpawn);

        updates.UpdateFixedStep(0.05f);
        Assert.True(player.HasDeathWaitReached);
        Assert.False(player.IsTimeReadyToSpawn);

        for (int tick = 0; tick < 9; tick++) {
            updates.UpdateFixedStep(0.05f);
        }
        Assert.False(player.IsTimeReadyToSpawn);

        updates.UpdateFixedStep(0.05f);
        Assert.True(player.IsTimeReadyToSpawn);
    }
}
