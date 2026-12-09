using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainSimpleColdSectionTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-simple-cold-section-");

    [Fact]
    public void UpdaterGeneratesColdWindowAndRestoresItWhenDemandMoves() {
        const int initialSection = 5;
        const int nextSection = 2;
        using Terrain terrain = new();
        using TerrainStore store = new(m_directory.FullName);
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainUpdater updater = CreateUpdater(terrain, store, generator);
        using TerrainColumn column = new(terrain, -13, 7) { RequestedSectionMask = 1u << initialSection };

        updater.UpdateChunkSingleStep(column, 0);

        Assert.Equal(TerrainColumnState.InvalidLight, column.ThreadState);
        Assert.True(column.UsesLocalSectionStreaming);
        Assert.False(column.IsLoaded);
        Assert.False(column.HasTerrainEdits);
        Assert.Equal(1u << initialSection, column.ResidentSectionMask);
        Assert.Equal(0u, column.RestoredSectionMask);
        Assert.False(store.TryLoadColumnMetadata(column));
        VoxelSectionArchive archive = column.ParkedSections;
        Assert.NotNull(archive);
        Assert.False(archive.TryRestore(initialSection, out _));
        Assert.NotNull(column.GetStoredVoxelChunk(initialSection));
        Assert.Null(column.GetStoredVoxelChunk(nextSection));
        Assert.True(archive.TryRestore(nextSection, out VoxelChunk next));
        Assert.NotNull(next);

        // 需求改到另一高度后，更新线程从 NotLoaded 重新挂载相应区段。
        generator.ChunkGenerationStep3[3].GenerateAction = _ => throw new InvalidOperationException("不应重新生成暂存区段。");
        column.RequestedSectionMask = 1u << nextSection;
        column.ThreadState = TerrainColumnState.NotLoaded;
        updater.UpdateChunkSingleStep(column, 0);

        Assert.Equal(TerrainColumnState.InvalidLight, column.ThreadState);
        Assert.Same(archive, column.ParkedSections);
        Assert.Equal(1u << nextSection, column.ResidentSectionMask);
        Assert.Equal(0u, column.RestoredSectionMask);
        Assert.False(archive.TryRestore(nextSection, out _));
        Assert.Null(column.GetStoredVoxelChunk(initialSection));
        Assert.True(archive.TryRestore(initialSection, out VoxelChunk parkedInitial));
        Assert.NotNull(parkedInitial);
        VoxelChunk restored = column.GetStoredVoxelChunk(nextSection);
        Assert.NotNull(restored);
        for (int index = 0; index < VoxelChunk.CellCount; index++) {
            Assert.Equal(next.GetCell(index), restored.GetCell(index));
        }
    }

    [Fact]
    public void UpdaterUsesNormalGenerationAndReappliesPartialSave() {
        const int savedSection = 0;
        const uint requested = 1u << 5;
        using Terrain terrain = new();
        using TerrainStore store = new(m_directory.FullName);
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainUpdater updater = CreateUpdater(terrain, store, generator);
        using TerrainColumn column = new(terrain, -13, 7) { RequestedSectionMask = requested };
        using TerrainColumn saved = new(null, column.Coords.X, column.Coords.Y);
        const int savedShaft = 123;
        VoxelValue savedCell = new(7, 0, VoxelValue.MaximumData);
        saved.SetShaftValueFast(0, 0, savedShaft);
        saved.SetCellValueFast(0, 0, 0, (long)savedCell.Packed);
        store.SaveColumnMetadata(saved);
        store.SaveSection(new Point3(column.Coords.X, savedSection, column.Coords.Y), saved.GetStoredVoxelChunk(savedSection));

        TerrainColumnState[] states = [
            TerrainColumnState.InvalidContents1,
            TerrainColumnState.InvalidContents2,
            TerrainColumnState.InvalidContents3,
            TerrainColumnState.InvalidContents4,
            TerrainColumnState.InvalidLight
        ];
        foreach (TerrainColumnState state in states) {
            updater.UpdateChunkSingleStep(column, 0);
            Assert.Equal(state, column.ThreadState);
            Assert.Null(column.ParkedSections);
        }

        Assert.False(column.IsLoaded);
        Assert.False(column.UsesLocalSectionStreaming);
        Assert.True(column.HasTerrainEdits);
        Assert.Equal(1u << savedSection, column.RestoredSectionMask);
        Assert.Equal(savedShaft, column.GetShaftValueFast(0, 0));
        Assert.Equal((long)savedCell.Packed, column.GetCellValueFast(0, 0, 0));
        Assert.Equal(0L, column.GetCellValueFast(1, 0, 0));
        Assert.NotNull(column.GetStoredVoxelChunk(5));
    }
    [Theory]
    [InlineData(71983, -13, 7, (1u << 5) | (1u << 15))]
    [InlineData(-32650, 4, -6, (1u << 1) | (1u << 4))]
    public void ColdSectionsAndTheirArchiveMatchOriginalFourPasses(int seed, int x, int z, uint requested) {
        StandardTerrainGenerator generator = CreateGenerator(seed);
        using TerrainColumn original = new(null, x, z);
        using TerrainColumn partial = new(null, x, z);

        generator.GenerateChunkContentsPass1(original);
        generator.GenerateChunkContentsPass2(original);
        generator.GenerateChunkContentsPass3(original);
        generator.GenerateChunkContentsPass4(original);

        byte[] scratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
        Assert.True(generator.TryGenerateSimpleSections(partial, requested, scratch, out VoxelSectionArchive archive));
        Assert.Equal(original.ShaftValues.ToArray(), partial.ShaftValues.ToArray());
        Assert.Equal(13, original.GetCellContentsFast(0, 0, 0));
        Assert.True(archive.TryGetUniformValue(2, out VoxelValue lowerRock));
        Assert.Equal(3, lowerRock.BlockId);
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            bool resident = (requested & (1u << sectionY)) != 0;
            VoxelChunk actual = partial.GetStoredVoxelChunk(sectionY);
            if (!resident) {
                Assert.Null(actual);
                Assert.True(archive.TryRestore(sectionY, out actual));
            }
            else {
                Assert.False(archive.TryRestore(sectionY, out _));
            }
            VoxelChunk expected = original.GetStoredVoxelChunk(sectionY);
            for (int index = 0; index < VoxelChunk.CellCount; index++) {
                Assert.Equal(expected?.GetCell(index) ?? default, actual?.GetCell(index) ?? default);
            }
        }
    }

    [Fact]
    public void CustomizedStagesAndCrossSectionFeaturesUseFullColumnGeneration() {
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainColumn column = new(null, -13, 7);
        byte[] scratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
        const uint requested = 1u << 5;

        generator.TGCavesAndPockets = true;
        Assert.False(generator.TryGenerateSimpleSections(column, requested, scratch, out _));
        generator.TGCavesAndPockets = false;
        generator.TGExtras = true;
        Assert.False(generator.TryGenerateSimpleSections(column, requested, scratch, out _));
        generator.TGExtras = false;
        generator.ChunkGenerationStep3[3].GenerateAction = _ => throw new InvalidOperationException();
        Assert.False(generator.TryGenerateSimpleSections(column, requested, scratch, out _));
    }

    static StandardTerrainGenerator CreateGenerator(int seed) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        MaterialIds ids = new() {
            ["sandstone"] = 1, ["granite"] = 2, ["basalt"] = 3, ["water"] = 4, ["sand"] = 5, ["gravel"] = 6,
            ["dirt"] = 7, ["clay"] = 8, ["limestone"] = 9, ["ice"] = 10, ["snow"] = 11, ["cairn"] = 12, ["bedrock"] = 13
        };
        AirBlock air = new();
        WaterBlock water = new();
        const string properties = """
            test:
              Appearance:
                IsTransparent: true
            """;
        YamlBlockDefinition definition = YamlBlockDefinition.Read(properties, "test", "terrain", 0).Single();
        YamlCraftingRecipes recipes = new();
        YamlBlockDrops drops = new(_ => 0);
        YamlEggTypes eggs = new();
        definition.Apply(air, ["terrain"], recipes, drops, eggs, FrozenDictionary<string, Type>.Empty);
        definition.Apply(water, ["terrain"], recipes, drops, eggs, FrozenDictionary<string, Type>.Empty);
        var blocks = empty.Blocks.SetItem(BuiltInBlocks.Air, air).SetItem(ids["water"], water);
        foreach (int id in ids.Values.Where(id => id != ids["water"])) {
            blocks = blocks.SetItem(id, new CubeBlock());
        }
        BlockRegistrySnapshot registry = new(blocks, empty.FluidBlocks.SetItem(ids["water"], water),
            FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
            new BuiltInBlocks.Indices(ids));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = seed, WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new StandardTerrainGenerator(terrain) { TGCavesAndPockets = false, TGExtras = false, TGDensityBias = 180f };
    }

    static TerrainUpdater CreateUpdater(Terrain terrain, TerrainStore store, StandardTerrainGenerator generator) {
        SubsystemTerrain subsystem = generator.m_subsystemTerrain;
        subsystem.Terrain = terrain;
        subsystem.TerrainSerializer = store;
        typeof(SubsystemTerrain).GetProperty(nameof(SubsystemTerrain.TerrainContentsGenerator))!
            .SetValue(subsystem, generator);
        var project = subsystem.Project;
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        return new TerrainUpdater(subsystem);
    }

    public void Dispose() => m_directory.Delete(recursive: true);

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
