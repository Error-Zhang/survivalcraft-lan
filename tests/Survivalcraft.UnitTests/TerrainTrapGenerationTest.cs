using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainTrapGenerationTest {
    const int Rock = 1;
    const int Grass = 2;
    const int Cover = 3;
    const int Spikes = 4;
    const int SurfaceY = 80;

    [Fact]
    public void AnOmittedCoverStillBlocksTheNextOverlappingAttempt() {
        StandardTerrainGenerator generator = CreateGenerator(177);
        using TerrainColumn substrate = CreateSubstrate();
        using TerrainColumn whole = CreateSubstrate();
        using TerrainColumn selected = CreateSubstrate();

        generator.GenerateTraps(whole);
        generator.GenerateTraps(selected, 1u << 4);

        Assert.Equal(Cover, whole.GetCellContentsFast(8, SurfaceY, 9));
        Assert.Equal(Grass, selected.GetCellContentsFast(8, SurfaceY, 9));
        Assert.Equal(Spikes, selected.GetCellContentsFast(8, 76, 9));
        Assert.Equal(Rock, selected.GetCellContentsFast(6, 79, 6));
        AssertMatchesSection(whole, substrate, selected, 4);
    }

    [Fact]
    public void OmittingSpikesPreservesTheRandomSequenceForTheNextAttempt() {
        StandardTerrainGenerator generator = CreateGenerator(23);
        using TerrainColumn substrate = CreateSubstrate();
        using TerrainColumn whole = CreateSubstrate();
        using TerrainColumn selected = CreateSubstrate();

        generator.GenerateTraps(whole);
        generator.GenerateTraps(selected, 1u << 5);

        Assert.Equal(Spikes, whole.GetCellContentsFast(7, 77, 5));
        Assert.Equal(Rock, selected.GetCellContentsFast(7, 77, 5));
        Assert.Equal(Cover, selected.GetCellContentsFast(7, SurfaceY, 5));
        Assert.Equal(Cover, selected.GetCellContentsFast(12, SurfaceY, 9));
        AssertMatchesSection(whole, substrate, selected, 5);
    }

    static void AssertMatchesSection(TerrainColumn whole, TerrainColumn substrate, TerrainColumn selected, int sectionY) {
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int y = index & TerrainColumn.HeightMinusOne;
            TerrainColumn expected = y >> VoxelChunk.SizeBits == sectionY ? whole : substrate;
            Assert.Equal(expected.GetCellValueFast(index), selected.GetCellValueFast(index));
        }
    }

    static TerrainColumn CreateSubstrate() {
        TerrainColumn column = new(null, 0, 0);
        for (int x = 0; x < TerrainColumn.Size; x++) {
            for (int z = 0; z < TerrainColumn.Size; z++) {
                for (int y = 75; y < SurfaceY; y++) {
                    column.SetCellValueFast(x, y, z, Terrain.MakeBlockValue(Rock, 8, 23));
                }
                column.SetCellValueFast(x, SurfaceY, z, Grass);
            }
        }
        return column;
    }

    static StandardTerrainGenerator CreateGenerator(int seed) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(
            empty.Blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new MaterialIds {
                ["grass"] = Grass, ["grass_trap"] = Cover, ["spiked_plank"] = Spikes
            }));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings, WorldSeed = seed });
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
