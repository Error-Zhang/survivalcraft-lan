using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.ExceptionServices;
using Engine;
using Game;
using Game.Network;

namespace Survivalcraft.Multiplayer;

public partial class NetworkModLoader {
    readonly LanDiscovery m_lanDiscovery = new();
    bool m_stoppingConnections;

    void ConfigureConnections() {
        NetworkManager.InitializeAction = () => {
            PacketManager.Initialize();
        };
        NetworkManager.StartLanDiscoveryAction = m_lanDiscovery.StartBrowsing;
        NetworkManager.StopLanDiscoveryAction = m_lanDiscovery.StopBrowsing;
        NetworkManager.LanRoomsFunc = () => m_lanDiscovery.Rooms;
        NetworkManager.LanAddressFunc = () => NetworkManager.NetworkServer is NetworkServer { IsRunning: true } server
            ? LanDiscovery.GetLocalAddress(server.Port)
            : null;
        NetworkManager.UpdateAction = () => {
            (NetworkManager.NetworkServer as NetworkServer)?.Update();
            m_lanDiscovery.Update();
            (NetworkManager.NetworkClient as NetworkClient)?.Update();
            (NetworkManager.RelayHost as RelayHost)?.Update();
            (NetworkManager.RelayClient as RelayClient)?.Update();
            TickInteractionConfirmations();
            FlushTerrainChanges();
            InventoryPacketHelpers.FlushPendingSync();
        };
        NetworkManager.StopAction = StopConnections;
        NetworkManager.IsServerRunningFunc = () =>
            ((NetworkManager.NetworkServer as NetworkServer)?.IsRunning ?? false) || ((NetworkManager.RelayHost as RelayHost)?.IsConnected ?? false);
        NetworkManager.IsClientRunningFunc = () =>
            ((NetworkManager.NetworkClient as NetworkClient)?.IsConnected ?? false) || ((NetworkManager.RelayClient as RelayClient)?.IsConnected ?? false);
        NetworkManager.ClientLatencyFunc = () =>
            NetworkManager.IsClientRunning ? LatencyProbe.Latency : -1;
        NetworkManager.MySessionFunc = () =>
            (NetworkManager.NetworkClient as NetworkClient)?.MySession ?? (NetworkManager.RelayClient as RelayClient)?.MySession;
        NetworkManager.ServerSessionsFunc = () =>
            ((NetworkManager.NetworkServer as NetworkServer)?.Sessions ?? [])
            .Concat((NetworkManager.RelayHost as RelayHost)?.Sessions ?? []);
        NetworkManager.RelayGlobalCodeFunc = () =>
            (NetworkManager.RelayHost as RelayHost)?.GlobalCode;
        NetworkManager.RelayRoomCodeFunc = () =>
            (NetworkManager.RelayHost as RelayHost)?.RoomCode;
        NetworkManager.ResolveRelayJoinInfoAsyncFunc = (globalCode) =>
            CenterServerClient.ResolveRelayJoinInfoAsync(globalCode);
        NetworkManager.CreateTerrainSerializerNetFunc = TerrainSerializerNet.Create;
        NetworkManager.SavePlayerEntityAction = (player, networkGuid) =>
            player.Project?.FindSubsystem<SubsystemNetwork>()?.SavePlayerEntity(player, networkGuid);

        NetworkManager.StartServerAction = () => {
            EnsureConnectionsCanStart();
            if (NetworkManager.NetworkServer is NetworkServer { IsRunning: true }) {
                return;
            }
            NetworkServer server = new();
            server.Start();
            NetworkManager.NetworkServer = server;
            m_lanDiscovery.StartHosting();
        };
        NetworkManager.ConnectServerAction = endPoint => {
            EnsureConnectionsCanStart();
            DisconnectClients();
            NetworkClient client = new();
            NetworkManager.NetworkClient = client;
            client.Connect(endPoint);
        };
        NetworkManager.StartRelayHostAsyncFunc = async () => {
            object server = NetworkManager.NetworkServer;
            if (m_stoppingConnections || server == null || NetworkManager.RelayHostCodeStatus is RelayHostCodeStatus.Creating or RelayHostCodeStatus.Ready) {
                return;
            }
            NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Creating;
            IPEndPoint endPoint;
            try {
                endPoint = await CenterServerClient.GetBestRelayEndPointAsync();
            }
            catch (Exception ex) {
                Dispatcher.Dispatch(() => {
                    if (ReferenceEquals(server, NetworkManager.NetworkServer)) {
                        Log.Warning($"Failed to start relay host: {ex.Message}");
                        NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Failed;
                    }
                });
                return;
            }
            Dispatcher.Dispatch(() => {
                if (m_stoppingConnections || !ReferenceEquals(server, NetworkManager.NetworkServer)) {
                    return;
                }
                try {
                    (NetworkManager.RelayHost as RelayHost)?.Disconnect();
                    RelayHost host = new();
                    host.Start(endPoint);
                    NetworkManager.RelayHost = host;
                }
                catch (Exception ex) {
                    NetworkManager.RelayHost = null;
                    Log.Warning($"Failed to start relay host: {ex.Message}");
                    NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Failed;
                }
            });
        };
        NetworkManager.StartRelayHostAction = (relayEndPoint) => {
            EnsureConnectionsCanStart();
            var host = new RelayHost();
            NetworkManager.RelayHost = host;
            host.Start(relayEndPoint);
        };
        NetworkManager.ConnectRelayAction = (relayEndPoint, roomCode) => {
            EnsureConnectionsCanStart();
            DisconnectClients();
            RelayClient client = new(roomCode);
            NetworkManager.RelayClient = client;
            client.Connect(relayEndPoint);
        };
        NetworkManager.QueueAction = (packetObj) => {
            if (packetObj is Packet packet) {
                (NetworkManager.NetworkClient as NetworkClient)?.Send(packet);
                (NetworkManager.NetworkServer as NetworkServer)?.Board(packet);
                (NetworkManager.RelayClient as RelayClient)?.Send(packet);
                (NetworkManager.RelayHost as RelayHost)?.Board(packet);
            }
        };
        NetworkManager.QueuePickableCreateAction = (pickable) => NetworkManager.Queue(new PickableCreatePacket(pickable));
        NetworkManager.QueuePickableUpdateAction = (pickables) => NetworkManager.Queue(new PickableUpdatePacket(pickables));

        NetworkManager.Initialize();
    }

    void StopConnections() {
        if (m_stoppingConnections) {
            return;
        }
        m_stoppingConnections = true;
        List<Exception> errors = null;
        try {
            Run(m_lanDiscovery.StopBrowsing);
            Run(m_lanDiscovery.StopHosting);
            if (NetworkManager.NetworkServer is NetworkServer server) {
                Run(server.Stop);
            }
            Run(DisconnectClients);
            if (NetworkManager.RelayHost is RelayHost relayHost) {
                Run(relayHost.Disconnect);
            }
            NetworkManager.NetworkServer = null;
            NetworkManager.RelayHost = null;
            Run(NetworkBodyInterpolation.Clear);
            Run(NetworkBodyHistory.Clear);
            Run(PlayerBodyUpdatePacket.ClearSnapshots);
            Run(EntityBodyUpdatePacket.Clear);
            Run(FurnitureHammerPacket.ClearState);
            Run(ResetInteractionConfirmations);
            Run(TerrainChangeBatchRuntime.Clear);
            Run(InventoryPacketHelpers.ClearPendingSync);
            Run(ChatManager.Clear);
        }
        finally {
            m_stoppingConnections = false;
        }

        if (errors is { Count: 1 }) {
            ExceptionDispatchInfo.Throw(errors[0]);
        }
        if (errors != null) {
            throw new AggregateException(errors);
        }

        void Run(Action action) {
            try {
                action();
            }
            catch (Exception error) {
                (errors ??= []).Add(error);
            }
        }
    }

    void EnsureConnectionsCanStart() {
        if (m_stoppingConnections) {
            throw new InvalidOperationException("当前连接正在关闭。");
        }
    }

    static void DisconnectClients() {
        NetworkClient client = NetworkManager.NetworkClient as NetworkClient;
        RelayClient relay = NetworkManager.RelayClient as RelayClient;
        // 断开传输会分发队列中的最后一批消息，先撤掉两种连接的活动身份。
        NetworkManager.NetworkClient = null;
        NetworkManager.RelayClient = null;
        try {
            client?.Disconnect();
        }
        finally {
            relay?.Disconnect();
        }
    }
}
