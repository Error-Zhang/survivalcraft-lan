using Survivalcraft.Authoritative.Contracts;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ServerAutosaveSchedulerTest
{
    [Fact]
    public void AdvancesBySimulationTimeAndRetainsRemainder()
    {
        ServerAutosaveScheduler scheduler = new(TimeSpan.FromSeconds(10));

        Assert.False(scheduler.Advance(9.5));
        Assert.True(scheduler.Advance(1.0));
        Assert.False(scheduler.Advance(8.5));
        Assert.True(scheduler.Advance(1.0));
    }

    [Fact]
    public void RejectsInvalidIntervalsAndDeltas()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServerAutosaveScheduler(TimeSpan.Zero));

        ServerAutosaveScheduler scheduler = new(TimeSpan.FromSeconds(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Advance(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Advance(double.NaN));
    }
}
