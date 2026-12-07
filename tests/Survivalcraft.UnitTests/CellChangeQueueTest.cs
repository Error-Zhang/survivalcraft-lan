using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class CellChangeQueueTest {
    [Fact]
    public void RetainsUnloadedChangesAndRechecksPackedDataOnRestore() {
        using Fixture fixture = new();
        Point3 matches = new(1, 18, 2);
        Point3 changed = new(2, 18, 2);
        Point3 waitingOnAir = new(3, 18, 2);
        long original = Terrain.MakeBlockValue(1, 4, 7);
        long replacement = Terrain.MakeBlockValue(1, 0, 21);
        fixture.Column.SetCellValueFast(matches, original);
        fixture.Column.SetCellValueFast(changed, original);
        fixture.Enqueue(matches, replacement);
        fixture.Enqueue(changed, replacement);
        fixture.Enqueue(waitingOnAir, replacement);
        fixture.Column.ResidentSectionMask = 0;
        fixture.Column.ClearGeneratedSection(1);

        fixture.Queue.ApplyCellChanges();

        Assert.Equal(3, fixture.Queue.PendingCount);
        Assert.Null(fixture.Column.GetStoredVoxelChunk(1));
        fixture.Column.SetCellValueFast(matches, Terrain.ReplaceLight(original, 15));
        long edit = Terrain.ReplaceData(original, 13);
        fixture.Column.SetCellValueFast(changed, edit);
        fixture.Column.ResidentSectionMask = 1u << 1;

        fixture.Queue.ApplyCellChanges();

        Assert.Equal(0, fixture.Queue.PendingCount);
        Assert.Equal(replacement, fixture.Column.GetCellValueFast(matches));
        Assert.Equal(edit, fixture.Column.GetCellValueFast(changed));
        Assert.Equal(replacement, fixture.Column.GetCellValueFast(waitingOnAir));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnloadBetweenReadAndEditKeepsTheKnownRequest(bool immediate) {
        using Fixture fixture = new();
        Point3 target = new(0, 18, 0);
        Point3 unknown = new(1, 18, 0);
        fixture.Terrain.BeforeEdit = () => fixture.Column.ResidentSectionMask = 0;
        fixture.Queue.QueueCellChange(target.X, target.Y, target.Z, 1, immediate);
        if (!immediate) {
            fixture.Queue.ApplyCellChanges();
        }
        fixture.Enqueue(unknown, 1);
        Assert.Equal(1, fixture.Queue.PendingCount);
        Assert.Equal(0, fixture.Column.GetCellValueFast(target));

        fixture.Terrain.BeforeEdit = null;
        fixture.Column.ResidentSectionMask = 1u << 1;
        fixture.Queue.ApplyCellChanges();

        Assert.Equal(0, fixture.Queue.PendingCount);
        Assert.Equal(1, fixture.Column.GetCellValueFast(target));
        Assert.Equal(0, fixture.Column.GetCellValueFast(unknown));
    }

    [Fact]
    public void CallbackCanAddAndReplaceWorkForTheNextBatch() {
        using Fixture fixture = new();
        Point3 first = new(0, 32, 0);
        Point3 replaced = new(1, 32, 0);
        Point3 added = new(2, 32, 0);
        long supersedingValue = Terrain.MakeBlockValue(1, 0, 12);
        fixture.Enqueue(first, 1);
        fixture.Enqueue(replaced, 1);
        fixture.Terrain.Applied = cell => {
            if (cell == first) {
                fixture.Enqueue(added, 1);
                fixture.Enqueue(replaced, supersedingValue);
                fixture.Queue.ApplyCellChanges();
            }
        };

        fixture.Queue.ApplyCellChanges();

        Assert.Equal(2, fixture.Queue.PendingCount);
        Assert.Equal(1, fixture.Column.GetCellValueFast(first));
        Assert.Equal(0, fixture.Column.GetCellValueFast(replaced));
        Assert.Equal(0, fixture.Column.GetCellValueFast(added));

        fixture.Queue.ApplyCellChanges();

        Assert.Equal(0, fixture.Queue.PendingCount);
        Assert.Equal(supersedingValue, fixture.Column.GetCellValueFast(replaced));
        Assert.Equal(1, fixture.Column.GetCellValueFast(added));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ImmediateWorkFromCallbacksWaitsUntilTheNextBatch(bool startImmediately) {
        using Fixture fixture = new();
        Point3 first = new(0, 18, 0);
        Point3 next = new(1, 18, 0);
        fixture.Terrain.Applied = cell => {
            if (cell == first) {
                fixture.Queue.QueueCellChange(next.X, next.Y, next.Z, 1, applyImmediately: true);
            }
        };
        fixture.Queue.QueueCellChange(first.X, first.Y, first.Z, 1, applyImmediately: startImmediately);
        if (!startImmediately) {
            fixture.Queue.ApplyCellChanges();
        }

        Assert.Equal(1, fixture.Column.GetCellValueFast(first));
        Assert.Equal(0, fixture.Column.GetCellValueFast(next));
        Assert.Equal(1, fixture.Queue.PendingCount);

        fixture.Queue.ApplyCellChanges();

        Assert.Equal(1, fixture.Column.GetCellValueFast(next));
        Assert.Equal(0, fixture.Queue.PendingCount);
    }

    [Fact]
    public void ThresholdFlushKeepsTheNextBatchWithinItsBudget() {
        using Fixture fixture = new();
        const int batchSize = 10_000;
        Point3 first = new(0, 0, 0);
        int applied = 0;
        fixture.Terrain.Applied = cell => {
            applied++;
            if (cell == first) {
                for (int i = batchSize; i <= batchSize * 2; i++) {
                    fixture.Enqueue(Cell(i), 1);
                }
            }
        };
        for (int i = 0; i < batchSize; i++) {
            fixture.Enqueue(Cell(i), 1);
        }
        Assert.Equal(batchSize, applied);
        Assert.Equal(batchSize + 1, fixture.Queue.PendingCount);

        fixture.Queue.ApplyCellChanges();
        Assert.Equal(batchSize * 2, applied);
        Assert.Equal(1, fixture.Queue.PendingCount);

        fixture.Queue.ApplyCellChanges();
        Assert.Equal(batchSize * 2 + 1, applied);
        Assert.Equal(0, fixture.Queue.PendingCount);
    }

    static Point3 Cell(int index) => new(index & 15, index >> 8, (index >> 4) & 15);

    sealed class Fixture : IDisposable {
        readonly Terrain m_world = new();
        readonly TerrainUpdater m_updater;

        public Fixture() {
            Project project = new();
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            SubsystemBlockBehaviors behaviors = new() { m_blockBehaviorsByContents = [[], []] };
            project.RegisterSubsystem(behaviors);
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Terrain = new() { m_project = project, Terrain = m_world, m_subsystemBlockBehaviors = behaviors };
            m_updater = new TerrainUpdater(Terrain);
            Terrain.TerrainUpdater = m_updater;
            Queue = new() { m_subsystemTerrain = Terrain };
            Column = m_world.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = (1u << TerrainColumn.SlicesCount) - 1;
        }

        public ObservedTerrain Terrain { get; }
        public TerrainColumn Column { get; }
        public SubsystemCellChangeQueue Queue { get; }

        public void Enqueue(Point3 cell, long value) => Queue.QueueCellChange(cell.X, cell.Y, cell.Z, value);

        public void Dispose() {
            m_updater.Dispose();
            m_world.Dispose();
        }
    }

    sealed class ObservedTerrain : SubsystemTerrain {
        public Action<Point3> Applied { get; set; }
        public Action BeforeEdit { get; set; }

        public override bool TryChangeCell(Point3 position, long value, bool updateModificationCounter = true, MovingBlock movingBlock = null,
            bool fromNetwork = false, long? expectedValue = null) {
            BeforeEdit?.Invoke();
            return base.TryChangeCell(position, value, updateModificationCounter, movingBlock, fromNetwork, expectedValue);
        }

        public override void ChangeCellToBehavior(int x, int y, int z, long oldValue, long newValue, MovingBlock movingBlock) =>
            Applied?.Invoke(new Point3(x, y, z));
    }
}
