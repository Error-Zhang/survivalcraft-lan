using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainRaycastTest {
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

    sealed class OffsetInteractionBlock : CubeBlock {
        static readonly BoundingBox[] s_interactionBoxes = [
            new(new Vector3(0.75f, 0f, 0f), Vector3.One),
            new(new Vector3(0.5f, 0f, 0f), Vector3.One)
        ];

        public override BoundingBox[] GetCustomInteractionBoxes(SubsystemTerrain terrain, long value) => s_interactionBoxes;
    }
}
