using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainSnowGenerationTest {
    const int Stone = 1;
    const int Water = 2;
    const int Ice = 3;
    const int Snow = 4;

    [Fact]
    public void SnowAndIceFindsSurfacesBelowEmptySectionsAndTheReservedCeiling() {
        StandardTerrainGenerator generator = CreateGenerator();
        using TerrainColumn column = new(null, -1, 2);
        VoxelValue litAir = new(BuiltInBlocks.Air, 9);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-1, 12, 2), litAir));
        column.SetCellValueFast(1, 79, 0, Stone);
        column.SetCellValueFast(2, 96, 0, Stone);
        column.SetCellValueFast(2, 255, 0, Stone);
        column.SetCellValueFast(3, 254, 0, Stone);
        column.SetCellValueFast(4, 64, 0, Water);
        column.SetCellValueFast(4, 63, 0, Water);
        column.SetCellValueFast(5, 255, 0, Stone);

        generator.GenerateSnowAndIce(column);

        Assert.Equal(Snow, column.GetCellContentsFast(1, 80, 0));
        Assert.Equal(Snow, column.GetCellContentsFast(2, 97, 0));
        Assert.Equal(Stone, column.GetCellContentsFast(2, 255, 0));
        Assert.Equal(Snow, column.GetCellContentsFast(3, 255, 0));
        Assert.Equal(Ice, column.GetCellContentsFast(4, 64, 0));
        Assert.Equal(Stone, column.GetCellContentsFast(5, 255, 0));
        Assert.Equal(BuiltInBlocks.Air, column.GetCellContentsFast(5, 1, 0));
        Assert.Equal((long)litAir.Packed, column.GetCellValueFast(6, 200, 0));
        Assert.Null(column.GetStoredVoxelChunk(11));
    }

    static StandardTerrainGenerator CreateGenerator() {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        WaterBlock water = new();
        BlockRegistrySnapshot registry = new(
            empty.Blocks.SetItem(Stone, new SolidBlock()).SetItem(Water, water),
            empty.FluidBlocks.SetItem(Water, water),
            FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
            new BuiltInBlocks.Indices(new MaterialIds { ["water"] = Water, ["ice"] = Ice, ["snow"] = Snow }));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new NearShoreGenerator(terrain);
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }

    sealed class SolidBlock : CubeBlock {
        public override bool IsNonAttachable(long value) => false;
    }

    sealed class NearShoreGenerator(SubsystemTerrain terrain) : StandardTerrainGenerator(terrain) {
        public override float CalculateOceanShoreDistance(float x, float z) => 0f;
    }
}
