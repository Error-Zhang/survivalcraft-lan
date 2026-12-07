using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class StandardTerrainDensityBandTest {
    [Theory]
    [InlineData(TerrainGenerationMode.Continent, 71983, -13, 7)]
    [InlineData(TerrainGenerationMode.Island, 9201, -10, -10)]
    public void AdjacentBandsMatchIndependentOutOfOrderBaseRequests(TerrainGenerationMode mode, int seed, int x, int z) {
        StandardTerrainGenerator generator = CreateGenerator(mode, seed);
        using TerrainColumn whole = new(null, x, z);
        using TerrainColumn masked = new(null, x, z);
        using TerrainColumn independent = new(null, x, z);
        generator.GenerateChunkContentsPass1(whole);
        generator.GenerateChunkContentsPass2(whole);
        generator.GenerateSurfaceParameters(masked, 0, 0, TerrainColumn.Size, TerrainColumn.Size);
        generator.GenerateSurfaceParameters(independent, 0, 0, TerrainColumn.Size, TerrainColumn.Size);

        const uint selected = 0b1000_0011_0001_0111;
        const int unselectedSection = 5;
        const int sentinelY = unselectedSection * VoxelChunk.Size;
        long sentinel = Terrain.MakeBlockValue(VoxelValue.MaximumBlockId, 0, VoxelValue.MaximumData);
        masked.SetCellValueFast(0, sentinelY, 0, sentinel);
        independent.SetCellValueFast(0, sentinelY, 0, sentinel);
        generator.GenerateBaseSections(masked, selected, generator.PrepareColumn(masked));

        StandardTerrainGenerator.PreparedColumn prepared = generator.PrepareColumn(independent);
        for (int section = TerrainColumn.SlicesCount - 1; section >= 0; section--) {
            uint bit = 1u << section;
            if ((selected & bit) != 0) {
                generator.GenerateBaseSections(independent, bit, prepared);
            }
        }

        int filled = 0;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int section = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            long expected = (selected & (1u << section)) != 0 ? whole.GetCellValueFast(index) : index == sentinelY ? sentinel : 0;
            Assert.Equal(expected, masked.GetCellValueFast(index));
            Assert.Equal(expected, independent.GetCellValueFast(index));
            if (expected != 0 && expected != sentinel) {
                filled++;
            }
        }
        Assert.True(filled > 0);
        Assert.Null(masked.GetStoredVoxelChunk(15));
    }

    static StandardTerrainGenerator CreateGenerator(TerrainGenerationMode mode, int seed) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(empty.Blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new Materials()));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainGenerationMode = mode;
        settings.IslandSize = new Vector2(400f);
        settings.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = seed, WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain subsystem = new() { m_project = project };
        subsystem.BindDependencies();
        return new StandardTerrainGenerator(subsystem) {
            TGDensityBias = 180f,
            TGTurbulenceOctaves = 3
        };
    }

    sealed class Materials : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        public Materials() {
            Add("water", 1);
            Add("sandstone", 2);
            Add("granite", 3);
            Add("basalt", 4);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
