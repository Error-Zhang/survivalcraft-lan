using System.Runtime.CompilerServices;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainUpdateWorkerTest {
    static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(8);

    [Fact]
    public async Task StartingAndStoppingLeaveAnOwnedUpdateTokenWithItsOwner() {
        using Terrain terrain = new();
        using ProbeUpdater updater = CreateUpdater(terrain);
        Assert.True(updater.UpdateEvent.WaitOne(0));
        try {
            updater.StartUpdateThread();
            await updater.Entered.Task.WaitAsync(s_timeout);

            await Task.Run(updater.StopUpdateThread).WaitAsync(s_timeout);

            Assert.False(updater.Updated.Task.IsCompleted);
            Assert.False(updater.UpdateEvent.WaitOne(0));
        }
        finally {
            updater.UpdateEvent.Set();
        }

        updater.StartUpdateThread();
        await updater.Updated.Task.WaitAsync(s_timeout);
        updater.StopWorker();
        Assert.True(updater.UpdateEvent.WaitOne(0));
        updater.UpdateEvent.Set();
        updater.Dispose();
        updater.UnpauseUpdateThread();
    }

    [Fact]
    public async Task StopWaitsForAnActiveTerrainStepToGiveBackTheToken() {
        using Terrain terrain = new();
        using ProbeUpdater updater = CreateUpdater(terrain);
        using ManualResetEventSlim releaseStep = new();
        TaskCompletionSource stopEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        updater.AfterUpdate = () => Assert.True(releaseStep.Wait(s_timeout));
        Task stopped = Task.CompletedTask;
        try {
            updater.StartUpdateThread();
            await updater.Updated.Task.WaitAsync(s_timeout);
            stopped = Task.Run(() => {
                stopEntered.SetResult();
                updater.StopWorker();
            });
            await stopEntered.Task.WaitAsync(s_timeout);
            Assert.False(stopped.IsCompleted);
        }
        finally {
            releaseStep.Set();
            await stopped.WaitAsync(s_timeout);
        }

        Assert.True(updater.UpdateEvent.WaitOne(0));
        updater.UpdateEvent.Set();
    }

    static ProbeUpdater CreateUpdater(Terrain terrain) {
        BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        return new ProbeUpdater(new SubsystemTerrain { m_project = project, Terrain = terrain });
    }

    sealed class ProbeUpdater(SubsystemTerrain terrain) : TerrainUpdater(terrain) {
        public readonly TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Updated = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Action AfterUpdate;

        public override void ThreadUpdateFunction() {
            Entered.TrySetResult();
            base.ThreadUpdateFunction();
        }

        public override bool SynchronousUpdateFunction() {
            Updated.TrySetResult();
            AfterUpdate?.Invoke();
            return true;
        }
    }
}
