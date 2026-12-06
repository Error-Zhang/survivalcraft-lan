using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests;

public sealed class VoxelDensityGeneratorTest {
    readonly struct FlatDensitySource(int surfaceY) : IVoxelDensitySource {
        public float SampleDensity(Point3 worldCell, int sampleX, int sampleZ) => surfaceY - worldCell.Y;

        public VoxelValue ClassifyCell(Point3 localCell, float density) => density >= 0 ? new VoxelValue(4095) : default;
    }

    readonly struct DirectSource(int localSurface) : IVoxelSectionSource {
        public VoxelValue SampleCell(Point3 localCell) => localCell.Y <= localSurface ? new VoxelValue(4095) : default;
    }

    [Fact]
    public void GeneratesIndependentDenseUniformAndEmptySectionsAtNegativeCoordinates() {
        FlatDensitySource source = new(-6);
        VoxelChunk uniform = VoxelDensityGenerator.Generate(new Point3(-1, -2, 0), 4, 8, ref source);
        VoxelChunk dense = VoxelDensityGenerator.Generate(new Point3(-1, -1, 0), 4, 8, ref source);
        VoxelChunk empty = VoxelDensityGenerator.Generate(new Point3(-1, 0, 0), 4, 8, ref source);

        Assert.True(uniform.TryGetUniformValue(out VoxelValue value));
        Assert.Equal(4095, value.BlockId);
        Assert.False(dense.TryGetUniformValue(out _));
        Assert.Equal(4095, dense.GetCell(15, 10, 0).BlockId);
        Assert.Equal(default, dense.GetCell(15, 11, 0));
        Assert.Null(empty);
    }

    [Fact]
    public void DirectSamplingUsesChunkLayoutAndCompactsUniformSections() {
        Point3 coordinate = new(-1, -4, 27);
        DirectSource denseSource = new(8);
        DirectSource uniformSource = new(VoxelChunk.Size);
        DirectSource emptySource = new(-1);

        VoxelChunk dense = VoxelDensityGenerator.GenerateSection(coordinate, ref denseSource);
        VoxelChunk uniform = VoxelDensityGenerator.GenerateSection(coordinate, ref uniformSource);

        Assert.Equal(coordinate, dense.Coordinates);
        Assert.Equal(4095, dense.GetCell(3, 8, 13).BlockId);
        Assert.Equal(0, dense.GetCell(3, 9, 13).BlockId);
        Assert.True(uniform.TryGetUniformValue(out VoxelValue value));
        Assert.Equal(4095, value.BlockId);
        Assert.Null(VoxelDensityGenerator.GenerateSection(coordinate, ref emptySource));
    }
}
