using System.Reflection;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PlayerDataTimingTest {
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
        PlayerData player = new() { m_subsystemUpdate = updates, m_spawnMode = PlayerData.SpawnMode.Respawn };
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
        PlayerData player = new() { m_subsystemUpdate = updates, m_spawnMode = PlayerData.SpawnMode.Respawn };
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