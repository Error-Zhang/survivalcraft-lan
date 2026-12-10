using System.Net;
using Survivalcraft.Networking.Matchmaking;

namespace Game.Network;

public static class CenterServerClient {
    static readonly MatchmakingClient s_client = new(address => WebManager.GetAsync(address));

    public static async Task<RelayJoinInfo> ResolveRelayJoinInfoAsync(string globalCode) {
        var room = await s_client.ResolveRoomAsync(GameRuntimeServices.Application.ServerRuntimeOptions.CenterServerUrl, globalCode);
        return new RelayJoinInfo(room.EndPoint, room.RoomCode);
    }

    public static Task<IPEndPoint> GetBestRelayEndPointAsync(int bestRank = 1) =>
        s_client.FindRelayEndPointAsync(GameRuntimeServices.Application.ServerRuntimeOptions.CenterServerUrl, bestRank);
}
