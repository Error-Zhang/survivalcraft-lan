using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainRaycastTest {
    [Fact]
    public void AdjacentCellDoesNotWrapAtAWorldCoordinateLimit() {
        Assert.False(new CellFace(int.MaxValue, 64, 0, 1).TryGetAdjacentPoint(out _));
        Assert.False(new CellFace(int.MinValue, 64, 0, 3).TryGetAdjacentPoint(out _));
        Assert.False(new CellFace(0, 64, int.MaxValue, 0).TryGetAdjacentPoint(out _));
        Assert.False(new CellFace(0, int.MaxValue, 0, 4).TryGetAdjacentPoint(out _));
        Assert.False(new CellFace(0, 64, 0, -1).TryGetAdjacentPoint(out _));
        Assert.True(new CellFace(int.MaxValue, 64, 0, 3).TryGetAdjacentPoint(out Point3 adjacent));
        Assert.Equal(new Point3(int.MaxValue - 1, 64, 0), adjacent);
    }

    [Fact]
    public void GameRaycastPreservesBoxesFaceFilterAndPackedValue() {
        const int blockId = VoxelValue.MaximumBlockId;
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((blockId, new OffsetInteractionBlock()));
        using Terrain terrain = new();
        terrain.AllocateColumn(0, 0);
        long first = Terrain.MakeBlockValue(blockId, 0, 1);
        long second = Terrain.MakeBlockValue(blockId, 0, VoxelValue.MaximumData);
        terrain.SetCellValueFast(1, 1, 1, first);
        terrain.SetCellValueFast(2, 1, 1, second);
        Vector3 start = new(0.25f, 1.5f, 1.5f);
        Vector3 end = new(3f, 1.5f, 1.5f);
        SubsystemTerrain subsystem = new() { Terrain = terrain };

        TerrainRaycastResult? collision = subsystem.Raycast(start, end, false, true, null);
        Assert.NotNull(collision);
        Assert.Equal(first, collision.Value.Value);
        Assert.Equal(0.75f, collision.Value.Distance);

        TerrainRaycastResult? interaction = subsystem.Raycast(start, end, true, true, (value, _) => value != first);
        Assert.NotNull(interaction);
        Assert.Equal(second, interaction.Value.Value);
        Assert.Equal(new Point3(2, 1, 1), interaction.Value.CellFace.Point);
        Assert.Equal(3, interaction.Value.CellFace.Face);
        Assert.Equal(1, interaction.Value.CollisionBoxIndex);
        Assert.Equal(2.25f, interaction.Value.Distance);
    }

    [Fact]
    public void GameRaycastRejectsBoxesBeyondItsLimitInTheLastCell() {
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((1, new OffsetInteractionBlock()));
        using Terrain terrain = new();
        terrain.AllocateColumn(1000 / TerrainColumn.Size, 0);
        terrain.SetCellValueFast(1000, 1, 1, Terrain.MakeBlockValue(1));
        Vector3 start = new(0.25f, 1.5f, 1.5f);
        Vector3 end = new(1100f, 1.5f, 1.5f);

        Assert.Null(SubsystemTerrain.Raycast(terrain, start, end, true, true, null));
        TerrainRaycastResult? collision = SubsystemTerrain.Raycast(terrain, start, end, false, true, null);
        Assert.NotNull(collision);
        Assert.Equal(999.75f, collision.Value.Distance);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue - 255)]
    public void CollisionRayPreservesCellOffsetAtSignedGridLimits(int startX) {
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((1, new CubeBlock()));
        using Terrain terrain = new();
        int hitX = startX + 17;
        terrain.AllocateColumn(hitX >> VoxelChunk.SizeBits, 0);
        terrain.SetCellValueFast(hitX, 1, 1, Terrain.MakeBlockValue(1));
        Vector3 start = new(startX, 1.5f, 1.5f);
        Vector3 end = new(startX + 128, 1.5f, 1.5f);

        Assert.True(SubsystemTerrain.TryRaycastCollision(terrain, start, end, out TerrainRaycastResult? hit));
        Assert.NotNull(hit);
        Assert.Equal(new Point3(hitX, 1, 1), hit.Value.CellFace.Point);
        Assert.Equal(3, hit.Value.CellFace.Face);
        Assert.Equal(17f, hit.Value.Distance);
    }

    [Fact]
    public void CollisionRayDistinguishesWorldFloorAndResidentAirFromMissingSections() {
        using ResidentTerrain fixture = new();
        Vector3 start = new(2.5f, -2.5f, 2.5f);

        Assert.True(fixture.Subsystem.TryRaycastCollision(start, new Vector3(2.5f, 2.5f, 2.5f), out TerrainRaycastResult? clear));
        Assert.Null(clear);
        Assert.False(fixture.Subsystem.TryRaycastCollision(start, new Vector3(2.5f, 16.5f, 2.5f), out TerrainRaycastResult? unavailable));
        Assert.Null(unavailable);
    }

    [Fact]
    public void CollisionRayCanHitResidentTerrainBeforeTheNextSectionArrives() {
        using ResidentTerrain fixture = new();
        Vector3 start = new(2.5f, 14.5f, 2.5f);
        Vector3 end = new(2.5f, 18.5f, 2.5f);

        Assert.False(fixture.Subsystem.TryRaycastCollision(start, end, out TerrainRaycastResult? blocked));
        Assert.Null(blocked);

        fixture.Terrain.SetCellValueFast(2, 15, 2, Terrain.MakeBlockValue(1));
        Assert.Null(fixture.Subsystem.Raycast(start, end, false, true, null));
        Assert.True(fixture.Subsystem.TryRaycastCollision(start, end, out TerrainRaycastResult? hit));
        Assert.Equal(new Point3(2, 15, 2), hit?.CellFace.Point);
    }

    [Fact]
    public void ProjectileWaitsBeforeTheMissingSectionAndHitsTheBlockOnceLoaded() {
        using ResidentTerrain fixture = new();
        Vector3 start = new(2.5f, 14.5f, 2.5f);
        TestProjectile projectile = new(fixture.Subsystem) { Position = start, Velocity = 4 * Vector3.UnitY, Value = 1, BodyCollidable = false };

        projectile.Update(1);

        Assert.True(projectile.NoChunk);
        Assert.Equal(start, projectile.Position);
        Assert.Equal(4 * Vector3.UnitY, projectile.Velocity);
        Assert.Null(projectile.Hit);

        fixture.Column.ResidentSectionMask = 3;
        fixture.Terrain.SetCellValueFast(2, 16, 2, Terrain.MakeBlockValue(1));
        projectile.Update(1);

        Assert.False(projectile.NoChunk);
        Assert.Equal(new Point3(2, 16, 2), projectile.Hit);
    }

    private sealed class ResidentTerrain : IDisposable {
        private readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install((1, new CubeBlock()));

        public ResidentTerrain() {
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Subsystem = new SubsystemTerrain { m_project = project, Terrain = Terrain };
            Subsystem.TerrainUpdater = new TerrainUpdater(Subsystem);
            Column = Terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = 1;
        }

        public Terrain Terrain { get; } = new();
        public TerrainColumn Column { get; }
        public SubsystemTerrain Subsystem { get; }

        public void Dispose() {
            Subsystem.TerrainUpdater.Dispose();
            Terrain.Dispose();
            m_registry.Dispose();
        }
    }

    private sealed class TestProjectile : Projectile {
        public TestProjectile(SubsystemTerrain terrain) {
            m_subsystemTerrain = terrain;
            CurrentTerrain = () => terrain.Terrain;
        }

        public Point3? Hit { get; private set; }

        public override void HitTerrain(TerrainRaycastResult hit, CellFace face, ref Vector3 positionAtdt, ref Vector3? stuckPosition) {
            Hit = face.Point;
            positionAtdt = Position;
        }

        public override void UpdateMovement(float dt, ref Vector3 positionAtdt) => Position = positionAtdt;
    }

    sealed class OffsetInteractionBlock : CubeBlock {
        static readonly BoundingBox[] s_interactionBoxes = [
            new(new Vector3(0.75f, 0f, 0f), Vector3.One),
            new(new Vector3(0.5f, 0f, 0f), Vector3.One)
        ];

        public override BoundingBox[] GetCustomInteractionBoxes(SubsystemTerrain terrain, long value) => s_interactionBoxes;
    }
}
