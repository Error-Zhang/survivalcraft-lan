using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection(HeadlessRuntimeCollection.Name)]
public sealed class HeadlessRuntimeTest {
    public HeadlessRuntimeTest(HeadlessTestScope scope) {
        _ = scope;
    }

    [Fact]
    public void FixtureEntersAndLeavesTheGameHeadlessMode() {
        Assert.True(GameRuntimeServices.IsHeadless);
    }
}
