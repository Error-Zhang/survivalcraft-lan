using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TerrainShortVegetationTest {
    const int Water = 1;
    const int Sand = 2;
    const int Grass = 3;
    const int SeaUrchin = 4;
    const int Starfish = 5;
    const int Kelp = 6;
    const int Cactus = 7;
    const int Pumpkin = 8;
    const int RottenPumpkin = 9;
    const int Seagrass = 10;

    [Theory]
    [InlineData("kelp", 71983)]
    [InlineData("bottom suckers", 71983)]
    [InlineData("cacti", 237570)]
    [InlineData("pumpkins", 15838)]
    public void SparseVegetationMatchesWholeGeneration(string feature, int seed) {
        StandardTerrainGenerator generator = CreateGenerator(seed);
        (Action<TerrainColumn> Full, Action<TerrainColumn, uint> Masked) generation = feature switch {
            "kelp" => (generator.GenerateKelp, generator.GenerateKelp),
            "bottom suckers" => (generator.GenerateBottomSuckers, generator.GenerateBottomSuckers),
            "cacti" => (generator.GenerateCacti, generator.GenerateCacti),
            "pumpkins" => (generator.GeneratePumpkins, generator.GeneratePumpkins),
            _ => throw new ArgumentOutOfRangeException(nameof(feature))
        };
        using TerrainColumn substrate = CreateSubstrate(feature);
        using TerrainColumn whole = CreateSubstrate(feature);
        using TerrainColumn lower = CreateSubstrate(feature);
        using TerrainColumn upper = CreateSubstrate(feature);
        int lowerBand = feature is "kelp" or "bottom suckers" ? 2 : 0;
        uint lowerMask = 1u << lowerBand;
        uint upperMask = 1u << (lowerBand + 1);

        generation.Full(whole);
        generation.Masked(lower, lowerMask);
        generation.Masked(upper, upperMask | (1u << 31));

        int lowerChanges = 0;
        int upperChanges = 0;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int section = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            long initial = substrate.GetCellValueFast(index);
            long result = whole.GetCellValueFast(index);
            Assert.Equal(section == lowerBand ? result : initial, lower.GetCellValueFast(index));
            Assert.Equal(section == lowerBand + 1 ? result : initial, upper.GetCellValueFast(index));
            if (result != initial) {
                if (section == lowerBand) {
                    lowerChanges++;
                }
                if (section == lowerBand + 1) {
                    upperChanges++;
                }
            }
        }
        Assert.True(lowerChanges > 0 && upperChanges > 0, $"{feature} planted {lowerChanges} lower and {upperChanges} upper cells for seed {seed}.");
    }

    [Theory]
    [InlineData("kelp", 4438925397778948584UL)]
    [InlineData("seagrass", 6448017914667464462UL)]
    [InlineData("bottom suckers", 5282514975559996353UL)]
    public void AquaticGenerationPreservesSeedOrderAcrossSeparatedWaterLayers(string feature, ulong expected) {
        StandardTerrainGenerator generator = CreateGenerator(71983);
        (Action<TerrainColumn> Full, Action<TerrainColumn, uint> Masked) generation = feature switch {
            "kelp" => (generator.GenerateKelp, generator.GenerateKelp),
            "seagrass" => (generator.GenerateSeagrass, generator.GenerateSeagrass),
            "bottom suckers" => (generator.GenerateBottomSuckers, generator.GenerateBottomSuckers),
            _ => throw new ArgumentOutOfRangeException(nameof(feature))
        };
        using TerrainColumn original = CreateSeparatedWaterColumn();
        using TerrainColumn whole = CreateSeparatedWaterColumn();
        using TerrainColumn masked = CreateSeparatedWaterColumn();
        const uint requested = (1u << 2) | (1u << 4);

        generation.Full(whole);
        generation.Masked(masked, requested);

        ulong fingerprint = 14695981039346656037UL;
        int changed = 0;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int section = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            long before = original.GetCellValueFast(index);
            long after = whole.GetCellValueFast(index);
            Assert.Equal((requested & (1u << section)) != 0 ? after : before, masked.GetCellValueFast(index));
            fingerprint = unchecked((fingerprint ^ (ulong)after) * 1099511628211UL);
            changed += before != after ? 1 : 0;
        }
        Assert.True(changed > 0);
        Assert.Equal(expected, fingerprint);
    }

    static TerrainColumn CreateSeparatedWaterColumn() {
        TerrainColumn column = new(null, -3, 2);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(-3, 12, 2), new VoxelValue(BuiltInBlocks.Air, 11, 7)));
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int floor = 45 + ((x / 3 + z / 3) & 1);
                column.SetCellValueFast(x, floor, z, Sand);
                column.SetTemperatureFast(x, z, 12);
                for (int y = floor + 1; y <= 47; y++) {
                    column.SetCellValueFast(x, y, z, Terrain.MakeBlockValue(Water, 8, 1 << 17));
                }
                for (int y = 64; y <= 67; y++) {
                    column.SetCellValueFast(x, y, z, Terrain.MakeBlockValue(Water, 9, 1 << 16));
                }
            }
        }
        return column;
    }

    static TerrainColumn CreateSubstrate(string feature) {
        TerrainColumn column = new(null, -3, 2);
        bool coast = feature is "kelp" or "bottom suckers";
        int surfaceMaterial = feature == "pumpkins" ? Grass : Sand;
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int floor = (coast ? 46 : 14) + ((x / 3 + z / 3) & 1);
                column.SetCellValueFast(x, floor, z, surfaceMaterial);
                column.SetHumidityFast(x, z, feature == "pumpkins" ? 12 : 2);
                column.SetTemperatureFast(x, z, 12);
                if (coast) {
                    for (int y = floor + 1; y <= 51; y++) {
                        column.SetCellValueFast(x, y, z, Terrain.MakeBlockValue(Water, 8, 1 << 17));
                    }
                }
            }
        }
        return column;
    }

    static StandardTerrainGenerator CreateGenerator(int seed) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(empty.Blocks.SetItem(Water, new WaterBlock()), empty.FluidBlocks,
            FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
            new BuiltInBlocks.Indices(new MaterialIds()));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = seed, WorldSettings = settings });
        project.RegisterSubsystem(new TestBottomSuckerBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new CoastalGenerator(terrain);
    }

    sealed class CoastalGenerator(SubsystemTerrain terrain) : StandardTerrainGenerator(terrain) {
        public override float CalculateOceanShoreDistance(float x, float z) => 4f;
    }

    sealed class TestBottomSuckerBehavior : SubsystemBottomSuckerBlockBehavior {
        public override bool IsSupport(long value, int face, long bottomSuckerBlockValue) =>
            Terrain.ExtractContents(value) is Sand or SeaUrchin or Starfish;
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        public MaterialIds() {
            Add("water", Water);
            Add("sand", Sand);
            Add("grass", Grass);
            Add("sea_urchin", SeaUrchin);
            Add("starfish", Starfish);
            Add("kelp", Kelp);
            Add("seagrass", Seagrass);
            Add("cactus", Cactus);
            Add("pumpkin", Pumpkin);
            Add("rotten_pumpkin", RottenPumpkin);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
