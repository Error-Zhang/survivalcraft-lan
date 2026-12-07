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
                """;
            YamlBlockDefinition definition = YamlBlockDefinition.Read(properties, "test", "terrain", 0).Single();
            definition.Apply(air, ["terrain"], new YamlCraftingRecipes(), new YamlBlockDrops(_ => 0), new YamlEggTypes(),
                FrozenDictionary<string, Type>.Empty);
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, air), (Stone, new CubeBlock()));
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

        public void Dispose() {
            m_updater.Dispose();
            m_terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
