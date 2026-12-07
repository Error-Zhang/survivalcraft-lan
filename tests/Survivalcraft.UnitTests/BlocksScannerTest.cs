#nullable enable

using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class BlocksScannerTest {
    const int PollableBlockId = 1;

    [Fact]
    public void PollChecksOnlyResidentSectionsRegardlessOfCachedSurfaceAndColumnState() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = (1u << 1) | (1u << 4) | (1u << 5);
        column.SetTopHeightFast(1, 2, 30);
        long lower = Terrain.MakeBlockValue(PollableBlockId, 11, 1 << 17);
        long upper = Terrain.MakeBlockValue(PollableBlockId, 14, (1 << 17) | 7);
        column.SetCellValueFast(1, 31, 2, lower);
        column.SetCellValueFast(1, 32, 2, PollableBlockId);
        column.SetCellValueFast(1, 64, 2, upper);
        SubsystemBlocksScanner scanner = CreateScanner(terrain, out PollRecorder recorder);
        scanner.m_pollShaftsCount = 1;
        scanner.m_pollX = 1;
        scanner.m_pollZ = 2;
        scanner.m_pollPass = 7;
        recorder.OnPollRecorded = () => {
            recorder.LockWasHeld |= column.SectionMutationLock.IsHeldByCurrentThread;
        };

        scanner.Update(0);

        Assert.Equal([(new Point3(1, 31, 2), lower, 7), (new Point3(1, 64, 2), upper, 7)], recorder.Polls);
        Assert.False(recorder.LockWasHeld);
        Assert.Equal(1, scanner.m_pollX);
        Assert.Equal(3, scanner.m_pollZ);
        Assert.Equal(7, scanner.m_pollPass);
    }

    [Fact]
    public void SkippingAnUngeneratedColumnResetsCursorAndPreservesCompletionCadence() {
        using Terrain terrain = new();
        TerrainColumn skipped = terrain.AllocateColumn(0, 0);
        TerrainColumn next = terrain.AllocateColumn(1, 0);
        skipped.SetCellValueFast(5, 0, 3, PollableBlockId);
        next.State = TerrainColumnState.Valid;
        next.SetCellValueFast(0, 0, 0, PollableBlockId);
        SubsystemBlocksScanner scanner = CreateScanner(terrain, out PollRecorder recorder);
        scanner.m_pollShaftsCount = TerrainColumn.Size * TerrainColumn.Size + 1;
        scanner.m_pollX = 5;
        scanner.m_pollZ = 3;
        List<TerrainColumn> completed = [];
        scanner.ScanningChunkCompleted = completed.Add;

        scanner.Update(0);

        Assert.Same(skipped, Assert.Single(completed));
        Assert.Equal((new Point3(TerrainColumn.Size, 0, 0), (long)PollableBlockId, 0), Assert.Single(recorder.Polls));
        Assert.Equal(next.Coords, scanner.m_pollChunkCoordinates);
        Assert.Equal(0, scanner.m_pollX);
        Assert.Equal(1, scanner.m_pollZ);
    }

    [Fact]
    public void EvictedCursorRestartsInTheReplacementColumn() {
        using Terrain terrain = new();
        TerrainColumn evicted = terrain.AllocateColumn(0, 0);
        TerrainColumn next = terrain.AllocateColumn(1, 0);
        terrain.FreeColumn(evicted);
        next.State = TerrainColumnState.Valid;
        next.SetCellValueFast(0, 0, 0, PollableBlockId);
        SubsystemBlocksScanner scanner = CreateScanner(terrain, out PollRecorder recorder);
        scanner.m_pollShaftsCount = 1;
        scanner.m_pollX = 5;
        scanner.m_pollZ = 3;

        scanner.Update(0);

        Assert.Equal((new Point3(TerrainColumn.Size, 0, 0), (long)PollableBlockId, 0), Assert.Single(recorder.Polls));
        Assert.Equal(next.Coords, scanner.m_pollChunkCoordinates);
        Assert.Equal(0, scanner.m_pollX);
        Assert.Equal(1, scanner.m_pollZ);
    }

    [Fact]
    public void FinishingLastShaftCompletesColumnAndAdvancesPollPass() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.State = TerrainColumnState.Valid;
        column.SetCellValueFast(TerrainColumn.SizeMinusOne, 0, TerrainColumn.SizeMinusOne, PollableBlockId);
        SubsystemBlocksScanner scanner = CreateScanner(terrain, out PollRecorder recorder);
        scanner.m_pollShaftsCount = 1;
        scanner.m_pollX = TerrainColumn.SizeMinusOne;
        scanner.m_pollZ = TerrainColumn.SizeMinusOne;
        scanner.m_pollPass = 7;
        List<TerrainColumn> completed = [];
        scanner.ScanningChunkCompleted = completed.Add;

        scanner.Update(0);

        Assert.Same(column, Assert.Single(completed));
        Assert.Equal(7, Assert.Single(recorder.Polls).Pass);
        Assert.Equal(8, scanner.m_pollPass);
        Assert.Equal(0, scanner.m_pollX);
        Assert.Equal(0, scanner.m_pollZ);
    }

    static SubsystemBlocksScanner CreateScanner(Terrain terrain, out PollRecorder recorder) {
        recorder = new PollRecorder();
        return new SubsystemBlocksScanner {
            m_subsystemTerrain = new SubsystemTerrain { Terrain = terrain },
            m_pollableBehaviorsByContents = [[], [recorder]]
        };
    }

    sealed class PollRecorder : SubsystemPollableBlockBehavior {
        public List<(Point3 Cell, long Value, int Pass)> Polls { get; } = [];
        public Action? OnPollRecorded { get; set; }
        public bool LockWasHeld { get; set; }

        public override void OnPoll(long value, int x, int y, int z, int pollPass) {
            Polls.Add((new Point3(x, y, z), value, pollPass));
            OnPollRecorded?.Invoke();
        }
    }
}
