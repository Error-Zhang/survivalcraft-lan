using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainPackedColumnLoadingTest : IDisposable {
    const int Stone = 1;
    const int Water = 2;
    const int Filter = 3;
    const int LowerSection = 2;
    const int MiddleSection = 7;
    const int FilterSection = 8;
    const int ClearSection = 15;
    const uint RequestedSections = (1u << LowerSection) | (1u << MiddleSection);
    const uint AllSections = (1u << TerrainColumn.SlicesCount) - 1;

    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-packed-column-");

    [Theory]
    [InlineData(0)]
    [InlineData(VoxelValue.MaximumLight)]
    public void PackedLoadPreservesSkippedSectionsAndRelightsLikeCompleteLoad(int skyLight) {
        using TerrainColumn saved = new(null, -4, 6);
        PopulateColumn(saved);
        WriteColumn(saved);

        using TerrainColumn complete = new(null, saved.Coords.X, saved.Coords.Y);
        using TerrainColumn sparse = new(null, saved.Coords.X, saved.Coords.Y) { RequestedSectionMask = RequestedSections };
        using TerrainStore store = new(m_directory.FullName);
        Assert.True(store.TryLoadCompleteColumn(complete));
        Assert.True(store.TryLoadCompleteColumn(sparse));

        Assert.Equal(AllSections, complete.ResidentSectionMask);
        Assert.Equal(RequestedSections, sparse.ResidentSectionMask);
        Assert.Equal(AllSections, sparse.RestoredSectionMask);
        Assert.False(complete.UsesLocalSectionStreaming);
        Assert.True(sparse.UsesLocalSectionStreaming);
        Assert.Null(complete.ParkedSections);
        Assert.NotNull(sparse.ParkedSections);
        Assert.Equal(saved.GetShaftValueFast(1, 2), sparse.GetShaftValueFast(1, 2));
        Assert.Equal(3, sparse.GetTopHeightFast(1, 2));
        Assert.Equal(242, sparse.GetBottomHeightFast(1, 2));
        Assert.Equal(229, sparse.GetSunlightHeightFast(1, 2));

        Assert.True(sparse.ParkedSections.TryGetUniformValue(ClearSection, out VoxelValue clear));
        Assert.Equal(default, clear);
        Assert.Null(sparse.GetStoredVoxelChunk(FilterSection));
        Span<VoxelValue> filterShaft = stackalloc VoxelValue[VoxelChunk.Size];
        Assert.True(sparse.ParkedSections.TryCopyShaft(FilterSection, 1, 2, filterShaft));
        Assert.Equal(new VoxelValue(Water, 0, 0x3ABCD), filterShaft[12]);

        using BlockRegistryFixture registry = InstallLightingBlocks();
        using TerrainUpdater updater = CreateUpdater();
        updater.GenerateChunkSunLightAndHeight(complete, skyLight);
        updater.GenerateChunkSunLightAndHeight(sparse, skyLight);

        Assert.Equal(RequestedSections, sparse.ResidentSectionMask);
        Assert.Equal(143, complete.GetTopHeightFast(1, 2));
        Assert.Equal(16, complete.GetBottomHeightFast(1, 2));
        Assert.Equal(Math.Max(0, skyLight - 5), complete.GetCellLightFast(1, 127, 2));
        Assert.Equal(0, complete.GetCellLightFast(2, 127, 2));
        Assert.Equal(40, complete.GetBottomHeightFast(3, 2));
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int fullShaft = complete.GetShaftValueFast(x, z);
                Assert.Equal(fullShaft, sparse.GetShaftValueFast(x, z));
                Assert.Equal(saved.GetTemperatureFast(x, z), Terrain.ExtractTemperature(fullShaft));
                Assert.Equal(saved.GetHumidityFast(x, z), Terrain.ExtractHumidity(fullShaft));
            }
        }
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            if ((RequestedSections & (1u << sectionY)) != 0) {
                Assert.False(sparse.ParkedSections.TryRestore(sectionY, out _));
                AssertSectionEqual(complete, sparse.GetStoredVoxelChunk(sectionY), sectionY, clearLight: false);
            }
            else {
                Assert.Null(sparse.GetStoredVoxelChunk(sectionY));
                Assert.True(sparse.ParkedSections.TryRestore(sectionY, out VoxelChunk restored));
                AssertSectionEqual(saved, restored, sectionY, clearLight: true);
            }
        }
    }

    [Fact]
    public void CorruptUnrequestedSectionLeavesDestinationIntact() {
        using TerrainColumn saved = new(null, -4, 6);
        PopulateColumn(saved);
        WriteColumn(saved);
        Point3 corruptSection = new(saved.Coords.X, FilterSection, saved.Coords.Y);
        using (RegionFileStorage files = new(new TerrainRegionStorage(m_directory.FullName))) {
            files.Save(corruptSection, [0, 0]);
        }

        using TerrainColumn destination = new(null, saved.Coords.X, saved.Coords.Y) {
            RequestedSectionMask = RequestedSections,
            ResidentSectionMask = 1u << LowerSection,
            RestoredSectionMask = 0,
            UsesLocalSectionStreaming = true
        };
        VoxelSectionArchive existingArchive = new(destination.Coords, 0, TerrainColumn.SlicesCount);
        existingArchive.Park(ClearSection, null, new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight]);
        destination.ParkedSections = existingArchive;
        destination.SetShaftValueFast(1, 2, 123);
        long existingCell = Terrain.MakeBlockValue(Filter, 4, 17);
        destination.SetCellValueFast(1, 32, 2, existingCell);
        VoxelChunk existingSection = destination.GetStoredVoxelChunk(LowerSection);
        using TerrainStore store = new(m_directory.FullName);

        Assert.Throws<InvalidDataException>(() => store.TryLoadCompleteColumn(destination));

        Assert.Equal(123, destination.GetShaftValueFast(1, 2));
        Assert.Equal(existingCell, destination.GetCellValueFast(1, 32, 2));
        Assert.Same(existingSection, destination.GetStoredVoxelChunk(LowerSection));
        Assert.Same(existingArchive, destination.ParkedSections);
        Assert.Equal(1u << LowerSection, destination.ResidentSectionMask);
        Assert.Equal(0u, destination.RestoredSectionMask);
        Assert.False(destination.HasTerrainEdits);
    }

    static void PopulateColumn(TerrainColumn column) {
        Point2 coordinates = column.Coords;
        column.WriteGeneratedSection(new VoxelChunk(new Point3(coordinates.X, 0, coordinates.Y), new VoxelValue(Stone, 0, 11)));
        for (int y = 16; y < 40; y++) {
            column.SetCellValueFast(3, y, 2, Terrain.MakeBlockValue(Stone, 7, y));
        }
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                column.SetTemperatureFast(x, z, x);
                column.SetHumidityFast(x, z, z);
                column.SetTopHeightFast(x, z, (x & 1) == 0 ? 244 : 3);
                column.SetBottomHeightFast(x, z, 242);
                column.SetSunlightHeightFast(x, z, 229);

                // 交错方块使暂存区段走游程索引读取。
                if (((x + z) & 1) == 0) {
                    column.SetCellValueFast(x, 141, z, Terrain.MakeBlockValue(Filter, 11, 0x20000 + x + z * TerrainColumn.Size));
                }
            }
        }
        column.SetCellValueFast(1, 140, 2, Terrain.MakeBlockValue(Water, 9, 0x3ABCD));
        column.SetCellValueFast(1, 143, 2, Terrain.MakeBlockValue(Filter, 5, 0x25678));
        column.SetCellValueFast(2, 145, 2, Terrain.MakeBlockValue(Stone, 8, 45));
        column.SetCellValueFast(1, 126, 2, Terrain.MakeBlockValue(BuiltInBlocks.Air, 6, 29));
    }

    static void AssertSectionEqual(TerrainColumn expected, VoxelChunk actual, int sectionY, bool clearLight) {
        int firstY = sectionY * VoxelChunk.Size;
        for (int z = 0; z < VoxelChunk.Size; z++) {
            for (int x = 0; x < VoxelChunk.Size; x++) {
                for (int y = 0; y < VoxelChunk.Size; y++) {
                    long value = expected.GetCellValueFast(x, firstY + y, z);
                    if (clearLight) {
                        value = Terrain.ReplaceLight(value, 0);
                    }
                    Assert.Equal(value, (long)(actual?.GetCell(x, y, z).Packed ?? 0));
                }
            }
        }
    }

    void WriteColumn(TerrainColumn column) {
        using TerrainStore store = new(m_directory.FullName);
        store.SaveChunkData(column);
    }

    static BlockRegistryFixture InstallLightingBlocks() {
        const string properties = """
            air:
              Appearance:
                IsTransparent: true
            water:
              Appearance:
                IsTransparent: true
              Lighting:
                LightAttenuation: 2
            filter:
              Appearance:
                IsTransparent: true
              Lighting:
                LightAttenuation: 3
            """;
        YamlBlockDefinition[] definitions = YamlBlockDefinition.Read(properties, "test", "terrain", 0).ToArray();
        AirBlock air = new();
        WaterBlock water = new();
        CubeBlock filter = new();
        ApplyProperties(definitions[0], air);
        ApplyProperties(definitions[1], water);
        ApplyProperties(definitions[2], filter);
        return BlockRegistryFixture.Install((BuiltInBlocks.Air, air), (Stone, new CubeBlock()), (Water, water), (Filter, filter));
    }

    static void ApplyProperties(YamlBlockDefinition definition, Block block) => definition.Apply(block, ["terrain"],
        new YamlCraftingRecipes(), new YamlBlockDrops(_ => 0), new YamlEggTypes(), FrozenDictionary<string, Type>.Empty);

    static TerrainUpdater CreateUpdater() {
        BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new TerrainUpdater(terrain);
    }

    public void Dispose() => m_directory.Delete(recursive: true);
}
