using Engine;
using Game;
using Xunit;
using SearchStatus = Game.PathfindingResult.SearchStatus;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class PathfindingWorkerTest {
    static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(8);
    static readonly Vector3 s_firstStart = new(5.5f, 16f, 8.5f);
    static readonly Vector3 s_clearStart = new(9.5f, 16f, 8.5f);
    static readonly Vector3 s_end = new(11.5f, 16f, 8.5f);

    [Fact]
    public async Task WorkerPublishesRequestErrorAndContinuesWithTheNextRequest() {
        InvalidOperationException failure = new("寻路方块探针出错。");
        using TerrainFixture fixture = new(new ProbeBlock(() => throw failure));
        PathfindingResult failed = new();
        PathfindingResult following = new();
        Queue(fixture.Pathfinding, s_firstStart, failed);
        Queue(fixture.Pathfinding, s_clearStart, following);

        await WaitForCompletion(failed);
        Assert.Equal(SearchStatus.Failed, failed.Status);
        Assert.Same(failure, failed.Error);
        Assert.Empty(failed.Path);
        Assert.False(failed.IsInProgress);

        await WaitForCompletion(following);
        Assert.Equal(SearchStatus.Succeeded, following.Status);
        Assert.Equal(s_end, following.Path[0]);
        Assert.True(following.PathCost > 0f);
        Assert.True(following.PositionsChecked > 0);
    }

    [Fact]
    public async Task StoppingTheWorkerFinishesQueuedAndActiveRequestsAndRejectsLaterSubmissions() {
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        using TerrainFixture fixture = new(new ProbeBlock(() => {
            entered.TrySetResult();
            if (!release.Wait(s_timeout)) {
                throw new TimeoutException("寻路方块探针等待超时。");
            }
        }));
        PathfindingResult active = new();
        PathfindingResult[] queued = Enumerable.Range(0, 10).Select(_ => new PathfindingResult()).ToArray();
        PathfindingResult declined = new();
        Task shutdown = Task.CompletedTask;
        Queue(fixture.Pathfinding, s_firstStart, active);

        try {
            await entered.Task.WaitAsync(s_timeout);
            foreach (PathfindingResult pending in queued) {
                Queue(fixture.Pathfinding, s_clearStart, pending);
                Assert.True(pending.IsInProgress);
            }
            Queue(fixture.Pathfinding, s_clearStart, declined);
            Assert.Equal(SearchStatus.Declined, declined.Status);

            shutdown = Task.Run(fixture.Pathfinding.StopWorker);
            await WaitForCompletion(queued[^1]);
            Assert.All(queued, result => Assert.Equal(SearchStatus.Cancelled, result.Status));
            Assert.False(shutdown.IsCompleted);
            Queue(fixture.Pathfinding, s_clearStart, declined);
            Assert.Equal(SearchStatus.Declined, declined.Status);
        }
        finally {
            release.Set();
            await shutdown.WaitAsync(s_timeout);
        }

        Assert.Equal(SearchStatus.Cancelled, active.Status);
        Assert.Empty(active.Path);
        Assert.Null(active.Error);

        using TerrainFixture nextWorld = new(new ProbeBlock(() => { }));
        Queue(nextWorld.Pathfinding, s_clearStart, active);
        await WaitForCompletion(active);
        Assert.Equal(SearchStatus.Succeeded, active.Status);
        Assert.Equal(s_end, active.Path[0]);
    }

    static void Queue(SubsystemPathfinding subsystem, Vector3 start, PathfindingResult result) =>
        subsystem.QueuePathSearch(start, s_end, 0f, new Vector3(0.5f, 1f, 0.5f), false, 32, result);

    static async Task WaitForCompletion(PathfindingResult result) {
        using CancellationTokenSource timeout = new(s_timeout);
        while (!result.IsCompleted) {
            await Task.Delay(10, timeout.Token);
        }
    }

    sealed class ProbeBlock(Action probe) : CubeBlock {
        public override bool ShouldAvoid(long value) {
            probe();
            return false;
        }
    }

    sealed class NonCollidableAirBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }

    sealed class TerrainFixture : IDisposable {
        readonly BlockRegistryFixture m_registry;
        readonly Terrain m_terrain = new();
        readonly BlockRegistryFixture.TestProject m_project;

        public TerrainFixture(Block probe) {
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, new NonCollidableAirBlock()), (1, new CubeBlock()), (2, probe));
            m_terrain.AllocateColumn(0, 0);
            for (int x = 5; x <= 11; x++) {
                m_terrain.SetCellValueFast(x, 15, 8, Terrain.MakeBlockValue(1));
            }
            m_terrain.SetCellValueFast(6, 16, 8, Terrain.MakeBlockValue(2));

            m_project = new BlockRegistryFixture.TestProject(BlockRegistry.Current);
            m_project.RegisterSubsystem(Pathfinding);
            SubsystemTerrain terrain = new() { Terrain = m_terrain };
            m_project.RegisterSubsystem(terrain);
            terrain.BindDependencies();
            Pathfinding.Load(null);
        }

        public SubsystemPathfinding Pathfinding { get; } = new();

        public void Dispose() {
            m_project.Dispose();
            m_registry.Dispose();
        }
    }
}
