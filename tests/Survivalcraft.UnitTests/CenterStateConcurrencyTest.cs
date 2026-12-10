using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class CenterStateConcurrencyTest {
    [Fact]
    public void HeartbeatKeepsTheCenterOwnedRoomCount() {
        CenterState state = new();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        state.UpdateRelayHeartbeat(new RelayEntry("relay", "127.0.0.1", 28888, null, null, 0, 0, 0, true, now));
        state.CreateRoom(4, "relay", "A41F", 8, now, now.AddMinutes(2));

        state.UpdateRelayHeartbeat(new RelayEntry("relay", "127.0.0.2", 28888, null, "next", 0, 1, 0, true, now.AddSeconds(1)));

        Assert.Equal(1, state.Relays["relay"].RoomCount);
        Assert.Equal(1, state.Relays["relay"].PeerCount);
        Assert.Equal("127.0.0.2", state.Relays["relay"].PublicHost);
    }
}
