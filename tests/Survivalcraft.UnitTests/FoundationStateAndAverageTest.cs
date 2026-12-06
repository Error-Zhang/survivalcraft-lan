using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class FoundationStateAndAverageTest {
    [Fact]
    public void NestedRequestsCompleteEachCallbacksAndNotificationInOrder() {
        StateMachine machine = new();
        List<string> trace = [];
        machine.AddState("start", null, null, () => {
            trace.Add("leave start");
            machine.TransitionTo("after leave");
        });
        machine.AddState("target", () => {
            trace.Add("enter target");
            machine.TransitionTo("after enter");
        }, null, null);
        machine.AddState("after leave", null, null, null);
        machine.AddState("after enter", null, () => trace.Add("update"), null);
        machine.TransitionTo("start");
        machine.OnTransitionTo += state => trace.Add($"{machine.PreviousState} → {state} ({machine.CurrentState})");

        machine.TransitionTo("target");
        machine.Update();

        Assert.Equal(new[] {
            "leave start", "enter target", "start → target (target)", "target → after leave (after leave)",
            "after leave → after enter (after enter)", "update"
        }, trace);
    }

    [Fact]
    public void FailedCallbackClearsDeferredRequestsAndAllowsLaterTransitions() {
        StateMachine machine = new();
        machine.AddState("failure", () => {
            machine.TransitionTo("pending");
            throw new InvalidOperationException("test");
        }, null, null);
        int pendingEntries = 0;
        machine.AddState("pending", () => pendingEntries++, null, null);
        machine.AddState("recovered", null, null, null);

        Assert.Throws<InvalidOperationException>(() => machine.TransitionTo("failure"));
        machine.TransitionTo("recovered");

        Assert.Equal("recovered", machine.CurrentState);
        Assert.Equal("failure", machine.PreviousState);
        Assert.Equal(0, pendingEntries);
    }

    [Fact]
    public void ChainedTransitionsThatNeverSettleThrowInsteadOfBlocking() {
        StateMachine machine = new();
        machine.AddState("first", () => machine.TransitionTo("second"), null, null);
        machine.AddState("second", () => machine.TransitionTo("first"), null, null);
        machine.AddState("ready", null, null, null);

        Assert.Throws<InvalidOperationException>(() => machine.TransitionTo("first"));
        machine.TransitionTo("ready");

        Assert.Equal("ready", machine.CurrentState);
    }

    [Fact]
    public void RunningAveragePublishesItsFirstSampleAndSeparatesWindowsAtTheBoundary() {
        ManualTime clock = new();
        RunningAverage average = new(1f, clock);
        average.AddSample(10f);
        Assert.Equal(10f, average.Value);

        clock.Advance(0.5);
        average.AddSample(30f);
        Assert.Equal(10f, average.Value);

        clock.Advance(0.5);
        average.AddSample(100f);
        Assert.Equal(20f, average.Value);

        clock.Advance(1);
        average.AddSample(200f);
        Assert.Equal(100f, average.Value);
    }

    [Fact]
    public void RunningAverageIgnoresNonFiniteSamplesAndAvoidsOverflowingAFiniteMean() {
        ManualTime clock = new();
        RunningAverage average = new(1f, clock);

        average.AddSample(float.NaN);
        average.AddSample(float.PositiveInfinity);
        Assert.Equal(0f, average.Value);
        average.AddSample(float.MaxValue);
        clock.Advance(0.5);
        average.AddSample(float.MaxValue);
        clock.Advance(0.5);
        average.AddSample(1f);

        Assert.Equal(float.MaxValue, average.Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunningAverage(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunningAverage(float.NaN));
    }

    sealed class ManualTime : TimeProvider {
        long m_timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => m_timestamp;

        public void Advance(double seconds) => m_timestamp += TimeSpan.FromSeconds(seconds).Ticks;
    }
}
