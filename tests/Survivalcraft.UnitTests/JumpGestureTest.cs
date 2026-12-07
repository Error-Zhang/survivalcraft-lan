using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class JumpGestureTest {
    [Fact]
    public void TheFirstJumpCannotToggleFlightEvenBeforeTheFirstTenthOfASecond() {
        ComponentInput input = new();

        Assert.False(input.UpdateJumpGesture(true, true, 0.05));
        Assert.True(input.UpdateJumpGesture(true, true, 0.2));
        Assert.False(input.UpdateJumpGesture(true, true, 0.25));
    }

    [Fact]
    public void GameplayInterruptionClearsPendingJump() {
        ComponentInput input = new();

        Assert.False(input.UpdateJumpGesture(true, true, 1.0));
        Assert.False(input.UpdateJumpGesture(false, false, 1.05));
        Assert.False(input.UpdateJumpGesture(true, true, 1.1));
        Assert.True(input.UpdateJumpGesture(true, true, 1.25));
    }
}
