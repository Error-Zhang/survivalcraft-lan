using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainSurfaceGenerationTest {
    const int Stone = 1;
    const int Water = 2;
    const int Ice = 3;
    const int Snow = 4;
    const int Dirt = 5;
    const int Grass = 6;
    const int TallGrass = 7;
    const int Limestone = 8;
    const int Clay = 9;

    [Fact]
    public void UpperSearchBoundSkipsOnlySectionsKnownToContainAir() {
        using TerrainColumn column = new(null, -1, 2);
        VoxelValue statefulAir = new(BuiltInBlocks.Air, 9, 23);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-1, 12, 2), statefulAir));
        Assert.Equal(-1, StandardTerrainGenerator.FindSurfaceSearchCeiling(column));

        column.SetCellValueFast(2, 48, 3, Stone);
        Assert.Equal(63, StandardTerrainGenerator.FindSurfaceSearchCeiling(column));

        column.SetCellValueFast(2, 255, 3, Stone);
        Assert.Equal(254, StandardTerrainGenerator.FindSurfaceSearchCeiling(column));
        Assert.Equal(48, column.CalculateTopmostCellHeight(2, 3, 254));
    }

    [Fact]
    public void ClearingReservedCeilingKeepsOtherCellsOfAStoredAirSection() {
        StandardTerrainGenerator generator = CreateGenerator();
        using TerrainColumn column = new(null, -1, 2);
        int ceilingSection = TerrainColumn.SlicesCount - 1;
        uint ceilingMask = 1u << ceilingSection;

        generator.GenerateBedrockAndAir(column, ceilingMask);
        Assert.Null(column.GetStoredVoxelChunk(ceilingSection));

        VoxelValue statefulAir = new(BuiltInBlocks.Air, 9, 23);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-1, ceilingSection, 2), statefulAir));
        generator.GenerateBedrockAndAir(column, ceilingMask);

        Assert.Equal(0, column.GetCellValueFast(0, TerrainColumn.HeightMinusOne, 0));
        Assert.Equal(0, column.GetCellValueFast(15, TerrainColumn.HeightMinusOne, 15));
        Assert.Equal((long)statefulAir.Packed, column.GetCellValueFast(0, TerrainColumn.HeightMinusOne - 1, 0));
    }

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

    [Fact]
    public void BuiltInAirAndCustomTransparentAirProduceIdenticalSurfaceCells() {
        using Terrain terrain = new();
        using Terrain referenceTerrain = new();
        CountingAirBlock customAir = new();
        StandardTerrainGenerator generator = CreateGenerator(terrain, new AirBlock());
        StandardTerrainGenerator referenceGenerator = CreateGenerator(referenceTerrain, customAir);
        TerrainColumn column = terrain.AllocateColumn(-1, 2);
        TerrainColumn reference = referenceTerrain.AllocateColumn(-1, 2);

        long litAir = Terrain.MakeBlockValue(BuiltInBlocks.Air, 12, 17);
        long layeredStone = Terrain.MakeBlockValue(Stone, 8, 23);
        foreach (TerrainColumn source in new[] { column, reference }) {
            for (int y = 30; y <= 40; y++) {
                source.SetCellValueFast(1, y, 1, layeredStone);
                source.SetCellValueFast(2, y + 20, 1, layeredStone);
            }
            source.SetCellValueFast(1, 41, 1, Water);
            source.SetCellValueFast(1, 210, 1, litAir);
            source.SetCellValueFast(2, 255, 1, layeredStone);
        }

        generator.GenerateSurface(column);
        referenceGenerator.GenerateSurface(reference);

        Assert.True(customAir.SawLitAir);
        Assert.Equal((long)Dirt, column.GetCellValueFast(1, 40, 1));
        Assert.Equal((long)Water, column.GetCellValueFast(1, 41, 1));
        Assert.Equal((long)Dirt, column.GetCellValueFast(2, 60, 1));
        Assert.Equal(layeredStone, column.GetCellValueFast(2, 255, 1));

        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            Assert.Equal(reference.GetCellValueFast(index), column.GetCellValueFast(index));
        }
    }

    [Fact]
    public void DetachedSurfaceUsesTheSamePreparedClimateAsAnAttachedColumn() {
        using Terrain terrain = new();
        TerrainColumn attached = terrain.AllocateColumn(-2, 3);
        using TerrainColumn detached = new(null, -2, 3);
        StandardTerrainGenerator attachedGenerator = CreateGenerator(terrain, new AirBlock());
        StandardTerrainGenerator detachedGenerator = CreateGenerator(air: new AirBlock());

        foreach (TerrainColumn column in new[] { attached, detached }) {
            column.SetCellValueFast(1, 60, 14, Stone);
            column.SetTemperatureFast(1, 14, 1);
            column.SetHumidityFast(1, 14, 9);
            column.SetCellValueFast(14, 70, 1, Stone);
            column.SetCellValueFast(14, 71, 1, Water);
            column.SetTemperatureFast(14, 1, 6);
            column.SetHumidityFast(14, 1, 10);
        }

        attachedGenerator.GenerateSurface(attached);
        detachedGenerator.GenerateSurface(detached);

        Assert.Equal(Limestone, attached.GetCellContentsFast(1, 60, 14));
        Assert.Equal(Clay, attached.GetCellContentsFast(14, 70, 1));
        Assert.Equal(Water, attached.GetCellContentsFast(14, 71, 1));
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            Assert.Equal(attached.GetCellValueFast(index), detached.GetCellValueFast(index));
        }
    }

    [Fact]
    public void SectionMaskKeepsTheWholeColumnPlantSequenceAcrossHeightBoundaries() {
        const int targetSection = 5;
        StandardTerrainGenerator generator = CreateGenerator();
        using BlockRegistryFixture registry = BlockRegistryFixture.Install(generator.m_subsystemTerrain.RuntimeServices.BlockRegistry);
        using TerrainColumn substrate = CreatePlantSubstrate();
        using TerrainColumn whole = CreatePlantSubstrate();
        using TerrainColumn selected = CreatePlantSubstrate();

        generator.GenerateGrassAndPlants(whole);
        generator.GenerateGrassAndPlants(selected, (1u << targetSection) | (1u << 31));

        Assert.Equal(Grass, whole.GetCellContentsFast(1, 79, 0));
        Assert.Equal(Dirt, selected.GetCellContentsFast(1, 79, 0));
        Assert.Equal(Grass, selected.GetCellContentsFast(2, 95, 0));
        bool foundCrossingPlant = false;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int y = index & TerrainColumn.HeightMinusOne;
            bool inTarget = y >> VoxelChunk.SizeBits == targetSection;
            long expected = (inTarget ? whole : substrate).GetCellValueFast(index);
            Assert.Equal(expected, selected.GetCellValueFast(index));
            foundCrossingPlant |= y == 80 && Terrain.ExtractContents(expected) == TallGrass;
        }
        Assert.True(foundCrossingPlant);
    }

    static TerrainColumn CreatePlantSubstrate() {
        TerrainColumn column = new(null, -1, 2);
        for (int x = 0; x < TerrainColumn.Size; x++) {
            for (int z = 0; z < TerrainColumn.Size; z++) {
                int groundY = ((x + z) % 3) switch { 0 => 63, 1 => 79, _ => 95 };
                column.SetCellValueFast(x, groundY, z, Terrain.MakeBlockValue(Dirt, 8, 23));
                column.SetHumidityFast(x, z, 15);
            }
        }
        return column;
    }

    static StandardTerrainGenerator CreateGenerator(Terrain terrainStore = null, AirBlock air = null) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        WaterBlock water = new();
        var blocks = empty.Blocks.SetItem(Stone, new SolidBlock()).SetItem(Water, water);
        if (air != null) {
            const string properties = """
                transparent:
                  Appearance:
                    IsTransparent: true
                """;
            YamlBlockDefinition definition = YamlBlockDefinition.Read(properties, "test", "terrain", 0).Single();
            YamlCraftingRecipes recipes = new();
            YamlBlockDrops drops = new(_ => 0);
            YamlEggTypes eggs = new();
            definition.Apply(air, ["terrain"], recipes, drops, eggs, FrozenDictionary<string, Type>.Empty);
            definition.Apply(water, ["terrain"], recipes, drops, eggs, FrozenDictionary<string, Type>.Empty);
            blocks = blocks.SetItem(BuiltInBlocks.Air, air);
        }
        BlockRegistrySnapshot registry = new(
            blocks,
            empty.FluidBlocks.SetItem(Water, water),
            FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
            new BuiltInBlocks.Indices(new MaterialIds {
                ["water"] = Water, ["ice"] = Ice, ["snow"] = Snow, ["dirt"] = Dirt, ["grass"] = Grass, ["tall_grass"] = TallGrass,
                ["limestone"] = Limestone, ["clay"] = Clay
            }));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project, Terrain = terrainStore };
        terrain.BindDependencies();
        return new NearShoreGenerator(terrain);
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }

    sealed class SolidBlock : CubeBlock {
        public override bool IsNonAttachable(long value) => false;
    }

    sealed class CountingAirBlock : AirBlock {
        public bool SawLitAir { get; private set; }

        public override bool IsTransparent_(long value) {
            SawLitAir |= Terrain.ExtractLight(value) != 0;
            return base.IsTransparent_(value);
        }
    }

    sealed class NearShoreGenerator(SubsystemTerrain terrain) : StandardTerrainGenerator(terrain) {
        public override float CalculateOceanShoreDistance(float x, float z) => 0f;
        public override float CalculateMountainRangeFactor(float x, float z) => 0f;
    }
}
