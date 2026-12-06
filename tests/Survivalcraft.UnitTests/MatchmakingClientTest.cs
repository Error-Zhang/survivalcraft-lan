using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Survivalcraft.Networking.Matchmaking;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class MatchmakingClientTest {
    const string CenterUrl = "https://center.example";
    static readonly JsonSerializerOptions s_centerJsonOptions = new(JsonSerializerDefaults.Web) {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [Fact]
    public async Task ResolvesRoomFromTheCurrentCenterJsonContract() {
        const string expected =
            """
            {"globalCode":"AABB1","expiresAtUtc":"2030-01-02T03:04:05+00:00","relays":[{"relayId":"slow","host":"127.0.0.2","udpPort":30300,"roomCode":"SLOW","priority":2},{"relayId":"first","host":"127.0.0.1","udpPort":30301,"roomCode":"ROOM","region":"cn","version":"1","priority":1},{"relayId":"tied","host":"127.0.0.3","udpPort":30302,"roomCode":"TIED","priority":1}]}
            """;
        RoomLookupResponse response = new("AABB1", new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero), [
            new("slow", "127.0.0.2", 30300, "SLOW", null, null, 2),
            new("first", "127.0.0.1", 30301, "ROOM", "cn", "1", 1),
            new("tied", "127.0.0.3", 30302, "TIED", null, null, 1)
        ]);
        Assert.Equal(expected, JsonSerializer.Serialize(response, s_centerJsonOptions));
        MatchmakingClient client = new(url => {
            Assert.Equal(CenterUrl + "/api/v1/rooms/AABB1", url);
            return Task.FromResult(System.Text.Encoding.UTF8.GetBytes(expected));
        });

        var room = await client.ResolveRoomAsync(" " + CenterUrl + "/ ", " aa-Bb 1 ");

        Assert.Equal(new IPEndPoint(IPAddress.Loopback, 30301), room.EndPoint);
        Assert.Equal("ROOM", room.RoomCode);
    }

    [Theory]
    [InlineData(1, 30301)]
    [InlineData(2, 30302)]
    [InlineData(3, 30303)]
    [InlineData(4, 30304)]
    [InlineData(5, 30305)]
    public async Task RanksActiveRelaysByPriorityRoomsPeersAndFreshness(int rank, int port) {
        RelayCandidatesResponse response = new([
            new("busy", "127.0.0.1", 30300, null, null, "bUsY", 0, 0, 0, 0),
            new("worse-priority", "127.0.0.1", 30305, null, null, "Active", 2, 0, 0, 0),
            new("more-rooms", "127.0.0.1", 30304, null, null, "Active", 1, 2, 0, 0),
            new("more-peers", "127.0.0.1", 30303, null, null, "Active", 1, 1, 2, 1),
            new("older", "127.0.0.1", 30302, null, null, "Active", 1, 1, 1, 2),
            new("first", "127.0.0.1", 30301, null, null, "Active", 1, 1, 1, 1)
        ]);
        string json = JsonSerializer.Serialize(response, s_centerJsonOptions);
        Assert.StartsWith(
            """{"relays":[{"relayId":"busy","host":"127.0.0.1","udpPort":30300,"status":"bUsY","priority":0,"roomCount":0,"peerCount":0,"lastSeenSecondsAgo":0},""",
            json
        );
        MatchmakingClient client = new(url => {
            Assert.Equal(CenterUrl + "/api/v1/relays/candidates", url);
            return Task.FromResult(System.Text.Encoding.UTF8.GetBytes(json));
        });

        Assert.Equal(new IPEndPoint(IPAddress.Loopback, port), await client.FindRelayEndPointAsync(CenterUrl, rank));
    }

    [Fact]
    public async Task EmptyDirectoryCannotSupplyARelay() {
        MatchmakingClient client = new(_ => Task.FromResult("{\"relays\":[]}"u8.ToArray()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.FindRelayEndPointAsync(CenterUrl));
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.ResolveRoomAsync(CenterUrl, "ROOM"));
    }
}
