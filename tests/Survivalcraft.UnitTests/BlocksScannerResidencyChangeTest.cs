using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class BlocksScannerResidencyChangeTest {
    const int PollableBlock = 1;
    const int PassiveBlock = 2;

    [Fact]
    public void AReplacementWithinTheResidentWindowIsScannedFromTheNextHeight() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(-1, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1u << 4;
        column.SetCellValueFast(0, 65, 0, PollableBlock);
        column.SetCellValueFast(0, 67, 0, PollableBlock);
        column.SetCellValueFast(0, 80, 0, PollableBlock);
        VoxelValue replacementValue = new(PollableBlock, 11, 1 << 17);
        VoxelChunk replacement = new(new Point3(-1, 4, 0));
        replacement.SetCell(0, 0, 0, new VoxelValue(PollableBlock));
        replacement.SetCell(0, 2, 0, replacementValue);
        List<(Point3 Cell, long Value)> polls = [];
        PollRecorder recorder = new((cell, value) => {
            polls.Add((cell, value));
            if (cell.Y == 65) {
                Assert.False(column.SectionMutationLock.IsHeldByCurrentThread);
                lock (column.SectionMutationLock) {
                    column.SetGeneratedSection(4, replacement);
                }
            }
        });
        SubsystemBlocksScanner scanner = CreateScanner(terrain, recorder, column);

        scanner.Update(0);

        Assert.Equal([(new Point3(-16, 65, 0), (long)PollableBlock), (new Point3(-16, 66, 0), (long)replacementValue.Packed)], polls);
        Assert.Equal(1, scanner.m_pollZ);
    }

    [Fact]
    public void ACallbackCanRetireItsSectionWithoutChangingTheNextShaftBudgetOrPollPass() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = (1u << 4) | (1u << 6) | (1u << 10);
        column.SetGeneratedSection(6, new VoxelChunk(new Point3(0, 6, 0), new VoxelValue(PassiveBlock)));
        column.SetCellValueFast(15, 65, 14, PollableBlock);
        column.SetCellValueFast(15, 66, 14, PollableBlock);
        column.SetCellValueFast(15, 66, 15, PollableBlock);
        column.SetCellValueFast(15, 161, 14, PollableBlock);
        column.SetCellValueFast(15, 162, 15, PollableBlock);
        List<Point3> polls = [];
        List<TerrainColumn> completed = [];
        PollRecorder recorder = new((cell, _) => {
            polls.Add(cell);
            if (cell.Y == 65) {
                lock (column.SectionMutationLock) {
                    column.ResidentSectionMask &= ~(1u << 4);
                }
            }
        });
        SubsystemBlocksScanner scanner = CreateScanner(terrain, recorder, column);
        scanner.m_pollPass = 7;
        scanner.m_pollX = 15;
        scanner.m_pollZ = 14;
        scanner.ScanningChunkCompleted = completed.Add;

        scanner.Update(0);

        Assert.Equal([new Point3(15, 65, 14), new Point3(15, 161, 14)], polls);
        Assert.Equal(15, scanner.m_pollX);
        Assert.Equal(15, scanner.m_pollZ);
        Assert.Empty(completed);
        Assert.Equal(7, scanner.m_pollPass);

        scanner.m_pollShaftsCount = 1;
        scanner.Update(0);

        Assert.Equal([new Point3(15, 65, 14), new Point3(15, 161, 14), new Point3(15, 162, 15)], polls);
        Assert.Same(column, Assert.Single(completed));
        Assert.Equal(8, scanner.m_pollPass);
        Assert.Equal(0, scanner.m_pollX);
        Assert.Equal(0, scanner.m_pollZ);
    }

    static SubsystemBlocksScanner CreateScanner(Terrain terrain, PollRecorder recorder, TerrainColumn column) => new() {
        m_subsystemTerrain = new SubsystemTerrain { Terrain = terrain },
        m_pollableBehaviorsByContents = [[], [recorder], []],
        m_pollChunkCoordinates = column.Coords,
        m_pollShaftsCount = 1
    };

    sealed class PollRecorder(Action<Point3, long> record) : SubsystemPollableBlockBehavior {
        public override void OnPoll(long value, int x, int y, int z, int pollPass) => record(new Point3(x, y, z), value);
    }
}