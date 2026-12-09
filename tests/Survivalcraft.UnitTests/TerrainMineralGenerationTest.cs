using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TerrainMineralGenerationTest {
    const int Granite = 1;
    const int Basalt = 2;
    const int Sandstone = 3;
    const int Water = 12;
    static readonly VoxelValue s_packedGranite = new(Granite, 9, VoxelValue.MaximumData);

    [Theory]
    [InlineData(TerrainGenerationMode.Continent, 71983, -13, 7, 0x03D63E44489858C2UL)]
    [InlineData(TerrainGenerationMode.Island, 9201, 4, -6, 0x023A32D0457AA697UL)]
    public void MineralGenerationVisitsNineOriginsOnceAndPreservesUnselectedSections(
        TerrainGenerationMode mode, int seed, int columnX, int columnZ, ulong legacyFingerprint) {
        CountingGenerator generator = CreateGenerator(mode, seed);
        const uint firstBands = 0b10010101u;
        const uint allSections = (1u << TerrainColumn.SlicesCount) - 1;
        using TerrainColumn substrate = new(null, columnX, columnZ);
        using TerrainColumn whole = new(null, columnX, columnZ);
        using TerrainColumn split = new(null, columnX, columnZ);
        using TerrainColumn sparse = new(null, columnX, columnZ);
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            VoxelChunk section = new(new Point3(columnX, sectionY, columnZ));
            for (int z = 0; z < VoxelChunk.Size; z++) {
                for (int x = 0; x < VoxelChunk.Size; x++) {
                    int material = x < 6 ? Granite : x < 11 ? Basalt : Sandstone;
                    for (int y = 0; y < VoxelChunk.Size; y++) {
                        VoxelValue value = x < 6 && (x + y + z) % 11 == 0 ? s_packedGranite : new VoxelValue(material);
                        section.SetCell(x, y, z, value);
                    }
                }
            }
            substrate.WriteGeneratedSection(section);
            whole.WriteGeneratedSection(section.CreateSnapshot());
            split.WriteGeneratedSection(section.CreateSnapshot());
            if ((firstBands & (1u << sectionY)) != 0) {
                sparse.WriteGeneratedSection(section.CreateSnapshot());
            }
        }

        generator.GenerateMinerals(whole);
        Assert.Equal(9, generator.MountainSamples);
        generator.GenerateMinerals(split, firstBands);
        Assert.Equal(18, generator.MountainSamples);
        generator.GenerateMinerals(sparse, firstBands | (1u << 31));
        Assert.Equal(27, generator.MountainSamples);

        int changed = 0;
        ulong fingerprint = 14695981039346656037UL;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int sectionY = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            bool selected = (firstBands & (1u << sectionY)) != 0;
            long original = substrate.GetCellValueFast(index);
            long result = whole.GetCellValueFast(index);
            fingerprint = unchecked((fingerprint ^ (ulong)result) * 1099511628211UL);
            long expected = selected ? result : original;
            Assert.Equal(expected, split.GetCellValueFast(index));
            Assert.Equal(selected ? expected : 0L, sparse.GetCellValueFast(index));
            if (original == (long)s_packedGranite.Packed) {
                Assert.Equal(original, result);
            }
            if (selected && result != original) {
                changed++;
            }
        }
        Assert.True(changed > 0);
        Assert.Equal(legacyFingerprint, fingerprint);
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            if ((firstBands & (1u << sectionY)) == 0) {
                Assert.Null(sparse.GetStoredVoxelChunk(sectionY));
            }
        }

        generator.GenerateMinerals(split, allSections & ~firstBands);
        generator.GenerateMinerals(split, 1u << 31);
        generator.TGCavesAndPockets = false;
        generator.GenerateMinerals(split);
        Assert.Equal(36, generator.MountainSamples);
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            Assert.Equal(whole.GetCellValueFast(index), split.GetCellValueFast(index));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MineralGenerationSkipsOnlyUniformSectionsWithoutExactHost(bool graniteMissing) {
        CountingGenerator generator = CreateGenerator(TerrainGenerationMode.Continent, 71983, graniteMissing);
        const int columnX = -13;
        const int columnZ = 7;
        const int packedRockSection = 2;
        const int waterSection = 3;
        VoxelValue water = new(Water);
        using TerrainColumn column = new(null, columnX, columnZ);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(columnX, packedRockSection, columnZ), s_packedGranite));
        column.WriteGeneratedSection(new VoxelChunk(new Point3(columnX, waterSection, columnZ), water));

        generator.GenerateMinerals(column);

        int changedAir = 0;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int sectionY = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            long actual = column.GetCellValueFast(index);
            if (sectionY == packedRockSection) {
                Assert.Equal((long)s_packedGranite.Packed, actual);
            }
            else if (sectionY == waterSection) {
                Assert.Equal((long)water.Packed, actual);
            }
            else if (actual != 0L) {
                changedAir++;
            }
        }
        if (graniteMissing) {
            Assert.Equal(9, generator.MountainSamples);
            Assert.True(changedAir > 0);
        }
        else {
            Assert.Equal(0, generator.MountainSamples);
            Assert.Equal(0, changedAir);
        }
    }

    static CountingGenerator CreateGenerator(TerrainGenerationMode mode, int seed, bool graniteMissing = false) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        MaterialIds ids = new();
        if (graniteMissing) {
            ids.Remove("granite");
        }
        BlockRegistrySnapshot registry = new(empty.Blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(ids));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = mode;
        settings.TerrainRules.BiomeSize = 1f;
        settings.TerrainRules.IslandSize = new Vector2(400f);
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = seed, WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new CountingGenerator(terrain);
    }

    sealed class CountingGenerator(SubsystemTerrain terrain) : StandardTerrainGenerator(terrain) {
        public int MountainSamples { get; private set; }

        public override float CalculateMountainRangeFactor(float x, float z) {
            MountainSamples++;
            return base.CalculateMountainRangeFactor(x, z);
        }
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        public MaterialIds() {
            Add("granite", Granite);
            Add("basalt", Basalt);
            Add("sandstone", Sandstone);
            Add("coal_ore", 4);
            Add("coal", 5);
            Add("copper_ore", 6);
            Add("iron_ore", 7);
            Add("saltpeter_ore", 8);
            Add("sulphur_ore", 9);
            Add("diamond_ore", 10);
            Add("germanium_ore", 11);
            Add("water", Water);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
