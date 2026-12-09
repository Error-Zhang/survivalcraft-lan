using System.Runtime.CompilerServices;
using Game;
using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class DayPhaseNetworkTest {
    [Fact]
    public void ClientIgnoresPhaseRequestAfterPacketRoundTrip() {
        SubsystemGameInfo gameInfo = CreateClient(out SubsystemTime time);
        SubsystemTimePacket packet = RoundTrip(SubsystemTimePacket.CreatePhaseRequest());
        var before = ReadClock(gameInfo, time);

        Assert.True(packet.IsPhaseRequest);
        Assert.False(packet.TryApplyToClient(gameInfo, time));
        Assert.Equal(before, ReadClock(gameInfo, time));
    }

    [Fact]
    public void PhaseOffsetAfterPacketRoundTripMovesOnlyDayPhase() {
        SubsystemGameInfo gameInfo = CreateClient(out SubsystemTime time);
        Assert.Equal(0.375f, gameInfo.TimeOfDay.CalculateTimeOfDay());
        SubsystemTimePacket packet = RoundTrip(SubsystemTimePacket.CreatePhaseOffset(-0.125d));

        Assert.False(packet.IsPhaseRequest);
        Assert.True(packet.TryApplyToClient(gameInfo, time));
        Assert.Equal((1500d, 480.5d, 0.625f, -0.125d), ReadClock(gameInfo, time));
        Assert.Equal(0.125f, gameInfo.TimeOfDay.CalculateTimeOfDay());
    }

    [Fact]
    public void HostClockSnapshotAfterPacketRoundTripAppliesAllClockValues() {
        SubsystemGameInfo gameInfo = CreateClient(out SubsystemTime time);
        SubsystemTimePacket packet = RoundTrip(SubsystemTimePacket.CreateClockSnapshot(2400.5d, 0.875d, 0.25f));

        Assert.False(packet.IsPhaseRequest);
        Assert.True(packet.TryApplyToClient(gameInfo, time));
        Assert.Equal((2400.5d, 2400.5d, 0.25f, 0.875d), ReadClock(gameInfo, time));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFiniteOffsetsAreRejectedWithoutPartialClockChanges(double invalidOffset) {
        SubsystemGameInfo gameInfo = CreateClient(out SubsystemTime time);
        var before = ReadClock(gameInfo, time);

        SubsystemTimePacket phase = RoundTrip(SubsystemTimePacket.CreatePhaseOffset(invalidOffset));
        Assert.False(phase.TryApplyToClient(gameInfo, time));
        Assert.Equal(before, ReadClock(gameInfo, time));

        SubsystemTimePacket snapshot = RoundTrip(SubsystemTimePacket.CreateClockSnapshot(2400.5d, invalidOffset, 0.25f));
        Assert.False(snapshot.TryApplyToClient(gameInfo, time));
        Assert.Equal(before, ReadClock(gameInfo, time));
    }

    static SubsystemGameInfo CreateClient(out SubsystemTime time) {
        time = new SubsystemTime { m_gameTime = 480.5d };
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.EnvironmentRules.TimeOfYear = 0.625f;
        SubsystemGameInfo gameInfo = new() { TotalElapsedGameTime = 1500d, WorldSettings = settings, m_subsystemTime = time };
        gameInfo.m_subsystemTimeOfDay = new SubsystemTimeOfDay { m_subsystemGameInfo = gameInfo, TimeOfDayOffset = 0.125d };
        return gameInfo;
    }

    static (double TotalElapsedTime, double SimulationTime, float TimeOfYear, double Offset) ReadClock(SubsystemGameInfo gameInfo,
        SubsystemTime time) => (gameInfo.TotalElapsedGameTime, time.GameTime, gameInfo.WorldSettings.EnvironmentRules.TimeOfYear, gameInfo.TimeOfDay.TimeOfDayOffset);

    static SubsystemTimePacket RoundTrip(SubsystemTimePacket sent) {
        using PacketStreamWriter writer = new();
        sent.Serialize(new PacketSerializer(writer));
        using PacketStreamReader reader = new(writer.Data());
        SubsystemTimePacket received = new();
        received.Serialize(new PacketSerializer(reader));
        return received;
    }
}
