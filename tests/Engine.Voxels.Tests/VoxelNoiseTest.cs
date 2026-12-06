using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests;

public class VoxelNoiseTest {
    [Fact]
    public void SamplesInGlobalCoordinatesAndDoesNotDependOnCallOrder() {
        double first = VoxelNoise.Sample3D(-17, -16, -31, 17, 13);
        double second = VoxelNoise.Sample3D(-17, -17, -32, 16, 13);

        Assert.Equal(second, VoxelNoise.Sample3D(-17, -17, -32, 16, 13));
        Assert.Equal(first, VoxelNoise.Sample3D(-17, -16, -31, 17, 13));
        Assert.NotEqual(first, VoxelNoise.Sample3D(-18, -16, -31, 17, 13));
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void InterpolatesBetweenNegativeLatticeCoordinates() {
        double left = VoxelNoise.Sample2D(31, -16, 24, 8);
        double right = VoxelNoise.Sample2D(31, -8, 24, 8);

        Assert.Equal((left + right) / 2, VoxelNoise.Sample2D(31, -12, 24, 8), 12);
        Assert.Equal(VoxelNoise.Sample3D(31, -2, -1, 3, 1), VoxelNoise.Sample3D(31, -16, -8, 24, 8));
    }

    [Theory]
    [InlineData(int.MinValue, int.MaxValue, int.MinValue, 1)]
    [InlineData(int.MinValue, int.MaxValue, int.MinValue, 17)]
    [InlineData(int.MaxValue, int.MinValue, int.MaxValue, int.MaxValue)]
    public void HandlesTheFullSignedCoordinateRange(int x, int y, int z, int spacing) {
        Assert.InRange(VoxelNoise.Sample2D(42, x, z, spacing), 0.0, 1.0);
        Assert.InRange(VoxelNoise.Sample3D(42, x, y, z, spacing), 0.0, 1.0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectsNonpositiveSpacing(int spacing) {
        Assert.Throws<ArgumentOutOfRangeException>(nameof(spacing), () => VoxelNoise.Sample2D(0, 0, 0, spacing));
        Assert.Throws<ArgumentOutOfRangeException>(nameof(spacing), () => VoxelNoise.Sample3D(0, 0, 0, 0, spacing));
    }
}
