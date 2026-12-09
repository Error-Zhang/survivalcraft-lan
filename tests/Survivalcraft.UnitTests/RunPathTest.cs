using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class RunPathTest {
    [Fact]
    public void RuntimePathsResolveToTheCurrentProcess() {
        Assert.Equal(AppContext.BaseDirectory, RunPath.GetOperatingPath());
        Assert.Equal(AppContext.BaseDirectory, RunPath.GetEntryPath());
        Assert.False(string.IsNullOrWhiteSpace(RunPath.GetEnvironmentPath()));
    }
}
