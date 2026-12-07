using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainBaseGenerationTest {
    [Fact]
    public void SameSeedGeneratesTheSameCellsAcrossWorldsAndGenerationOrders() {
        const int seed = 71983;
        Point2 first = new(-13, 7);
        Point2 second = new(4, -6);
        StandardTerrainGenerator firstWorld = CreateGenerator(seed);
        ulong firstFingerprint = GenerateFingerprint(firstWorld, first);
        ulong secondFingerprint = GenerateFingerprint(firstWorld, second);

        StandardTerrainGenerator secondWorld = CreateGenerator(seed);
        Assert.Equal(secondFingerprint, GenerateFingerprint(secondWorld, second));
        Assert.Equal(firstFingerprint, GenerateFingerprint(secondWorld, first));
    }

    static ulong GenerateFingerprint(StandardTerrainGenerator generator, Point2 coordinates) {
        using TerrainColumn chunk = new(generator.m_subsystemTerrain.Terrain, coordinates.X, coordinates.Y);
        generator.GenerateChunkContentsPass1(chunk);
        Assert.NotEqual(BuiltInBlocks.Air, chunk.GetCellContentsFast(0, 16, 0));
        Assert.Equal(BuiltInBlocks.Air, chunk.GetCellContentsFast(0, 128, 0));
        generator.GenerateChunkContentsPass2(chunk);
        Assert.NotEqual(BuiltInBlocks.Air, chunk.GetCellContentsFast(0, 128, 0));

        ulong hash = 14695981039346656037UL;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            hash = unchecked((hash ^ (ulong)chunk.GetCellValueFast(index)) * 1099511628211UL);
        }
        return hash;
    }

    static StandardTerrainGenerator CreateGenerator(int seed) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(empty.Blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new BaseMaterialIds()));
        BlockRegistryFixture.TestProject project = new(registry);

        // 基础地形只需要生成参数，无需加载调色板的语言资源。
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = seed, WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        // 抬高岩层，确保上下两次生成都写入体素。
        return new StandardTerrainGenerator(terrain) { TGDensityBias = 180f };
    }

    sealed class BaseMaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        public BaseMaterialIds() {
            Add("water", 1);
            Add("sandstone", 2);
            Add("granite", 3);
            Add("basalt", 4);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
