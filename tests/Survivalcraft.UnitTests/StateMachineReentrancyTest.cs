using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class StateMachineReentrancyTest {
    [Fact]
    public void TransitionCallbacksCannotUpdateAnUnsettledState() {
        StateMachine machine = new();
        List<string> trace = [];
        machine.AddState("first", null, () => trace.Add("update first"), () => {
            trace.Add("leave first");
            machine.Update();
        });
        machine.AddState("second", () => {
            trace.Add("enter second");
            machine.Update();
        }, () => trace.Add("update second"), null);
        machine.TransitionTo("first");
        machine.OnTransitionTo += state => {
            trace.Add($"notify {state}");
            machine.Update();
        };

        machine.TransitionTo("second");
        machine.Update();

        Assert.Equal(["leave first", "enter second", "notify second", "update second"], trace);
    }

    [Fact]
    public void NestedUpdateIsDroppedAndExceptionDoesNotBlockLaterUpdates() {
        StateMachine machine = new();
        int updates = 0;
        InvalidOperationException failure = new("状态更新探针异常。");
        machine.AddState("state", null, () => {
            if (++updates == 1) {
                machine.Update();
                throw failure;
            }
        }, null);
        machine.TransitionTo("state");

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(machine.Update));
        Assert.Equal(1, updates);

        machine.Update();
        Assert.Equal(2, updates);
    }

    [Fact]
    public void UpdateCanStillTransitionSynchronously() {
        StateMachine machine = new();
        List<string> trace = [];
        machine.AddState("first", null, () => {
            trace.Add("update first");
            machine.TransitionTo("second");
            Assert.Equal("second", machine.CurrentState);
            machine.Update();
        }, () => trace.Add("leave first"));
        machine.AddState("second", () => trace.Add("enter second"), () => trace.Add("update second"), null);
        machine.TransitionTo("first");

        machine.Update();
        machine.Update();

        Assert.Equal(["update first", "leave first", "enter second", "update second"], trace);
    }
}