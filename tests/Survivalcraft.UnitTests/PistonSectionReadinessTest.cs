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
    private static readonly Point3 s_baseCell = new(3, 15, 3);
    private static readonly Point3 s_headCell = new(3, 16, 3);

    [Fact]
    public void QueuedPistonWaitsForBaseAndDirectionalSectionWithoutRequiringNeighborColumns() {
        using Fixture fixture = new();
        fixture.Pistons.AdjustPiston(s_baseCell, 1);
        fixture.Pistons.ProcessQueuedActions();

        Assert.Single(fixture.Pistons.m_actions);
        Assert.Empty(fixture.MovingBlocks.MovingBlockSetEnumerable);

        fixture.Column.ResidentSectionMask = 1;
        fixture.Terrain.SetCellValueFast(s_baseCell.X, s_baseCell.Y, s_baseCell.Z, fixture.BaseValue);
        fixture.Pistons.ProcessQueuedActions();

        Assert.Single(fixture.Pistons.m_actions);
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
        SubsystemMovingBlocks.MovingBlockSet moving = Assert.Single(fixture.MovingBlocks.m_movingBlockSets);
        moving.Position = moving.TargetPosition;
        fixture.Pistons.MovingBlocksStopped(moving);

        fixture.Column.ResidentSectionMask = 1;
        fixture.Pistons.ProcessQueuedActions();

        Assert.Same(moving, Assert.Single(fixture.MovingBlocks.m_movingBlockSets));
        Assert.True(fixture.Pistons.m_actions[s_baseCell].Stop);
        Assert.Equal(0, fixture.Terrain.GetCellContents(s_headCell));

        fixture.Column.ResidentSectionMask = 3;
        fixture.Pistons.ProcessQueuedActions();

        Assert.Empty(fixture.MovingBlocks.m_movingBlockSets);
        Assert.Equal(HeadId, fixture.Terrain.GetCellContents(s_headCell));
    }

    private sealed class Fixture : IDisposable {
        private readonly TerrainUpdater m_updater;

        public Fixture() {
            BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
            BlockRegistrySnapshot registry = new(
                empty.Blocks.SetItem(0, new TestAirBlock()), empty.FluidBlocks,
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

            TestTerrain terrainSubsystem = new() { m_project = project, Terrain = Terrain };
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
        public TerrainColumn Column { get; }
        public SubsystemMovingBlocks MovingBlocks { get; }
        public SubsystemPistonBlockBehavior Pistons { get; }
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
        public override void ChangeCell(int x, int y, int z, long value, bool updateModificationCounter, MovingBlock movingBlock, bool fromNetwork) =>
            Terrain.SetCellValueFast(x, y, z, value);

        public override void DestroyCell(int toolLevel, int x, int y, int z, long newValue, bool noDrop, bool noParticleSystem, MovingBlock movingBlock = null) =>
            Terrain.SetCellValueFast(x, y, z, newValue);
    }
}
