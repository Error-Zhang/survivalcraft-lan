using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class FlatTerrainSectionGenerationTest {
    const int Water = 1;
    const int Grass = 2;
    const int Dirt = 3;
    const int Bedrock = 4;

    [Fact]
    public void GeneratesArbitraryHeightsInAnyOrderWithMatchingClimateAndFluidSurface() {
        using Terrain model = new();
        (SubsystemTerrain terrain, FlatTerrainGenerator generator) = CreateFlatTerrain(model);
        Point2 column = new(-13, -13);
        VoxelChunk upper = generator.GenerateSection(new Point3(column.X, 2, column.Y));
        VoxelChunk lower = generator.GenerateSection(new Point3(column.X, 1, column.Y));
        VoxelChunk baseSection = generator.GenerateSection(new Point3(column.X, 0, column.Y));
        Assert.Null(generator.GenerateSection(new Point3(column.X, 9, column.Y)));
        Assert.Equal(Water, lower.GetCell(0, 15, 0).BlockId);
        Assert.False(FluidBlock.GetIsTop(lower.GetCell(0, 15, 0).Data));
        Assert.Equal(Water, upper.GetCell(0, 0, 0).BlockId);
        Assert.True(FluidBlock.GetIsTop(upper.GetCell(0, 0, 0).Data));
        Assert.Equal(Bedrock, baseSection.GetCell(0, 0, 0).BlockId);

        using TerrainColumn whole = new(terrain.Terrain, column.X, column.Y);
        using TerrainColumn metadata = new(terrain.Terrain, column.X, column.Y);
        using TerrainColumn selected = new(terrain.Terrain, column.X, column.Y);
        selected.SetCellValueFast(0, 0, 0, Terrain.MakeBlockValue(1024));
        generator.GenerateColumnMetadata(metadata);
        generator.GenerateColumnMetadata(whole);
        generator.GenerateSections(whole, (1u << TerrainColumn.SlicesCount) - 1);
        generator.GenerateSections(selected, (1u << 1) | (1u << 2) | (1u << 9));

        Assert.Equal(32, metadata.GetTopHeightFast(0, 0));
        Assert.Equal(2, metadata.GetBottomHeightFast(0, 0));
        Assert.Equal(2, metadata.GetSunlightHeightFast(0, 0));
        Assert.Equal(32, metadata.GetTopHeightFast(10, 10));
        Assert.Equal(30, metadata.GetBottomHeightFast(10, 10));
        Assert.Equal(30, metadata.GetSunlightHeightFast(10, 10));
        Assert.Equal(1024, selected.GetCellContentsFast(0, 0, 0));
        Assert.Equal(0, selected.GetCellContentsFast(0, 9 * VoxelChunk.Size, 0));

        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                Assert.Equal(14, metadata.GetTemperatureFast(x, z));
                Assert.Equal(8, metadata.GetHumidityFast(x, z));
                Assert.Equal(metadata.GetShaftValueFast(x, z), whole.GetShaftValueFast(x, z));
                for (int y = 0; y < VoxelChunk.Size; y++) {
                    Assert.Equal((long)baseSection.GetCell(x, y, z).Packed, whole.GetCellValueFast(x, y, z));
                    Assert.Equal((long)lower.GetCell(x, y, z).Packed, whole.GetCellValueFast(x, VoxelChunk.Size + y, z));
                    Assert.Equal((long)upper.GetCell(x, y, z).Packed, whole.GetCellValueFast(x, 2 * VoxelChunk.Size + y, z));
                    Assert.Equal(whole.GetCellValueFast(x, VoxelChunk.Size + y, z), selected.GetCellValueFast(x, VoxelChunk.Size + y, z));
                    Assert.Equal(whole.GetCellValueFast(x, 2 * VoxelChunk.Size + y, z), selected.GetCellValueFast(x, 2 * VoxelChunk.Size + y, z));
                }
            }
        }
    }

    [Fact]
    public void FirstLocalLoadWithoutMetadataRestoresSavedSectionsAndGeneratesOnlyMissingSections() {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("scdev-flat-first-load-");
        try {
            using Terrain model = new();
            (SubsystemTerrain terrain, FlatTerrainGenerator generator) = CreateFlatTerrain(model);
            using TerrainStore serializer = new(directory.FullName);
            TerrainUpdater updater = CreateUpdater(terrain, generator, serializer);
            try {
                TerrainColumn column = model.AllocateColumn(-13, -13);
                const uint generated = (1u << 1) | (1u << 9);
                const uint restored = (1u << 0) | (1u << 2);
                column.RequestedSectionMask = generated | restored;
                VoxelChunk edited = new(new Point3(-13, 0, -13));
                VoxelValue edit = new(Grass, data: 27);
                edited.SetCell(0, 7, 0, edit);
                serializer.SaveSection(edited.Coordinates, edited);
                serializer.SaveSection(new Point3(-13, 2, -13), null);

                using TerrainColumn expected = new(model, -13, -13);
                generator.GenerateColumnMetadata(expected);
                generator.GenerateSections(expected, generated);

                updater.UpdateChunkSingleStep(column, 0);

                Assert.Equal(TerrainColumnState.InvalidLight, column.ThreadState);
                Assert.Equal(generated | restored, column.ResidentSectionMask);
                Assert.Equal(restored, column.RestoredSectionMask);
                Assert.Equal((long)edit.Packed, column.GetCellValueFast(0, 7, 0));
                Assert.Null(column.GetStoredVoxelChunk(2));
                Assert.Null(column.GetStoredVoxelChunk(9));
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    for (int x = 0; x < TerrainColumn.Size; x++) {
                        Assert.Equal(expected.GetShaftValueFast(x, z), column.GetShaftValueFast(x, z));
                        for (int y = VoxelChunk.Size; y < 2 * VoxelChunk.Size; y++) {
                            Assert.Equal(expected.GetCellValueFast(x, y, z), column.GetCellValueFast(x, y, z));
                        }
                    }
                }
            }
            finally {
                updater.Dispose();
            }
        }
        finally {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void FlatColumnKeepsExactTopsWhenOpenedAndWhenTheHighestBlockIsRemovedBeforeEviction() {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("scdev-flat-shaft-top-");
        try {
            using Terrain model = new();
            (SubsystemTerrain terrain, FlatTerrainGenerator generator) = CreateFlatTerrain(model);
            using TerrainStore serializer = new(directory.FullName);
            TerrainUpdater updater = CreateUpdater(terrain, generator, serializer);

            try {
                TerrainColumn column = model.AllocateColumn(-13, -13);
                generator.GenerateColumnMetadata(column);
                column.SetTopHeightFast(0, 0, 251);
                serializer.SaveColumnMetadata(column);
                serializer.SaveSection(new Point3(-13, 2, -13), null);
                VoxelChunk highEdit = new(new Point3(-13, 15, -13));
                highEdit.SetCell(0, 1, 0, new VoxelValue(Grass));
                serializer.SaveSection(highEdit.Coordinates, highEdit);
                column.RequestedSectionMask = 1u << 8;

                updater.UpdateChunkSingleStep(column, 0);

                Assert.Equal(TerrainColumnState.InvalidLight, column.ThreadState);
                Assert.Equal(241, column.GetTopHeightFast(0, 0));
                Assert.Equal(31, column.GetTopHeightFast(1, 0));
                Assert.Equal(14, column.GetTemperatureFast(0, 0));
                Assert.Equal(1u << 8, column.ResidentSectionMask);
                Assert.Null(column.GetStoredVoxelChunk(2));
                Assert.Null(column.GetStoredVoxelChunk(15));

                column.RequestedSectionMask = 1u << 15;
                column.ThreadState = TerrainColumnState.NotLoaded;
                updater.UpdateChunkSingleStep(column, 0);
                terrain.ChangeCell(column.Origin.X, 241, column.Origin.Y, 0);
                Assert.Equal(241, column.GetTopHeightFast(0, 0));

                column.RequestedSectionMask = 1u << 8;
                column.ThreadState = TerrainColumnState.NotLoaded;
                updater.UpdateChunkSingleStep(column, 0);

                Assert.Equal(31, column.GetTopHeightFast(0, 0));
                Assert.Equal(1u << 8, column.ResidentSectionMask);
                Assert.Null(column.GetStoredVoxelChunk(15));
                Assert.True(serializer.TryLoadSection(highEdit.Coordinates, out VoxelChunk saved));
                Assert.Null(saved);
            }
            finally {
                updater.Dispose();
            }
        }
        finally {
            directory.Delete(recursive: true);
        }
    }

    private static TerrainUpdater CreateUpdater(SubsystemTerrain terrain, FlatTerrainGenerator generator, TerrainStore serializer) {
        terrain.TerrainSerializer = serializer;
        terrain.Project.RegisterSubsystem(new SubsystemSky());
        terrain.Project.RegisterSubsystem(new SubsystemSeasons());
        terrain.Project.RegisterSubsystem(new SubsystemBlockBehaviors());
        terrain.Project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        typeof(SubsystemTerrain).GetProperty(nameof(SubsystemTerrain.TerrainContentsGenerator))!.SetValue(terrain, generator);
        TerrainUpdater updater = new(terrain);
        terrain.TerrainUpdater = updater;
        return updater;
    }

    private static (SubsystemTerrain Terrain, FlatTerrainGenerator Generator) CreateFlatTerrain(Terrain model) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        WaterBlock water = new TransparentWaterBlock();
        ImmutableArray<FluidBlock> fluids = empty.FluidBlocks.SetItem(Water, water);
        BlockRegistrySnapshot registry = new(
            empty.Blocks.SetItem(Water, water), fluids, FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty,
            empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex,
            empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new FlatMaterialIds())
        );
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.FlatContinent;
        settings.TerrainRules.TerrainLevel = 29;
        settings.TerrainRules.TerrainBlockIndex = Grass;
        settings.TerrainRules.TerrainOceanBlockIndex = Water;
        settings.TerrainRules.SeaLevelOffset = 3;
        settings.TerrainRules.HumidityOffset = -4;
        settings.TerrainRules.TemperatureOffset = 2;
        settings.TerrainRules.ShoreRoughness = 0f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = 7182, WorldSettings = settings });
        SubsystemTerrain terrain = new SubsystemTestTerrain { m_project = project, Terrain = model };
        terrain.BindDependencies();
        return (terrain, new FlatTerrainGenerator(terrain));
    }

    private sealed class SubsystemTestTerrain : SubsystemTerrain {
        public override void ChangeCellToBehavior(int x, int y, int z, long oldValue, long newValue, MovingBlock movingBlock) { }
    }

    sealed class TransparentWaterBlock : WaterBlock {
        public override bool IsTransparent_(long value) => true;
    }

    sealed class FlatMaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        public FlatMaterialIds() {
            Add("water", Water);
            Add("grass", Grass);
            Add("dirt", Dirt);
            Add("bedrock", Bedrock);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
