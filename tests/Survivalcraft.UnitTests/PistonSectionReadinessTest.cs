using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class PistonSectionReadinessTest {
    private const int PistonId = 301;
    private const int HeadId = 302;
    private const int StoneId = 303;
    private static readonly Point3 s_baseCell = new(3, 15, 3);
    private static readonly Point3 s_headCell = new(3, 16, 3);

    [Fact]
    public void QueuedPistonWaitsForBaseAndDirectionalSectionWithoutRequiringNeighborColumns() {
        using Fixture fixture = new();
        fixture.Pistons.AdjustPiston(s_baseCell, 1);
        fixture.Pistons.ProcessQueuedActions();

        Assert.Equal(1, fixture.Pistons.QueuedActionCountForTesting);
        Assert.Empty(fixture.MovingBlocks.MovingBlockSetEnumerable);

        fixture.Column.ResidentSectionMask = 1;
        fixture.Terrain.SetCellValueFast(s_baseCell.X, s_baseCell.Y, s_baseCell.Z, fixture.BaseValue);
        fixture.Pistons.ProcessQueuedActions();

        Assert.Equal(1, fixture.Pistons.QueuedActionCountForTesting);
        Assert.Empty(fixture.MovingBlocks.MovingBlockSetEnumerable);
        Assert.Equal(fixture.BaseValue, fixture.Terrain.GetCellValue(s_baseCell));
        Assert.Equal(TerrainColumnState.NotLoaded, fixture.Column.State);

        fixture.Column.ResidentSectionMask = 3;
        fixture.Pistons.ProcessQueuedActions();

        IMovingBlockSet moving = Assert.Single(fixture.MovingBlocks.MovingBlockSetEnumerable);
        Assert.Equal(s_baseCell, Assert.IsType<Point3>(moving.Tag));
        Assert.Equal(HeadId, Terrain.ExtractContents(Assert.Single(moving.Blocks).Value));
        Assert.True(PistonBlock.GetIsExtended(Terrain.ExtractData(fixture.Terrain.GetCellValue(s_baseCell))));
    }

    [Fact]
    public void StoppedPistonRetainsItsMovingBlocksUntilTheDestinationCanBeWritten() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 3;
        fixture.Terrain.SetCellValueFast(s_baseCell.X, s_baseCell.Y, s_baseCell.Z, fixture.BaseValue);
        fixture.Pistons.AdjustPiston(s_baseCell, 1);
        fixture.Pistons.ProcessQueuedActions();
        SubsystemMovingBlocks.MovingBlockSet moving = Assert.Single(fixture.MovingBlocks.ActiveMovingBlockSets);
        moving.Position = moving.TargetPosition;
        fixture.Pistons.MovingBlocksStopped(moving);

        fixture.Column.ResidentSectionMask = 1;
        fixture.Pistons.ProcessQueuedActions();

        Assert.Same(moving, Assert.Single(fixture.MovingBlocks.ActiveMovingBlockSets));
        Assert.True(fixture.Pistons.GetQueuedActionForTesting(s_baseCell).Stop);
        Assert.Equal(0, fixture.Terrain.GetCellContents(s_headCell));

        fixture.Column.ResidentSectionMask = 3;
        fixture.Pistons.ProcessQueuedActions();

        Assert.Empty(fixture.MovingBlocks.ActiveMovingBlockSets);
        Assert.Equal(HeadId, fixture.Terrain.GetCellContents(s_headCell));
    }

    [Fact]
    public void RetractingAcrossASectionBoundaryPersistsTheVacatedCell() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 3;
        Point3 piston = s_baseCell - Point3.UnitY;
        int face = CellFace.Point3ToFace(Point3.UnitY);
        int data = PistonBlock.SetIsExtended(PistonBlock.SetMode(PistonBlock.SetFace(0, face), PistonMode.Pulling), true);
        fixture.Terrain.SetCellValueFast(piston.X, piston.Y, piston.Z, Terrain.MakeBlockValue(PistonId, 0, data));
        fixture.Terrain.SetCellValueFast(s_baseCell.X, s_baseCell.Y, s_baseCell.Z, Terrain.MakeBlockValue(HeadId, 0, PistonHeadBlock.SetFace(0, face)));
        fixture.Terrain.SetCellValueFast(s_headCell.X, s_headCell.Y, s_headCell.Z, Terrain.MakeBlockValue(StoneId));

        fixture.Pistons.AdjustPiston(piston, 0);
        fixture.Pistons.ProcessQueuedActions();

        Assert.Single(fixture.MovingBlocks.MovingBlockSetEnumerable);
        Assert.Equal(0, fixture.Terrain.GetCellContents(s_headCell));
        Assert.Contains(s_headCell, fixture.PersistedChanges);
    }

    [Fact]
    public void StopCallbacksCanQueueNewLengthsWithoutReenteringTheCurrentBatch() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 3;
        Point3 other = new(9, 15, 3);
        fixture.Terrain.SetCellValueFast(s_baseCell.X, s_baseCell.Y, s_baseCell.Z, fixture.BaseValue);
        fixture.Terrain.SetCellValueFast(other.X, other.Y, other.Z, fixture.BaseValue);
        fixture.Pistons.AdjustPiston(s_baseCell, 1);
        fixture.Pistons.ProcessQueuedActions();
        SubsystemMovingBlocks.MovingBlockSet moving = Assert.Single(fixture.MovingBlocks.ActiveMovingBlockSets);
        moving.Position = moving.TargetPosition;
        fixture.Pistons.MovingBlocksStopped(moving);
        fixture.Pistons.AdjustPiston(other, 0);
        fixture.TerrainSubsystem.CellDestroyed = cell => {
            if (cell == s_headCell) {
                fixture.Pistons.AdjustPiston(s_baseCell, 0);
                fixture.Pistons.AdjustPiston(other, 1);
                fixture.Pistons.ProcessQueuedActions();
            }
        };

        fixture.Pistons.ProcessQueuedActions();

        Assert.Empty(fixture.MovingBlocks.ActiveMovingBlockSets);
        Assert.Equal(0, fixture.Pistons.GetQueuedActionForTesting(s_baseCell).Move);
        Assert.Equal(1, fixture.Pistons.GetQueuedActionForTesting(other).Move);
        Assert.Equal(HeadId, fixture.Terrain.GetCellContents(s_headCell));

        fixture.Pistons.ProcessQueuedActions();

        Assert.Equal(other, Assert.Single(fixture.MovingBlocks.ActiveMovingBlockSets).Tag);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovedBaseWaitsToCleanItsUnloadedHeadUnlessReattached(bool replaceBase) {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 1;
        fixture.Pistons.OnBlockRemoved(fixture.BaseValue, 0, s_baseCell.X, s_baseCell.Y, s_baseCell.Z);
        fixture.Pistons.ProcessQueuedActions();

        int face = CellFace.Point3ToFace(Point3.UnitY);
        long head = Terrain.MakeBlockValue(HeadId, 0, PistonHeadBlock.SetFace(0, face));
        fixture.Terrain.SetCellValueFast(s_headCell.X, s_headCell.Y, s_headCell.Z, head);
        if (replaceBase) {
            fixture.Terrain.SetCellValueFast(s_baseCell.X, s_baseCell.Y, s_baseCell.Z, fixture.BaseValue);
        }
        fixture.Column.ResidentSectionMask = 3;

        fixture.Pistons.ProcessQueuedActions();

        Assert.Equal(replaceBase ? HeadId : BuiltInBlocks.Air, fixture.Terrain.GetCellContents(s_headCell));
    }

    private sealed class Fixture : IDisposable {
        private readonly TerrainUpdater m_updater;

        public Fixture() {
            BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
            BlockRegistrySnapshot registry = new(
                empty.Blocks.SetItem(0, new TestAirBlock()).SetItem(StoneId, new CubeBlock()), empty.FluidBlocks,
                FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
                FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
                new BuiltInBlocks.Indices(new MaterialIds { ["piston"] = PistonId, ["piston_head"] = HeadId }));
            BlockRegistryFixture.TestProject project = new(registry);
            SubsystemAnimatedTextures textures = (SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures));
            textures.m_subsystemBlocksTexture = new SubsystemBlocksTexture {
                BlocksTexture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D))
            };
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem(textures);

            TestTerrain terrainSubsystem = TerrainSubsystem = new() { m_project = project, Terrain = Terrain };
            PersistedChanges = terrainSubsystem.PersistedChanges;
            m_updater = new TerrainUpdater(terrainSubsystem);
            terrainSubsystem.TerrainUpdater = m_updater;
            MovingBlocks = new SubsystemMovingBlocks { m_subsystemTerrain = terrainSubsystem, m_subsystemAnimatedTextures = textures };
            Pistons = new SubsystemPistonBlockBehavior {
                m_project = project,
                m_subsystemTerrain = terrainSubsystem,
                m_subsystemMovingBlocks = MovingBlocks,
                m_subsystemAudio = new SilentAudio()
            };
            Column = Terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
        }

        public Terrain Terrain { get; } = new();
        public TestTerrain TerrainSubsystem { get; }
        public TerrainColumn Column { get; }
        public SubsystemMovingBlocks MovingBlocks { get; }
        public SubsystemPistonBlockBehavior Pistons { get; }
        public IReadOnlySet<Point3> PersistedChanges { get; }
        public long BaseValue { get; } = Terrain.MakeBlockValue(PistonId, 0, PistonBlock.SetFace(0, CellFace.Point3ToFace(Point3.UnitY)));

        public void Dispose() {
            m_updater.Dispose();
            Terrain.Dispose();
        }
    }

    private sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }

    private sealed class SilentAudio : SubsystemAudio {
        public override void PlaySound(string name, float volume, float pitch, Vector3 position, float minDistance, bool autoDelay) { }
    }

    private sealed class TestAirBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }

    private sealed class TestTerrain : SubsystemTerrain {
        public HashSet<Point3> PersistedChanges { get; } = [];
        public Action<Point3> CellDestroyed { get; set; }

        public override void ChangeCell(int x, int y, int z, long value, bool updateModificationCounter, MovingBlock movingBlock, bool fromNetwork) {
            if (updateModificationCounter) {
                PersistedChanges.Add(new Point3(x, y, z));
            }
            Terrain.SetCellValueFast(x, y, z, value);
        }

        public override void DestroyCell(int toolLevel, int x, int y, int z, long newValue, bool noDrop, bool noParticleSystem, MovingBlock movingBlock = null) {
            Terrain.SetCellValueFast(x, y, z, newValue);
            CellDestroyed?.Invoke(new Point3(x, y, z));
        }

        public override bool TryDestroyCell(int toolLevel, Point3 cell, long newValue, bool noDrop, bool noParticleSystem,
            MovingBlock movingBlock = null, long? expectedValue = null) {
            if (expectedValue.HasValue && Terrain.GetCellValue(cell) != expectedValue.Value) {
                return false;
            }
            DestroyCell(toolLevel, cell.X, cell.Y, cell.Z, newValue, noDrop, noParticleSystem, movingBlock);
            return true;
        }
    }
}
