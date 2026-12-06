using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class FlatTerrainSectionGenerationTest {
    const int Water = 1;
    const int Grass = 2;
    const int Dirt = 3;
    const int Bedrock = 4;

    [Fact]
    public void GeneratesArbitraryHeightsInAnyOrderWithMatchingClimateAndFluidSurface() {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        WaterBlock water = new TransparentWaterBlock();
        ImmutableArray<FluidBlock> fluids = empty.FluidBlocks.SetItem(Water, water);
        BlockRegistrySnapshot registry = new(
            empty.Blocks.SetItem(Water, water), fluids, FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty,
            empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex,
            empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new FlatMaterialIds())
        );
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainGenerationMode = TerrainGenerationMode.FlatContinent;
        settings.TerrainLevel = 29;
        settings.TerrainBlockIndex = Grass;
        settings.TerrainOceanBlockIndex = Water;
        settings.SeaLevelOffset = 3;
        settings.HumidityOffset = -4;
        settings.TemperatureOffset = 2;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = 7182, WorldSettings = settings });
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        FlatTerrainGenerator generator = new(terrain);
        Point2 column = new(-13, -13);
        VoxelChunk upper = generator.GenerateSection(new Point3(column.X, 2, column.Y));
        VoxelChunk lower = generator.GenerateSection(new Point3(column.X, 1, column.Y));
        VoxelChunk baseSection = generator.GenerateSection(new Point3(column.X, 0, column.Y));
        Assert.Null(generator.GenerateSection(new Point3(column.X, 9, column.Y)));
        Assert.Equal(Water, lower.GetCell(0, 15, 0).BlockId);
        Assert.False(FluidBlock.GetIsTop(lower.GetCell(0, 15, 0).Data));
        Assert.Equal(Water, upper.GetCell(0, 0, 0).BlockId);
        Assert.True(FluidBlock.GetIsTop(upper.GetCell(0, 0, 0).Data));
        Assert.Equal(Bedrock, baseSection.GetCell(0, 0, 0).BlockId);

        using TerrainColumn whole = new(terrain.Terrain, column.X, column.Y);
        using TerrainColumn metadata = new(terrain.Terrain, column.X, column.Y);
        using TerrainColumn selected = new(terrain.Terrain, column.X, column.Y);
        selected.SetCellValueFast(0, 0, 0, Terrain.MakeBlockValue(1024));
        generator.GenerateColumnMetadata(metadata);
        generator.GenerateColumnMetadata(whole);
        generator.GenerateSections(whole, (1u << TerrainColumn.SlicesCount) - 1);
        generator.GenerateSections(selected, (1u << 1) | (1u << 2) | (1u << 9));

        Assert.Equal(32, metadata.GetTopHeightFast(0, 0));
        Assert.Equal(2, metadata.GetBottomHeightFast(0, 0));
        Assert.Equal(2, metadata.GetSunlightHeightFast(0, 0));
        Assert.Equal(32, metadata.GetTopHeightFast(10, 10));
        Assert.Equal(30, metadata.GetBottomHeightFast(10, 10));
        Assert.Equal(30, metadata.GetSunlightHeightFast(10, 10));
        Assert.Equal(1024, selected.GetCellContentsFast(0, 0, 0));
        Assert.Equal(0, selected.GetCellContentsFast(0, 9 * VoxelChunk.Size, 0));

        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                Assert.Equal(14, metadata.GetTemperatureFast(x, z));
                Assert.Equal(8, metadata.GetHumidityFast(x, z));
                Assert.Equal(metadata.GetShaftValueFast(x, z), whole.GetShaftValueFast(x, z));
                for (int y = 0; y < VoxelChunk.Size; y++) {
                    Assert.Equal((long)baseSection.GetCell(x, y, z).Packed, whole.GetCellValueFast(x, y, z));
                    Assert.Equal((long)lower.GetCell(x, y, z).Packed, whole.GetCellValueFast(x, VoxelChunk.Size + y, z));
                    Assert.Equal((long)upper.GetCell(x, y, z).Packed, whole.GetCellValueFast(x, 2 * VoxelChunk.Size + y, z));
                    Assert.Equal(whole.GetCellValueFast(x, VoxelChunk.Size + y, z), selected.GetCellValueFast(x, VoxelChunk.Size + y, z));
                    Assert.Equal(whole.GetCellValueFast(x, 2 * VoxelChunk.Size + y, z), selected.GetCellValueFast(x, 2 * VoxelChunk.Size + y, z));
                }
            }
        }
    }

    sealed class TransparentWaterBlock : WaterBlock {
        public override bool IsTransparent_(long value) => true;
    }

    sealed class FlatMaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        public FlatMaterialIds() {
            Add("water", Water);
            Add("grass", Grass);
            Add("dirt", Dirt);
            Add("bedrock", Bedrock);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
