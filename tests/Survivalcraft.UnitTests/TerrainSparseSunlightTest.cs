using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainSparseSunlightTest {
    const int Stone = 1;
    const int LightFilter = 2;

    [Theory]
    [InlineData(0)]
    [InlineData(VoxelValue.MaximumLight)]
    public void BatchedAirMatchesPerCellSunlightAcrossGapsAndObstructions(int skyLight) {
        CountingAirBlock customAir = new();
        using LightingFixture batched = new(new AirBlock());
        using LightingFixture reference = new(customAir);
        batched.Refresh(skyLight);
        reference.Refresh(skyLight);

        TerrainColumn column = batched.Column;
        if (skyLight == 0) {
            Assert.Null(column.GetStoredVoxelChunk(14));
            Assert.Null(column.GetStoredVoxelChunk(11));
        }
        else {
            AssertUniformSkyLight(column, 14, skyLight);
            AssertUniformSkyLight(column, 11, skyLight);
        }
        AssertUniformSkyLight(column, 13, skyLight);
        Assert.Null(column.GetStoredVoxelChunk(12));
        Assert.Equal(0, column.GetCellLightFast(0, 151, 0));
        Assert.Equal(skyLight, column.GetCellLightFast(1, 151, 0));
        Assert.Equal(skyLight, column.GetCellLightFast(1, 136, 0));
        Assert.Equal(0, column.GetCellLightFast(1, 135, 0));
        Assert.Equal(0, column.GetCellLightFast(1, 127, 0));
        Assert.Equal(Terrain.MakeBlockValue(BuiltInBlocks.Air, 6, 42), column.GetCellValueFast(2, 169, 0));
        Assert.Equal(Terrain.MakeBlockValue(BuiltInBlocks.Air, skyLight, 77), column.GetCellValueFast(2, 134, 0));
        Assert.True(customAir.Calls > 0);

        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            Assert.Equal(reference.Column.GetCellValueFast(index), column.GetCellValueFast(index));
        }
        for (int x = 0; x < TerrainColumn.Size; x++) {
            for (int z = 0; z < TerrainColumn.Size; z++) {
                Assert.Equal(reference.Column.GetShaftValueFast(x, z), column.GetShaftValueFast(x, z));
            }
        }
    }

    static void AssertUniformSkyLight(TerrainColumn column, int sectionY, int skyLight) {
        VoxelChunk section = column.GetStoredVoxelChunk(sectionY);
        Assert.NotNull(section);
        Assert.True(section.TryGetUniformValue(out VoxelValue value));
        Assert.Equal(new VoxelValue(BuiltInBlocks.Air, skyLight), value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(VoxelValue.MaximumLight)]
    public void CompleteColumnSkipsDarkBedrockAndClearsStaleLightInLitStone(int skyLight) {
        using LightingFixture fixture = new(new AirBlock());
        TerrainColumn column = fixture.Column;
        column.UsesLocalSectionStreaming = false;
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            column.ClearGeneratedSection(sectionY);
        }
        VoxelValue bedrock = new(Stone, 0, 7);
        VoxelChunk darkSection = new(new Point3(0, 0, 0), bedrock);
        column.WriteGeneratedSection(darkSection);
        column.WriteGeneratedSection(new VoxelChunk(new Point3(0, 1, 0), new VoxelValue(Stone, 9, 12)));
        column.SetCellValueFast(0, 36, 0, Terrain.MakeBlockValue(Stone, 8, 22));
        column.SetCellValueFast(0, 42, 0, Terrain.MakeBlockValue(LightFilter, 5, 18));
        column.SetCellValueFast(1, 42, 0, Terrain.MakeBlockValue(LightFilter, 5, 29));

        fixture.Refresh(skyLight);

        Assert.True(darkSection.TryGetUniformValue(out VoxelValue value));
        Assert.Equal(bedrock, value);
        for (int y = 16; y < 32; y++) {
            Assert.Equal(Terrain.MakeBlockValue(Stone, 0, 12), column.GetCellValueFast(0, y, 0));
        }
        Assert.Equal(32, column.GetBottomHeightFast(0, 0));
        Assert.Equal(42, column.GetTopHeightFast(0, 0));
        Assert.Equal(skyLight == 0 ? 43 : 37, column.GetSunlightHeightFast(0, 0));
        Assert.Equal(skyLight == 0 ? 43 : 32, column.GetSunlightHeightFast(1, 0));
        Assert.Equal(Terrain.MakeBlockValue(Stone, 0, 22), column.GetCellValueFast(0, 36, 0));
        Assert.Equal(Terrain.MakeBlockValue(LightFilter, Math.Max(0, skyLight - 3), 18), column.GetCellValueFast(0, 42, 0));
        Assert.Equal(Math.Max(0, skyLight - 3), column.GetCellLightFast(0, 37, 0));
        Assert.Equal(skyLight, column.GetCellLightFast(0, 43, 0));
        Assert.Equal(32, column.GetSunlightHeightFast(2, 0));
        Assert.Equal(31, column.GetTopHeightFast(2, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void EdgeLightRequiresResidentSectionsAndAppliesTargetAttenuation(int face) {
        using LightingFixture fixture = new(new AirBlock());
        TerrainColumn column = fixture.Column;
        Point3 offset = VoxelFace.GetOffset(face);
        TerrainColumn neighbor = fixture.AllocateLitNeighbor(offset);
        int x = offset.X == 0 ? 9 : offset.X > 0 ? TerrainColumn.SizeMinusOne : 0;
        int z = offset.Z == 0 ? 9 : offset.Z > 0 ? TerrainColumn.SizeMinusOne : 0;
        int neighborX = (x + offset.X) & TerrainColumn.SizeMinusOne;
        int neighborZ = (z + offset.Z) & TerrainColumn.SizeMinusOne;
        int residentY = 145;
        int missingY = 161;
        long incoming = Terrain.MakeBlockValue(BuiltInBlocks.Air, VoxelValue.MaximumLight, 0);
        long filter = Terrain.MakeBlockValue(LightFilter, 0, 19);
        neighbor.SetCellValueFast(neighborX, residentY, neighborZ, incoming);
        neighbor.SetCellValueFast(neighborX, missingY, neighborZ, incoming);
        column.ResidentSectionMask |= 1u << (missingY >> VoxelChunk.SizeBits);
        column.SetCellValueFast(x, residentY, z, filter);
        column.SetCellValueFast(x, missingY, z, filter);

        fixture.SeedEdge(face);

        Assert.Equal(Terrain.ReplaceLight(filter, VoxelValue.MaximumLight - 4), column.GetCellValueFast(x, residentY, z));
        Assert.Equal(filter, column.GetCellValueFast(x, missingY, z));
    }

    [Fact]
    public void UniformAirWithBrighterNeighborStillSeedsOnlyTheEdge() {
        using LightingFixture fixture = new(new AirBlock());
        TerrainColumn column = fixture.Column;
        TerrainColumn neighbor = fixture.AllocateLitNeighbor(Point3.UnitX);
        const int brightSection = 9;
        const int equalSection = 11;
        int brightY = brightSection * VoxelChunk.Size;
        int equalY = equalSection * VoxelChunk.Size;
        VoxelValue litAir = new(BuiltInBlocks.Air, VoxelValue.MaximumLight);
        VoxelChunk target = new(new Point3(0, equalSection, 0), litAir);
        column.WriteGeneratedSection(target);
        neighbor.ResidentSectionMask |= 1u << equalSection;
        neighbor.WriteGeneratedSection(new VoxelChunk(new Point3(1, brightSection, 0), litAir));
        neighbor.WriteGeneratedSection(new VoxelChunk(new Point3(1, equalSection, 0), litAir));

        fixture.SeedEdge(1);

        Assert.Equal(VoxelValue.MaximumLight - 1, column.GetCellLightFast(TerrainColumn.SizeMinusOne, brightY, 3));
        Assert.Equal(0, column.GetCellLightFast(TerrainColumn.SizeMinusOne - 1, brightY, 3));
        Assert.Equal(VoxelValue.MaximumLight, column.GetCellLightFast(TerrainColumn.SizeMinusOne, equalY, 3));
        Assert.True(target.TryGetUniformValue(out VoxelValue unchanged));
        Assert.Equal(litAir, unchanged);
    }

    [Fact]
    public void ParkedBlocksFilterDaylightWithoutRestoringTheirSection() {
        using LightingFixture fixture = new(new AirBlock());
        TerrainColumn column = fixture.Column;
        const int parkedSection = 10;
        int activeY = parkedSection * VoxelChunk.Size - 1;
        VoxelChunk parked = new(new Point3(0, parkedSection, 0));
        VoxelValue filter = new(LightFilter, 1, 37);
        parked.SetCell(1, 4, 2, filter);
        parked.SetCell(2, 5, 2, new VoxelValue(Stone));
        column.SetTopHeightFast(1, 2, activeY + 5);
        column.SetTopHeightFast(2, 2, activeY + 6);
        column.ClearGeneratedSection(parkedSection);
        column.ParkedSections = new VoxelSectionArchive(column.Coords, 0, TerrainColumn.SlicesCount);
        column.ParkedSections.Park(parkedSection, parked, new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight]);

        fixture.Refresh(VoxelValue.MaximumLight);

        Assert.Equal(VoxelValue.MaximumLight - 3, column.GetCellLightFast(1, activeY, 2));
        Assert.Equal(0, column.GetCellLightFast(2, activeY, 2));
        Assert.Equal(VoxelValue.MaximumLight, column.GetCellLightFast(3, activeY, 2));
        Assert.Equal(filter, column.ParkedSections.ReadCell(parkedSection, (2 * VoxelChunk.Size + 1) * VoxelChunk.Size + 4));
        Assert.Null(column.GetStoredVoxelChunk(parkedSection));
    }

    sealed class CountingAirBlock : AirBlock {
        public int Calls { get; private set; }

        public override bool IsTransparent_(long value) {
            Calls++;
            return base.IsTransparent_(value);
        }
    }

    sealed class LightingFixture : IDisposable {
        readonly BlockRegistryFixture m_registry;
        readonly Terrain m_terrain = new();
        readonly TerrainUpdater m_updater;

        public LightingFixture(AirBlock air) {
            const string properties = """
                air:
                  Appearance:
                    IsTransparent: true
                filter:
                  Appearance:
                    IsTransparent: true
                  Lighting:
                    LightAttenuation: 3
                """;
            YamlBlockDefinition[] definitions = YamlBlockDefinition.Read(properties, "test", "terrain", 0).ToArray();
            CubeBlock filter = new();
            ApplyProperties(definitions[0], air);
            ApplyProperties(definitions[1], filter);
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, air), (Stone, new CubeBlock()), (LightFilter, filter));
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain terrain = new() { m_project = project, Terrain = m_terrain };
            terrain.BindDependencies();
            m_updater = new TerrainUpdater(terrain);
            Column = m_terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = (1u << 14) | (1u << 13) | (1u << 11) | (1u << 9) | (1u << 8) | (1u << 7);
            Column.WriteGeneratedSection(new VoxelChunk(new Point3(0, 13, 0), new VoxelValue(BuiltInBlocks.Air, 4)));
            Column.SetSunlightHeightFast(0, 0, 161);
            Column.SetSunlightHeightFast(1, 0, 160);
            Column.SetCellValueFast(1, 135, 0, Terrain.MakeBlockValue(Stone, 8, 23));
            Column.SetCellValueFast(2, 134, 0, Terrain.MakeBlockValue(BuiltInBlocks.Air, 2, 77));
            Column.SetCellValueFast(2, 169, 0, Terrain.MakeBlockValue(BuiltInBlocks.Air, 6, 42));
        }

        public TerrainColumn Column { get; }

        public void Refresh(int skyLight) => m_updater.GenerateChunkSunLightAndHeight(Column, skyLight);

        public void SeedEdge(int face) => m_updater.GenerateChunkEdgeLightSources(Column, face);

        public TerrainColumn AllocateLitNeighbor(Point3 offset) {
            TerrainColumn neighbor = m_terrain.AllocateColumn(offset.X, offset.Z);
            neighbor.ThreadState = TerrainColumnState.InvalidPropagatedLight;
            neighbor.UsesLocalSectionStreaming = true;
            neighbor.ResidentSectionMask = 1u << 9;
            return neighbor;
        }

        static void ApplyProperties(YamlBlockDefinition definition, Block block) => definition.Apply(block, ["terrain"],
            new YamlCraftingRecipes(), new YamlBlockDrops(_ => 0), new YamlEggTypes(), FrozenDictionary<string, Type>.Empty);

        public void Dispose() {
            m_updater.Dispose();
            m_terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
