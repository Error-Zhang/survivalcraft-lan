using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SubsystemTimeStateBoundaryTest
{
    [Fact]
    public void DelayedExecutionStateUsesExplicitQueueAndCountEntryPoint()
    {
        SubsystemTime time = new();

        Assert.Equal(0, time.DelayedExecutionCount);
        time.QueueGameTimeDelayedExecution(10d, static () => { });

        Assert.Equal(1, time.DelayedExecutionCount);
    }
}
