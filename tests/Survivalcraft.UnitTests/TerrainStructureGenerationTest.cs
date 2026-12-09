using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainStructureGenerationTest {
    const int Stone = 1;
    const int Cairn = 2;

    [Fact]
    public void CairnMaskFiltersTheFinalCandidateAfterSearchingAcrossSections() {
        StandardTerrainGenerator generator = CreateGenerator();
        using TerrainColumn whole = CreateCairnSubstrate();
        using TerrainColumn selected = CreateCairnSubstrate();
        using TerrainColumn omitted = CreateCairnSubstrate();

        generator.GenerateCairns(whole);
        generator.GenerateCairns(selected, (1u << 13) | (1u << 31));
        generator.GenerateCairns(omitted, 1u << 12);

        long expected = Terrain.MakeBlockValue(Cairn, 0, 1);
        Assert.Equal(expected, whole.GetCellValueFast(7, 208, 7));
        Assert.Equal(expected, selected.GetCellValueFast(7, 208, 7));
        Assert.Equal(BuiltInBlocks.Air, selected.GetCellContentsFast(3, 196, 3));
        Assert.Equal(BuiltInBlocks.Air, omitted.GetCellContentsFast(7, 208, 7));
        Assert.Equal(BuiltInBlocks.Air, omitted.GetCellContentsFast(3, 196, 3));
        Assert.Null(omitted.GetStoredVoxelChunk(13));
    }

    [Fact]
    public void AWinningEdgeShaftSuppressesTheEarlierInteriorCandidate() {
        StandardTerrainGenerator generator = CreateGenerator();
        using TerrainColumn column = CreateCairnSubstrate();
        SetRockShaft(column, 15, 8, 213);

        generator.GenerateCairns(column, 1u << 13);

        Assert.Equal(BuiltInBlocks.Air, column.GetCellContentsFast(7, 208, 7));
        Assert.Equal(BuiltInBlocks.Air, column.GetCellContentsFast(15, 214, 8));
    }

    static TerrainColumn CreateCairnSubstrate() {
        TerrainColumn column = new(null, -2, 1);
        SetRockShaft(column, 3, 3, 195);
        column.SetCellValueFast(3, 240, 3, Stone);
        SetRockShaft(column, 7, 7, 207);
        SetRockShaft(column, 8, 8, 207);
        return column;
    }

    static void SetRockShaft(TerrainColumn column, int x, int z, int topY) {
        for (int y = 190; y <= topY; y++) {
            column.SetCellValueFast(x, y, z, Stone);
        }
    }

    static StandardTerrainGenerator CreateGenerator() {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(
            empty.Blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new MaterialIds { ["cairn"] = Cairn }));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new StandardTerrainGenerator(terrain) { TGExtras = false };
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
