using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public class FixedStepClockTest {
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(144)]
    public void SameElapsedTimeProducesTheSameStepCountAtDifferentRenderCadences(int framesPerSecond) {
        FixedStepClock clock = new(60, 4, 8);
        const int seconds = 120;
        long previousTicks = 0;
        for (int frame = 1; frame <= framesPerSecond * seconds; frame++) {
            long ticks = frame * TimeSpan.TicksPerSecond / framesPerSecond;
            Assert.Equal(TimeSpan.Zero, clock.BeginFrame(TimeSpan.FromTicks(ticks - previousTicks)));
            previousTicks = ticks;
            while (clock.TryAdvanceStep()) { }
        }

        Assert.Equal(60 * seconds, clock.StepIndex);
        Assert.Equal(seconds, clock.SimulationSeconds);
        Assert.Equal(0, clock.PendingSteps);
        Assert.Equal(0d, clock.InterpolationAlpha);
    }

    [Fact]
    public void CatchUpPreservesAcceptedBacklogAndDoesNotSkipSimulationSteps() {
        FixedStepClock clock = new(20, maxStepsPerFrame: 2, maxPendingSteps: 5);
        Assert.Equal(TimeSpan.FromMilliseconds(750), clock.BeginFrame(TimeSpan.FromSeconds(1)));
        Assert.Equal(5, clock.PendingSteps);
        Assert.Equal(0, clock.StepIndex);

        for (int step = 1; step <= 5; step++) {
            if (step is 3 or 5) {
                Assert.False(clock.TryAdvanceStep());
                Assert.Equal(1d, clock.InterpolationAlpha);
                Assert.Equal(TimeSpan.Zero, clock.BeginFrame(TimeSpan.Zero));
            }
            Assert.True(clock.TryAdvanceStep());
            Assert.Equal(step, clock.StepIndex);
        }
        Assert.False(clock.TryAdvanceStep());
        Assert.Equal(0.25d, clock.SimulationSeconds);
        Assert.Equal(0d, clock.InterpolationAlpha);
    }

    [Fact]
    public void PartialStepReportsInterpolationBetweenCommittedPoses() {
        FixedStepClock clock = new(20, 2, 5);

        Assert.Equal(TimeSpan.Zero, clock.BeginFrame(TimeSpan.FromMilliseconds(62.5)));
        Assert.True(clock.TryAdvanceStep());
        Assert.False(clock.TryAdvanceStep());

        Assert.Equal(1, clock.StepIndex);
        Assert.Equal(0.25d, clock.InterpolationAlpha);
    }

    [Fact]
    public void RejectsInvalidConfigurationAndBackwardTime() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedStepClock(0, 2, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedStepClock(int.MaxValue, 2, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedStepClock(20, 0, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedStepClock(20, 3, 2));
        FixedStepClock clock = new(60, 4, 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.BeginFrame(TimeSpan.FromTicks(-1)));
        Assert.False(clock.TryAdvanceStep());
    }

    [Fact]
    public void LargeElapsedDurationFitsWithinBacklogLimit() {
        FixedStepClock clock = new((int)TimeSpan.TicksPerSecond, 2, int.MaxValue);

        Assert.Equal(TimeSpan.MaxValue - TimeSpan.FromTicks(int.MaxValue), clock.BeginFrame(TimeSpan.MaxValue));
        Assert.Equal(int.MaxValue, clock.PendingSteps);
        Assert.True(clock.TryAdvanceStep());
        Assert.True(clock.TryAdvanceStep());
        Assert.False(clock.TryAdvanceStep());
        Assert.Equal(int.MaxValue - 2, clock.PendingSteps);
    }
}
