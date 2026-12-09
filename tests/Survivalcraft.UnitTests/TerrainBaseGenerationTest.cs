using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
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
    public void OpeningAnotherWorldKeepsLocalTerrainSettings() {
        StandardTerrainGenerator first = CreateGenerator(71983);
        first.TGMountainsDetailFreq = 0.02f;
        first.TGMountainsDetailOctaves = 2;
        first.TGMountainsDetailPersistence = 0.25f;
        first.TGSurfaceMultiplier = 5f;
        Point2 column = new(-13, 7);
        ulong before = GenerateFingerprint(first, column);

        StandardTerrainGenerator second = CreateGenerator(71983);

        Assert.Equal(2, first.TGMountainsDetailOctaves);
        Assert.Equal(5f, first.TGSurfaceMultiplier);
        Assert.Equal(3, second.TGMountainsDetailOctaves);
        Assert.Equal(2f, second.TGSurfaceMultiplier);
        Assert.Equal(before, GenerateFingerprint(first, column));
    }

    [Fact]
    public void CompiledBrushesAreSharedWithinARegistryAndUseEachWorldsBlockIds() {
        const int seed = 71983;
        const int idOffset = 100;
        StandardTerrainGenerator first = CreateGenerator(seed);
        BlockRegistrySnapshot registry = first.m_subsystemTerrain.RuntimeServices.BlockRegistry;
        StandardTerrainGenerator shared = CreateGenerator(seed, registry: registry);
        StandardTerrainGenerator remapped = CreateGenerator(seed, idOffset: idOffset);
        FieldInfo library = typeof(StandardTerrainGenerator).GetField("m_brushes", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.Same(library.GetValue(first), library.GetValue(shared));
        Assert.NotSame(library.GetValue(first), library.GetValue(remapped));

        using TerrainColumn originalColumn = new(null, -13, 7);
        using TerrainColumn remappedColumn = new(null, -13, 7);
        first.GenerateChunkContentsPass1(originalColumn);
        first.GenerateChunkContentsPass2(originalColumn);
        remapped.GenerateChunkContentsPass1(remappedColumn);
        remapped.GenerateChunkContentsPass2(remappedColumn);

        ulong originalBase = GetFingerprint(originalColumn);
        remapped.GeneratePockets(remappedColumn);
        first.GeneratePockets(originalColumn);
        Assert.NotEqual(originalBase, GetFingerprint(originalColumn));
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            long value = originalColumn.GetCellValueFast(index);
            int block = Terrain.ExtractContents(value);
            long expected = block == BuiltInBlocks.Air ? value : Terrain.ReplaceContents(value, block + idOffset);
            Assert.Equal(expected, remappedColumn.GetCellValueFast(index));
        }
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

    [Fact]
    public void MaskedFluidPropagationCarriesThroughUnselectedAirAndStopsAtUnselectedSolid() {
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainColumn original = new(null, 0, 0);
        using TerrainColumn whole = new(null, 0, 0);
        using TerrainColumn masked = new(null, 0, 0);
        const uint selectedSections = (1u << 2) | 1u;
        long water = Terrain.MakeBlockValue(BaseMaterialIds.Water, 12, 1 << 17);
        long magma = Terrain.MakeBlockValue(BaseMaterialIds.Magma, 3, 1 << 18);
        foreach (TerrainColumn column in new[] { original, whole, masked }) {
            column.SetCellValueFast(0, 83, 0, water);
            column.SetCellValueFast(1, 83, 0, water);
            column.SetCellValueFast(2, 83, 0, water);
            column.SetCellValueFast(0, 24, 0, magma);
            column.SetCellValueFast(1, 31, 0, BaseMaterialIds.Granite);
            column.SetCellValueFast(0, 45, 0, Terrain.MakeBlockValue(BuiltInBlocks.Air, 15, 1 << 17));
        }

        generator.PropagateFluidsDownwards(whole);
        generator.PropagateFluidsDownwards(masked, selectedSections | (1u << 31));

        AssertMaskedCellsMatch(original, whole, masked, selectedSections);
        Assert.Equal((long)BaseMaterialIds.Magma, masked.GetCellValueFast(0, 15, 0));
        Assert.Equal(0L, masked.GetCellValueFast(1, 15, 0));
        Assert.Equal((long)BaseMaterialIds.Water, masked.GetCellValueFast(2, 15, 0));
        Assert.Equal((long)BaseMaterialIds.Water, masked.GetCellValueFast(0, 45, 0));
        Assert.Null(masked.GetStoredVoxelChunk(3));
        Assert.Null(masked.GetStoredVoxelChunk(4));
    }

    [Fact]
    public void FluidCarrySurvivesSkippedBandsAndStopsAtUniformSolid() {
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainColumn whole = new(null, -2, 3);
        using TerrainColumn staged = new(null, -2, 3);
        VoxelValue water = new(BaseMaterialIds.Water, 8, 1 << 17);
        VoxelValue air = new(BuiltInBlocks.Air, 12, 3);
        VoxelValue rock = new(BaseMaterialIds.Granite, 0, 9);
        long magma = Terrain.MakeBlockValue(BaseMaterialIds.Magma, 11, 1 << 16);
        foreach (TerrainColumn column in new[] { whole, staged }) {
            column.WriteGeneratedSection(new VoxelChunk(new Point3(-2, 5, 3), water));
            column.WriteGeneratedSection(new VoxelChunk(new Point3(-2, 4, 3), air));
            column.WriteGeneratedSection(new VoxelChunk(new Point3(-2, 2, 3), rock));
            column.SetCellValueFast(1, 60, 0, magma);
        }

        const uint selected = (1u << 3) | (1u << 1);
        generator.PropagateFluidsDownwards(whole, selected);
        Span<int> carry = stackalloc int[TerrainColumn.Size * TerrainColumn.Size + 1];
        carry.Clear();
        carry[^1] = -1;
        generator.PropagateFluidsDownwards(staged, 4, 6, carry, selected);
        foreach (int block in carry[..^1]) {
            Assert.Equal(BaseMaterialIds.Water, block);
        }
        generator.PropagateFluidsDownwards(staged, 3, 4, carry, selected);
        Assert.Equal(BaseMaterialIds.Water, carry[0]);
        Assert.Equal(BaseMaterialIds.Magma, carry[1]);
        generator.PropagateFluidsDownwards(staged, 1, 3, carry, selected);
        foreach (int block in carry[..^1]) {
            Assert.Equal(BuiltInBlocks.Air, block);
        }
        Assert.Equal(-1, carry[^1]);
        Assert.Equal((long)water.Packed, staged.GetCellValueFast(0, 80, 0));
        Assert.Equal((long)air.Packed, staged.GetCellValueFast(0, 64, 0));
        Assert.Equal(magma, staged.GetCellValueFast(1, 60, 0));
        Assert.Equal((long)BaseMaterialIds.Magma, staged.GetCellValueFast(1, 48, 0));
        Assert.Equal((long)rock.Packed, staged.GetCellValueFast(0, 47, 0));
        Assert.Null(staged.GetStoredVoxelChunk(1));
        Assert.Equal(GetFingerprint(whole), GetFingerprint(staged));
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

    [Fact]
    public void MaskedFluidTopUsesExactlyTheCellAboveWithoutWritingSkippedSections() {
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainColumn original = new(null, 0, 0);
        using TerrainColumn whole = new(null, 0, 0);
        using TerrainColumn masked = new(null, 0, 0);
        const uint selectedSections = (1u << 2) | 1u;
        const int data = 1 << 18;
        long water = Terrain.MakeBlockValue(BaseMaterialIds.Water, 12, data);
        long magma = Terrain.MakeBlockValue(BaseMaterialIds.Magma, 3, data);
        foreach (TerrainColumn column in new[] { original, whole, masked }) {
            column.SetCellValueFast(0, 47, 0, water);
            column.SetCellValueFast(0, 49, 0, magma);
            column.SetCellValueFast(1, 47, 0, magma);
            column.SetCellValueFast(1, 48, 0, water);
            column.SetCellValueFast(0, 15, 0, water);
            column.SetCellValueFast(1, 15, 0, water);
            column.SetCellValueFast(1, 16, 0, magma);
        }

        generator.UpdateFluidIsTop(whole);
        generator.UpdateFluidIsTop(masked, selectedSections);

        AssertMaskedCellsMatch(original, whole, masked, selectedSections);
        long waterTop = Terrain.MakeBlockValue(BaseMaterialIds.Water, 0, FluidBlock.SetIsTop(data, true));
        Assert.Equal(waterTop, masked.GetCellValueFast(0, 47, 0));
        Assert.Equal(magma, masked.GetCellValueFast(1, 47, 0));
        Assert.Equal(waterTop, masked.GetCellValueFast(0, 15, 0));
        Assert.Equal(water, masked.GetCellValueFast(1, 15, 0));
        Assert.Equal(magma, masked.GetCellValueFast(1, 16, 0));
        Assert.Equal(water, masked.GetCellValueFast(1, 48, 0));
    }

    static void AssertMaskedCellsMatch(TerrainColumn original, TerrainColumn whole, TerrainColumn masked, uint sectionMask) {
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            int sectionY = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            long expected = (sectionMask & (1u << sectionY)) != 0 ? whole.GetCellValueFast(index) : original.GetCellValueFast(index);
            Assert.Equal(expected, masked.GetCellValueFast(index));
        }
    }

    [Theory]
    [InlineData(TerrainGenerationMode.Continent, 71983, -13, 7, 0x44D33339DC08861CUL)]
    [InlineData(TerrainGenerationMode.Continent, -32650, 4, -6, 0x5F75C72D9B415603UL)]
    [InlineData(TerrainGenerationMode.Island, 9201, -10, -10, 0x6D53F798569EEE75UL)]
    public void PocketGenerationMatchesLegacyColumnAcrossUnorderedHeightBands(
        TerrainGenerationMode mode, int seed, int columnX, int columnZ, ulong legacyFingerprint) {
        StandardTerrainGenerator generator = CreateGenerator(seed, mode);
        using TerrainColumn whole = new(null, columnX, columnZ);
        using TerrainColumn split = new(null, columnX, columnZ);
        using TerrainColumn selectedOnly = new(null, columnX, columnZ);
        const uint firstBands = 0b10010110u;
        uint remaining = ((1u << TerrainColumn.SlicesCount) - 1) & ~firstBands;
        generator.GenerateChunkContentsPass1(whole);
        generator.GenerateChunkContentsPass2(whole);
        generator.GenerateCaves(whole);
        for (int y = 0; y < TerrainColumn.SlicesCount; y++) {
            if (whole.GetStoredVoxelChunk(y) is VoxelChunk section) {
                split.WriteGeneratedSection(section.CreateSnapshot());
                if ((firstBands & (1u << y)) != 0) {
                    selectedOnly.WriteGeneratedSection(section.CreateSnapshot());
                }
            }
        }
        long[] substrate = new long[TerrainColumn.CellCount];
        for (int index = 0; index < substrate.Length; index++) {
            substrate[index] = whole.GetCellValueFast(index);
        }

        generator.GeneratePockets(whole);
        Assert.Equal(legacyFingerprint, GetFingerprint(whole));
        generator.GeneratePockets(split, firstBands);
        generator.GeneratePockets(selectedOnly, firstBands | (1u << 31));

        int changed = 0;
        for (int index = 0; index < substrate.Length; index++) {
            int sectionY = (index & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            bool selected = (firstBands & (1u << sectionY)) != 0;
            long expected = selected ? whole.GetCellValueFast(index) : substrate[index];
            Assert.Equal(expected, split.GetCellValueFast(index));
            Assert.Equal(selected ? expected : 0L, selectedOnly.GetCellValueFast(index));
            if (selected && expected != substrate[index]) {
                changed++;
            }
        }
        Assert.True(changed > 0);
        for (int y = 0; y < TerrainColumn.SlicesCount; y++) {
            if ((firstBands & (1u << y)) == 0) {
                Assert.Null(selectedOnly.GetStoredVoxelChunk(y));
            }
        }

        generator.GeneratePockets(split, remaining);

        for (int index = 0; index < substrate.Length; index++) {
            Assert.Equal(whole.GetCellValueFast(index), split.GetCellValueFast(index));
        }
    }

    [Fact]
    public void PocketGenerationSkipsEmptyAndDisabledMasks() {
        StandardTerrainGenerator generator = CreateGenerator(71983);
        using TerrainColumn column = new(null, -13, 7);
        generator.GenerateChunkContentsPass1(column);
        generator.GenerateChunkContentsPass2(column);
        ulong before = GetFingerprint(column);

        generator.GeneratePockets(column, 0);
        generator.GeneratePockets(column, 1u << 31);
        Assert.Equal(before, GetFingerprint(column));

        generator.TGCavesAndPockets = false;
        generator.GeneratePockets(column);
        Assert.Equal(before, GetFingerprint(column));
    }

    [Fact]
    public void CaveGenerationUsesTheSameNaturalBoundaryWithLiveAndParkedNeighborEdits() {
        StandardTerrainGenerator generator = CreateGenerator(71983, slopedCaves: true);
        using TerrainColumn detached = new(null, -13, 7);
        using Terrain terrain = new();
        TerrainColumn attached = terrain.AllocateColumn(-13, 7);
        for (int section = 0; section < TerrainColumn.SlicesCount; section++) {
            Point3 coordinates = new(-13, section, 7);
            detached.WriteGeneratedSection(new VoxelChunk(coordinates, new VoxelValue(BaseMaterialIds.Granite)));
            attached.WriteGeneratedSection(new VoxelChunk(coordinates, new VoxelValue(BaseMaterialIds.Granite)));
        }

        byte[] archiveScratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
        for (int face = 0; face < CaveWaterBoundary.FaceCount; face++) {
            Point3 offset = VoxelFace.GetOffset(face);
            TerrainColumn neighbor = terrain.AllocateColumn(attached.Coords.X + offset.X, attached.Coords.Y + offset.Z);
            bool parkEdits = (face & 1) == 0;
            if (parkEdits) {
                neighbor.ParkedSections = new VoxelSectionArchive(neighbor.Coords, 0, TerrainColumn.SlicesCount);
            }
            for (int section = 0; section <= generator.OceanLevel / VoxelChunk.Size; section++) {
                VoxelChunk flooded = new(new Point3(neighbor.Coords.X, section, neighbor.Coords.Y), new VoxelValue(BaseMaterialIds.Water));
                if (parkEdits) {
                    neighbor.ParkedSections.Park(section, flooded, archiveScratch);
                }
                else {
                    neighbor.WriteGeneratedSection(flooded);
                }
            }
        }

        generator.GenerateCaves(detached);
        generator.GenerateCaves(attached);

        int carvedBoundaryCells = 0;
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                bool boundary = x is 0 or TerrainColumn.SizeMinusOne || z is 0 or TerrainColumn.SizeMinusOne;
                for (int y = 0; y < TerrainColumn.Height; y++) {
                    long expected = detached.GetCellValueFast(x, y, z);
                    Assert.Equal(expected, attached.GetCellValueFast(x, y, z));
                    if (boundary && y <= generator.OceanLevel && Terrain.ExtractContents(expected) == BuiltInBlocks.Air) {
                        carvedBoundaryCells++;
                    }
                }
            }
        }
        Assert.True(carvedBoundaryCells > 0);
    }

    [Theory]
    [InlineData(-16, 22, false, 6923036370139725265UL)]
    [InlineData(-13, 7, true, 17185210666079629050UL)]
    public void CaveCarvingMatchesLegacyPackedCellsAcrossMissingBands(int columnX, int columnZ, bool sloped, ulong legacyFingerprint) {
        StandardTerrainGenerator generator = CreateGenerator(71983, slopedCaves: sloped);
        using TerrainColumn whole = new(null, columnX, columnZ);
        using TerrainColumn selected = new(null, columnX, columnZ);
        const uint requested = (1u << 2) | (1u << 3) | (1u << 4);
        long[] initial = new long[TerrainColumn.CellCount];
        foreach (TerrainColumn column in new[] { whole, selected }) {
            foreach (int band in new[] { 1, 3, 4, 5, 6 }) {
                VoxelValue value = band == 3 ? new VoxelValue(0, 13, 27) : new VoxelValue(BaseMaterialIds.Granite);
                column.WriteGeneratedSection(new VoxelChunk(new Point3(columnX, band, columnZ), value));
            }
        }
        for (int i = 0; i < initial.Length; i++) {
            initial[i] = whole.GetCellValueFast(i);
        }

        generator.GenerateCaves(whole);
        Assert.True(generator.TryGenerateCaves(selected, requested));

        int changedSelected = 0;
        for (int i = 0; i < initial.Length; i++) {
            int section = (i & TerrainColumn.HeightMinusOne) >> VoxelChunk.SizeBits;
            bool isRequested = (requested & (1u << section)) != 0;
            long expected = isRequested ? whole.GetCellValueFast(i) : initial[i];
            Assert.Equal(expected, selected.GetCellValueFast(i));
            changedSelected += expected != initial[i] ? 1 : 0;
        }
        Assert.True(changedSelected > 0);
        Assert.Null(whole.GetStoredVoxelChunk(2));
        Assert.Null(selected.GetStoredVoxelChunk(2));
        Assert.Null(whole.GetStoredVoxelChunk(15));
        Assert.Equal(legacyFingerprint, GetFingerprint(whole));
    }

    static ulong GenerateFingerprint(StandardTerrainGenerator generator, Point2 coordinates) {
        using TerrainColumn chunk = new(generator.m_subsystemTerrain.Terrain, coordinates.X, coordinates.Y);
        generator.GenerateChunkContentsPass1(chunk);
        Assert.NotEqual(BuiltInBlocks.Air, chunk.GetCellContentsFast(0, 16, 0));
        Assert.Equal(BuiltInBlocks.Air, chunk.GetCellContentsFast(0, 128, 0));
        generator.GenerateChunkContentsPass2(chunk);
        Assert.NotEqual(BuiltInBlocks.Air, chunk.GetCellContentsFast(0, 128, 0));

        return GetFingerprint(chunk);
    }

    static ulong GetFingerprint(TerrainColumn chunk) {
        ulong hash = 14695981039346656037UL;
        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            hash = unchecked((hash ^ (ulong)chunk.GetCellValueFast(index)) * 1099511628211UL);
        }
        return hash;
    }

    static StandardTerrainGenerator CreateGenerator(int seed, TerrainGenerationMode mode = TerrainGenerationMode.Continent, bool slopedCaves = false,
        BlockRegistrySnapshot registry = null, int idOffset = 0) {
        BlockRegistryFixture.TestProject project = new(registry ?? CreateRegistry(idOffset));

        // 基础地形只需要生成参数，无需加载调色板的语言资源。
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = mode;
        settings.TerrainRules.BiomeSize = 1f;
        settings.TerrainRules.IslandSize = new Vector2(400f);
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = seed, WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        // 抬高岩层，确保上下两次生成都写入体素。
        StandardTerrainGenerator generator = slopedCaves ? new SlopedCaveTerrainGenerator(terrain) : new StandardTerrainGenerator(terrain);
        generator.TGDensityBias = 180f;
        return generator;
    }

    static BlockRegistrySnapshot CreateRegistry(int idOffset) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        ImmutableArray<FluidBlock> fluidBlocks = empty.FluidBlocks.SetItem(BaseMaterialIds.Water + idOffset, new WaterBlock())
            .SetItem(BaseMaterialIds.Magma + idOffset, new MagmaBlock());
        return new BlockRegistrySnapshot(empty.Blocks, fluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new BaseMaterialIds(idOffset)));
    }

    sealed class SlopedCaveTerrainGenerator(SubsystemTerrain terrain) : StandardTerrainGenerator(terrain) {
        public override float CalculateHeight(float x, float z) => 64f + 2f * (x + 208f);
    }

    sealed class BaseMaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        readonly int m_idOffset;
        internal const int Water = 1;
        internal const int Granite = 3;
        internal const int Basalt = 4;
        internal const int Magma = 5;

        public BaseMaterialIds(int idOffset) {
            m_idOffset = idOffset;
            Add("water", Water);
            Add("sandstone", 2);
            Add("granite", Granite);
            Add("basalt", Basalt);
            Add("magma", Magma);
            Add("dirt", 6);
            Add("gravel", 7);
            Add("limestone", 8);
            Add("clay", 9);
            Add("sand", 10);
        }

        int IReadOnlyDictionary<string, int>.this[string id] => TryGetValue(id, out int index) ? index + m_idOffset : 0;
    }
}
