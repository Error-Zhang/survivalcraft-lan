using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class CenterStateTest {
    [Fact]
    public void ExpiredRelayRemovesItsRoomsAndAllowsCleanReconnect() {
        CenterServerOptions options = CreateOptions();
        CenterState state = new();
        DateTimeOffset firstHeartbeat = DateTimeOffset.UtcNow;
        state.Relays["relay-a"] = CreateRelay("relay-a", firstHeartbeat);
        RoomEntry oldRoom = state.CreateRoom(4, "relay-a", "A41F", 8, firstHeartbeat, firstHeartbeat.AddMinutes(2));

        state.PruneExpired(options, firstHeartbeat.AddSeconds(options.RelayHeartbeatTimeoutSeconds * 2 + 1));

        Assert.DoesNotContain("relay-a", state.Relays.Keys);
        Assert.DoesNotContain(oldRoom.GlobalCode, state.Rooms.Keys);

        DateTimeOffset reconnectHeartbeat = firstHeartbeat.AddMinutes(5);
        state.Relays["relay-a"] = CreateRelay("relay-a", reconnectHeartbeat);
        RoomEntry newRoom = state.CreateRoom(4, "relay-a", "B52G", 8, reconnectHeartbeat, reconnectHeartbeat.AddMinutes(2));

        Assert.Contains(newRoom.GlobalCode, state.Rooms.Keys);
        Assert.Equal(1, state.Relays["relay-a"].RoomCount);
    }

    [Fact]
    public void ExpiringOneRelayPreservesRoomsOwnedByAnotherRelay() {
        CenterServerOptions options = CreateOptions();
        CenterState state = new();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        state.Relays["expired"] = CreateRelay("expired", now.AddSeconds(-200));
        state.Relays["active"] = CreateRelay("active", now);
        RoomEntry expiredRoom = state.CreateRoom(4, "expired", "A41F", 8, now, now.AddMinutes(2));
        RoomEntry activeRoom = state.CreateRoom(4, "active", "B52G", 8, now, now.AddMinutes(2));

        state.PruneExpired(options, now);

        Assert.DoesNotContain(expiredRoom.GlobalCode, state.Rooms.Keys);
        Assert.Contains(activeRoom.GlobalCode, state.Rooms.Keys);
        Assert.DoesNotContain("expired", state.Relays.Keys);
        Assert.Contains("active", state.Relays.Keys);
    }

    static CenterServerOptions CreateOptions() => new(
        RelayToken: null,
        AdminToken: null,
        RelayHeartbeatTimeoutSeconds: 45,
        RoomTtlSeconds: 120,
        MaxRoomTtlSeconds: 7200,
        RoomHeartbeatIntervalSeconds: 15,
        RelayBusyRoomCount: 32,
        RelayBusyPeerCount: 256,
        CodeLength: 4);

    static RelayEntry CreateRelay(string id, DateTimeOffset lastSeen) => new(
        id,
        "127.0.0.1",
        28888,
        null,
        null,
        0,
        0,
        0,
        true,
        lastSeen);
}
