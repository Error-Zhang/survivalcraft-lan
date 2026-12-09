using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TerrainSeagrassGenerationTest {
    const int Water = 1;
    const int Sand = 2;
    const int Seagrass = 3;

    [Theory]
    [InlineData(71983, 1u)]
    [InlineData(9201, 2u)]
    public void MaskedSeagrassMatchesLegacyPlantingAcrossASectionBoundary(int seed, uint mask) {
        StandardTerrainGenerator generator = CreateGenerator(seed);
        using TerrainColumn original = CreateCoastalColumn();
        using TerrainColumn whole = CreateCoastalColumn();
        using TerrainColumn masked = CreateCoastalColumn();

        generator.GenerateSeagrass(whole);
        generator.GenerateSeagrass(masked, mask | (1u << 31));

        int plants = 0;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int sectionY = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            bool selected = (mask & (1u << sectionY)) != 0;
            long expected = selected ? whole.GetCellValueFast(index) : original.GetCellValueFast(index);
            Assert.Equal(expected, masked.GetCellValueFast(index));
            if (selected && Terrain.ExtractContents(expected) == Seagrass) {
                plants++;
            }
        }
        Assert.True(plants > 0);
        Assert.Null(masked.GetStoredVoxelChunk(2));
    }

    static TerrainColumn CreateCoastalColumn() {
        TerrainColumn column = new(null, -3, 2);
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int floorY = 14 + ((x + z) & 1);
                column.SetCellValueFast(x, floorY, z, Sand);
                for (int y = floorY + 1; y <= 19; y++) {
                    column.SetCellValueFast(x, y, z, Terrain.MakeBlockValue(Water, 8, 1 << 17));
                }
            }
        }
        return column;
    }

    static StandardTerrainGenerator CreateGenerator(int seed) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(empty.Blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new MaterialIds()));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = seed, WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new CoastalGenerator(terrain);
    }

    sealed class CoastalGenerator(SubsystemTerrain terrain) : StandardTerrainGenerator(terrain) {
        public override float CalculateOceanShoreDistance(float x, float z) => 4f;
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        public MaterialIds() {
            Add("water", Water);
            Add("sand", Sand);
            Add("seagrass", Seagrass);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
