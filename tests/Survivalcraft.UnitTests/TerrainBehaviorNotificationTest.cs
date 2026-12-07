using System.Runtime.CompilerServices;
using Engine;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TerrainBehaviorNotificationTest {
    [Fact]
    public void NeighborChangesDuringADispatchWaitForTheNextBatch() {
        using Terrain world = new();
        world.AllocateColumn(0, 0);
        Point3 first = new(2, 20, 2);
        Point3 next = new(8, 20, 8);
        Point3 deferred = new(12, 20, 12);
        List<Point3> observed = [];
        SubsystemTerrain terrain = new() { Terrain = world };
        NeighborBehavior recorder = new(source => {
            observed.Add(source);
            if (source == first) {
                terrain.ChangeCell(deferred.X, deferred.Y, deferred.Z, 1, true, null, fromNetwork: true);
                terrain.ProcessModifiedCells();
            }
        });
        terrain.m_subsystemBlockBehaviors = new SubsystemBlockBehaviors {
            m_blockBehaviorsByContents = [[], [new ThrowingBehavior(), recorder]]
        };
        Project project = new();
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(terrain.m_subsystemBlockBehaviors);
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        terrain.m_project = project;
        using TerrainUpdater updater = new(terrain);
        terrain.TerrainUpdater = updater;
        terrain.ChangeCell(first.X, first.Y, first.Z, 1, true, null, fromNetwork: true);
        terrain.ChangeCell(next.X, next.Y, next.Z, 1, true, null, fromNetwork: true);
        terrain.ChangeCell(first.X, first.Y, first.Z, Terrain.MakeBlockValue(1, 0, 2), true, null, fromNetwork: true);

        terrain.ProcessModifiedCells();
        Assert.Equal([first, next], observed);

        terrain.ProcessModifiedCells();
        Assert.Equal([first, next, deferred], observed);
    }

    [Fact]
    public void FailedCallbacksDoNotPreventOtherSectionNotifications() {
        using Terrain model = new();
        RecordingBehavior recording = new();
        ThrowingBehavior throwing = new();
        SubsystemBlockBehaviors behaviors = new() {
            m_blockBehaviors = [throwing, recording],
            m_blockBehaviorsByContents = [[], [throwing, recording]]
        };
        Project project = new();
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(behaviors);
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        SubsystemTerrain terrain = new() { m_project = project, Terrain = model };
        TerrainUpdater updater = new(terrain);
        try {
            int initializedEvents = 0;
            updater.ChunkInitialized += _ => throw new InvalidOperationException("initialization failed");
            updater.ChunkInitialized += _ => initializedEvents++;
            TerrainColumn column = model.AllocateColumn(-1, 2);
            column.UsesLocalSectionStreaming = true;
            column.ResidentSectionMask = 0b10;
            column.RestoredSectionMask = 0b10;
            column.SetCellValueFast(3, 16, 4, 1);
            column.SetCellValueFast(3, 17, 4, 1);

            updater.NotifyBlockBehaviors(column);
            updater.NotifyBlockBehaviors(column);

            Assert.Equal(1, initializedEvents);
            Assert.Equal(1, recording.Initialized);
            Assert.Equal([(new Point3(-13, 16, 36), true), (new Point3(-13, 17, 36), true)], recording.Generated);
            Assert.Equal(0b10u, column.NotifiedSectionMask);
        }
        finally {
            updater.Dispose();
        }
    }

    private sealed class ThrowingBehavior : SubsystemBlockBehavior {
        public override void OnChunkInitialized(TerrainColumn column) => throw new InvalidOperationException("column failed");
        public override void OnBlockGenerated(long value, int x, int y, int z, bool isLoaded) => throw new InvalidOperationException("block failed");
        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) =>
            throw new InvalidOperationException("neighbor failed");
    }

    private sealed class NeighborBehavior(Action<Point3> observe) : SubsystemBlockBehavior {
        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) =>
            observe(new Point3(neighborX, neighborY, neighborZ));
    }

    private sealed class RecordingBehavior : SubsystemBlockBehavior {
        public int Initialized { get; private set; }
        public List<(Point3 Position, bool Restored)> Generated { get; } = [];

        public override void OnChunkInitialized(TerrainColumn column) => Initialized++;
        public override void OnBlockGenerated(long value, int x, int y, int z, bool isLoaded) => Generated.Add((new Point3(x, y, z), isLoaded));
    }
}
