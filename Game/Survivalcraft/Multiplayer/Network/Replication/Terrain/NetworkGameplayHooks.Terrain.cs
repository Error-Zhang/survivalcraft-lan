using System.Runtime.InteropServices;
using Engine;
using Game;
using Game.Network;

namespace Survivalcraft.Multiplayer;

internal sealed partial class NetworkGameplayHooks {
    internal static void FlushTerrainChanges() {
        if (NetworkManager.IsServerRunning) {
            TerrainChangeBatchRuntime.Flush();
        }
        else {
            // 联机端点可能在本帧轮询中断开，丢弃失去主机身份前积累的修改。
            TerrainChangeBatchRuntime.Clear();
        }
    }

    public override void OnNetworkTerrainCellChanged(SubsystemTerrain subsystem, int x, int y, int z, long value) {
        if (NetworkManager.IsServerRunning)
            TerrainChangeBatchRuntime.Enqueue(x, y, z, value);
    }

    public override void OnNetworkTerrainSyncSections(TerrainUpdater updater, int playerIndex, IReadOnlyList<Point3> coordinates) {
        ClientSession session = NetworkManager.ServerSessions.FirstOrDefault(c => c.PlayerIndex == playerIndex);
        if (session == null || session.NetworkState < NetworkState.ProjectLoaded) {
            return;
        }

        Point3[] requested = coordinates as Point3[] ?? coordinates.ToArray();
        List<TerrainNetworkSectionSnapshot> snapshots = updater.CreateNetworkSectionSnapshots(requested);
        int packetSize = TerrainSyncSectionListPacket.MaximumSections;
        for (int offset = 0; offset < snapshots.Count; offset += packetSize) {
            int count = Math.Min(packetSize, snapshots.Count - offset);
            TerrainSyncSectionListPacket packet = new(CollectionsMarshal.AsSpan(snapshots).Slice(offset, count)) { To = session };
            bool sent = (NetworkManager.NetworkServer as NetworkServer)?.TrySend(packet, session) == true
                || (NetworkManager.RelayHost as RelayHost)?.TrySend(packet, session) == true;
            if (sent) {
                updater.MarkNetworkSectionsSent(playerIndex, packet.Sections.Select(section => section.Coordinates));
            }
        }
    }

    public override void OnNetworkTerrainSyncShafts(TerrainUpdater updater, int playerIndex, IReadOnlyList<TerrainShaftChange> changes) {
        ClientSession session = NetworkManager.ServerSessions.FirstOrDefault(c => c.PlayerIndex == playerIndex);
        if (session == null || session.NetworkState < NetworkState.ProjectLoaded) {
            return;
        }

        foreach (TerrainShaftChange[] batch in changes.Chunk(TerrainSyncShaftsPacket.MaximumChanges)) {
            NetworkManager.Queue(new TerrainSyncShaftsPacket(batch) { To = session });
        }
    }

    public override void OnNetworkTerrainPlayerLocationUpdate(TerrainUpdater updater, TerrainUpdater.UpdateLocation location) {
        if (NetworkManager.IsClientRunning && NetworkManager.PlayerIndex >= 0)
            NetworkManager.Queue(new TerrainViewDistancePacket(location));
    }
}
