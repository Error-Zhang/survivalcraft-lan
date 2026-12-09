using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainGraveGenerationTest {
    const int Grass = 1;
    const int Gravestone = 2;
    const int Treasure = 3;
    const int Granite = 4;
    const int Basalt = 5;
    const int BasaltStairs = 6;
    const int Dirt = 7;
    const int Sand = 8;
    const int Sandstone = 9;

    [Fact]
    public void OmittedStairsStillBlockTheNextGraveSite() {
        StandardTerrainGenerator generator = CreateGenerator();
        using TerrainColumn whole = CreateSubstrate();
        using TerrainColumn selected = CreateSubstrate();
        using TerrainColumn original = CreateSubstrate();

        generator.GenerateGraves(whole);
        generator.GenerateGraves(selected, 1u << 4);

        Assert.Equal(Gravestone, whole.GetCellContentsFast(11, 81, 8));
        Assert.Equal(BasaltStairs, whole.GetCellContentsFast(12, 80, 9));
        Assert.Equal(BuiltInBlocks.Air, selected.GetCellContentsFast(12, 80, 9));
        Assert.Equal(Treasure, selected.GetCellContentsFast(11, 79, 8));
        Assert.Equal(Grass, selected.GetCellContentsFast(12, 78, 10));
        Assert.Equal(Treasure, selected.GetCellContentsFast(8, 78, 4));

        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int sectionY = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            TerrainColumn expected = sectionY == 4 ? whole : original;
            Assert.Equal(expected.GetCellValueFast(index), selected.GetCellValueFast(index));
        }
    }

    static TerrainColumn CreateSubstrate() {
        TerrainColumn column = new(null, 0, 0);
        column.WriteGeneratedSection(new VoxelChunk(new Engine.Point3(0, 4, 0), new VoxelValue(Grass)));
        return column;
    }

    static StandardTerrainGenerator CreateGenerator() {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        AirBlock air = new();
        const string properties = """
            air:
              Physics:
                IsCollidable: false
            """;
        YamlBlockDefinition definition = YamlBlockDefinition.Read(properties, "test", "terrain", 0).Single();
        definition.Apply(air, ["terrain"], new YamlCraftingRecipes(), new YamlBlockDrops(_ => 0), new YamlEggTypes(),
            FrozenDictionary<string, Type>.Empty);
        var blocks = empty.Blocks.SetItem(BuiltInBlocks.Air, air);
        for (int id = Grass; id <= Sandstone; id++) {
            blocks = blocks.SetItem(id, new CubeBlock());
        }
        BlockRegistrySnapshot registry = new(
            blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new MaterialIds {
                ["grass"] = Grass, ["gravestone"] = Gravestone, ["treasure_generator"] = Treasure,
                ["granite"] = Granite, ["basalt"] = Basalt, ["basalt_stairs"] = BasaltStairs,
                ["dirt"] = Dirt, ["sand"] = Sand, ["sandstone"] = Sandstone
            }));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings, WorldSeed = 267 });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new InlandGenerator(terrain);
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }

    sealed class InlandGenerator(SubsystemTerrain terrain) : StandardTerrainGenerator(terrain) {
        public override float CalculateOceanShoreDistance(float x, float z) => 100f;
    }
}
