using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class WindowMetricsTest {
    [Theory]
    [InlineData(800, 600, 800, 600, 96f)]
    [InlineData(800, 600, 1200, 900, 144f)]
    [InlineData(800, 600, 0, 1200, 192f)]
    [InlineData(0, 0, 0, 0, 96f)]
    public void DpiEstimateUsesPhysicalToLogicalScaleAndHandlesUnavailableDimensions(
        int logicalWidth, int logicalHeight, int framebufferWidth, int framebufferHeight, float dpi) {
        WindowMetrics metrics = new(new Point2(logicalWidth, logicalHeight), new Point2(framebufferWidth, framebufferHeight));

        Assert.Equal(dpi, metrics.ApproximateDpi);
    }
}
