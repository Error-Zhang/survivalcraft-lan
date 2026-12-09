using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainBaseSectionMaterializationTest {
    const int Water = 1;
    const int Sandstone = 2;
    const int Granite = 3;
    const int Basalt = 4;
    const int SamplesPerPlane = 25;
    const int Planes = 3;

    [Fact]
    public void UniformSectionsAndAmbiguousSamplesMatchPerCellDensityClassification() {
        StandardTerrainGenerator generator = CreateGenerator();
        StandardTerrainGenerator.SurfaceMaterials[] materials = new StandardTerrainGenerator.SurfaceMaterials[VoxelChunk.Size * VoxelChunk.Size];
        Array.Fill(materials, new StandardTerrainGenerator.SurfaceMaterials(10f, 30f));
        StandardTerrainGenerator.PreparedColumn prepared = new(generator, Point2.Zero, [], materials, 0f);
        float[] samples = new float[SamplesPerPlane * Planes];

        AssertUniform(-5f, -1, BuiltInBlocks.Air);
        AssertUniform(-5f, 15, Water);
        AssertUniform(5f, 7, Sandstone);
        AssertUniform(20f, 7, Granite);
        AssertUniform(50f, 7, Basalt);

        Array.Fill(samples, -5f);
        VoxelChunk oceanSeam = Compare(7);
        Assert.Equal(Water, oceanSeam.GetCell(0, 7, 0).BlockId);
        Assert.Equal(BuiltInBlocks.Air, oceanSeam.GetCell(0, 8, 0).BlockId);

        foreach (float boundary in new[] { 0f, 10f, 30f }) {
            for (int i = 0; i < samples.Length; i++) {
                samples[i] = boundary + (i % 2 == 0 ? -0.002f : 0.002f);
            }
            Compare(7);
        }

        Array.Fill(samples, 20f);
        samples[0] = float.NaN;
        Compare(7);
        samples[0] = float.PositiveInfinity;
        Compare(7);
        samples[0] = float.NegativeInfinity;
        Compare(7);

        void AssertUniform(float sample, int seaLevel, int block) {
            Array.Fill(samples, sample);
            VoxelChunk section = Compare(seaLevel);
            if (block == BuiltInBlocks.Air) {
                Assert.Null(section);
            }
            else {
                Assert.NotNull(section);
                Assert.True(section.TryGetUniformValue(out VoxelValue value));
                Assert.Equal(block, value.BlockId);
            }
        }

        VoxelChunk Compare(int seaLevel) {
            ReferenceSource source = new(samples, materials, seaLevel);
            VoxelChunk reference = VoxelDensityGenerator.Generate(Point3.Zero, 4, 8, ref source);
            VoxelChunk actual = generator.MaterializeBaseSection(Point3.Zero, samples, prepared, seaLevel);
            for (int cell = 0; cell < VoxelChunk.CellCount; cell++) {
                Assert.Equal(reference?.GetCell(cell) ?? default, actual?.GetCell(cell) ?? default);
            }
            return actual;
        }
    }

    readonly struct ReferenceSource(float[] samples, StandardTerrainGenerator.SurfaceMaterials[] materials, int seaLevel) : IVoxelDensitySource {
        public float SampleDensity(Point3 worldCell, int sampleX, int sampleZ) =>
            samples[worldCell.Y / 8 * SamplesPerPlane + sampleX + sampleZ * 5];

        public VoxelValue ClassifyCell(Point3 localCell, float density) {
            if (density < 0f) {
                return localCell.Y <= seaLevel ? new VoxelValue(Water) : default;
            }
            var material = materials[localCell.X + localCell.Z * VoxelChunk.Size];
            return new VoxelValue(density < material.SandstoneDepth ? Sandstone : density < material.BasaltDepth ? Granite : Basalt);
        }
    }

    static StandardTerrainGenerator CreateGenerator() {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(
            empty.Blocks, empty.FluidBlocks, FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty,
            empty.BlockIdsByIndex, empty.Categories, empty.Recipes, new BuiltInBlocks.Indices(new MaterialIds {
                ["water"] = Water, ["sandstone"] = Sandstone, ["granite"] = Granite, ["basalt"] = Basalt
            }));
        BlockRegistryFixture.TestProject project = new(registry);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        return new StandardTerrainGenerator(terrain);
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
