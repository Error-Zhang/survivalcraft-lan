using Survivalcraft.Authoritative;
using Survivalcraft.Simulation;
using Survivalcraft.Simulation.Configuration;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class AuthoritativeWorldContextTest {
    [Fact]
    public void AdvanceTracksSimulationTimeAndTick() {
        AuthoritativeWorldContext context = new(
            new WorldConfiguration { Identity = { Name = "Test" } },
            RuntimeConfigurationSnapshotDefaults.Create());

        context.Advance(1f / 30f);
        context.Advance(0.25f);

        Assert.Equal((ulong)2, context.Tick);
        Assert.InRange(context.SimulationTime, 0.2833332d, 0.2833335d);
    }

    [Fact]
    public void RejectsInvalidDeltaTime() {
        AuthoritativeWorldContext context = new(
            new WorldConfiguration(),
            RuntimeConfigurationSnapshotDefaults.Create());

        Assert.Throws<ArgumentOutOfRangeException>(() => context.Advance(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Advance(-1f));
    }
}
