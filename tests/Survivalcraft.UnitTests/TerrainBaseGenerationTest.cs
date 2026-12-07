using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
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

    [Fact]
    public void FluidPropagationFillsAbsentSectionsBelowASource() {
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainColumn column = new(null, 0, 0);
        long water = Terrain.MakeBlockValue(BaseMaterialIds.Water, 12, (1 << 17) | 3);
        long magma = Terrain.MakeBlockValue(BaseMaterialIds.Magma, 3, (1 << 17) | 5);
        long litAir = Terrain.MakeBlockValue(BuiltInBlocks.Air, 15, 1 << 17);
        column.SetCellValueFast(0, 50, 0, water);
        column.SetCellValueFast(1, 50, 0, magma);
        column.SetCellValueFast(0, 49, 0, litAir);
        column.SetCellValueFast(2, 49, 0, litAir);
        column.SetCellValueFast(0, 14, 0, BaseMaterialIds.Granite);

        generator.PropagateFluidsDownwards(column);

        Assert.Null(column.GetStoredVoxelChunk(4));
        Assert.Equal(0L, column.GetCellValueFast(0, 51, 0));
        Assert.Equal(water, column.GetCellValueFast(0, 50, 0));
        Assert.Equal(magma, column.GetCellValueFast(1, 50, 0));
        Assert.Equal(litAir, column.GetCellValueFast(2, 49, 0));
        Assert.Equal(0L, column.GetCellValueFast(0, 13, 0));
        Assert.Equal((long)BaseMaterialIds.Granite, column.GetCellValueFast(0, 14, 0));
        for (int y = 15; y < 50; y++) {
            Assert.Equal((long)BaseMaterialIds.Water, column.GetCellValueFast(0, y, 0));
            Assert.Equal((long)BaseMaterialIds.Magma, column.GetCellValueFast(1, y, 0));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FluidSurfacesFollowSectionBoundariesAndKeepFullData(bool storedAir) {
        const int fluidData = (1 << 17) | 3;
        const int fluidLight = 12;
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainColumn column = new(null, 0, 0);
        VoxelValue water = new(BaseMaterialIds.Water, fluidLight, fluidData);
        VoxelValue magma = new(BaseMaterialIds.Magma, fluidLight, fluidData);
        VoxelValue air = new(BuiltInBlocks.Air, fluidLight);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(0, 0, 0), new VoxelValue(BaseMaterialIds.Granite)));
        column.WriteGeneratedSection(new VoxelChunk(new Point3(0, 2, 0), magma));
        column.WriteGeneratedSection(new VoxelChunk(new Point3(0, 4, 0), water));
        if (storedAir) {
            column.WriteGeneratedSection(new VoxelChunk(new Point3(0, 3, 0), air));
        }
        column.SetCellValueFast(0, 30, 0, (long)water.Packed);
        column.SetCellValueFast(0, 29, 0, (long)water.Packed);
        Span<int> carry = stackalloc int[TerrainColumn.Size * TerrainColumn.Size + 1];
        carry.Clear();
        carry[0] = BaseMaterialIds.Magma;
        carry[^1] = -1;

        generator.UpdateFluidIsTop(column, 6, 79, carry);

        VoxelValue waterTop = new(BaseMaterialIds.Water, data: FluidBlock.SetIsTop(fluidData, true));
        VoxelValue magmaTop = new(BaseMaterialIds.Magma, data: FluidBlock.SetIsTop(fluidData, true));
        Assert.Equal((long)water.Packed, column.GetCellValueFast(0, 78, 0));
        Assert.Equal((long)waterTop.Packed, column.GetCellValueFast(1, 78, 0));
        Assert.Equal((long)water.Packed, column.GetCellValueFast(1, 79, 0));
        Assert.Equal(storedAir ? (long)air.Packed : 0, column.GetCellValueFast(0, 48, 0));
        Assert.Equal((long)magmaTop.Packed, column.GetCellValueFast(0, 47, 0));
        Assert.Equal((long)magma.Packed, column.GetCellValueFast(0, 46, 0));
        Assert.Equal((long)waterTop.Packed, column.GetCellValueFast(0, 30, 0));
        Assert.Equal((long)water.Packed, column.GetCellValueFast(0, 29, 0));
        foreach (int block in carry[..^1]) {
            Assert.Equal(BaseMaterialIds.Granite, block);
        }
        Assert.Equal(-1, carry[^1]);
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
        ImmutableArray<FluidBlock> fluidBlocks = empty.FluidBlocks.SetItem(BaseMaterialIds.Water, new WaterBlock())
            .SetItem(BaseMaterialIds.Magma, new MagmaBlock());
        BlockRegistrySnapshot registry = new(empty.Blocks, fluidBlocks, FrozenDictionary<string, int>.Empty,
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
        internal const int Water = 1;
        internal const int Granite = 3;
        internal const int Magma = 5;

        public BaseMaterialIds() {
            Add("water", Water);
            Add("sandstone", 2);
            Add("granite", Granite);
            Add("basalt", 4);
            Add("magma", Magma);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
