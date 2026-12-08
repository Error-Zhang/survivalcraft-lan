using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.ExceptionServices;
using Engine;
using Engine.Platform;
using Game;
using Game.Network;

namespace Survivalcraft.Multiplayer;

internal sealed partial class NetworkGameplayHooks {
    readonly LanDiscovery m_lanDiscovery = new();
    bool m_stoppingConnections;

    void ConfigureConnections() {
        PacketManager.Initialize();
        NetworkManager.UpdateGameplayAction = null;
        if (PlatformInfo.Current == PlatformKind.Browser) {
            NetworkManager.UpdateGameplayAction = static () => {
                TickInteractionConfirmations();
                FlushTerrainChanges();
                InventoryPacketHelpers.FlushPendingSync();
            };
            NetworkManager.CreateTerrainSerializerNetFunc = TerrainSerializerNet.Create;
            NetworkManager.QueuePickableCreateAction = static pickable => NetworkManager.Queue(new PickableCreatePacket(pickable));
            NetworkManager.QueuePickableUpdateAction = static pickables => NetworkManager.Queue(new PickableUpdatePacket(pickables));
            NetworkManager.SavePlayerEntityAction = static (player, networkGuid) =>
                player.Project?.FindSubsystem<SubsystemNetwork>()?.SavePlayerEntity(player, networkGuid);
            return;
        }
        NetworkManager.StartLanDiscoveryAction = m_lanDiscovery.StartBrowsing;
        NetworkManager.StopLanDiscoveryAction = m_lanDiscovery.StopBrowsing;
        NetworkManager.LanRoomsFunc = () => m_lanDiscovery.Rooms;
        NetworkManager.LanAddressFunc = () => NetworkManager.NetworkServer is NetworkServer { IsRunning: true } server
            ? LanDiscovery.GetLocalAddress(server.Port)
            : null;
        NetworkManager.UpdateAction = () => {
            NetworkManager.NetworkServer?.Update();
            m_lanDiscovery.Update();
            NetworkManager.NetworkClient?.Update();
            NetworkManager.RelayHost?.Update();
            NetworkManager.RelayClient?.Update();
            TickInteractionConfirmations();
            FlushTerrainChanges();
            InventoryPacketHelpers.FlushPendingSync();
        };
        NetworkManager.StopAction = StopConnections;
        NetworkManager.IsServerRunningFunc = () =>
            (NetworkManager.NetworkServer?.IsRunning ?? false) || (NetworkManager.RelayHost?.IsConnected ?? false);
        NetworkManager.IsClientRunningFunc = () =>
            (NetworkManager.NetworkClient?.IsConnected ?? false) || (NetworkManager.RelayClient?.IsConnected ?? false);
        NetworkManager.ClientLatencyFunc = () =>
            NetworkManager.IsClientRunning ? LatencyProbe.Latency : -1;
        NetworkManager.MySessionFunc = () =>
            NetworkManager.NetworkClient?.MySession ?? NetworkManager.RelayClient?.MySession;
        NetworkManager.ServerSessionsFunc = () =>
            (NetworkManager.NetworkServer?.Sessions ?? [])
            .Concat(NetworkManager.RelayHost?.Sessions ?? []);
        NetworkManager.RelayGlobalCodeFunc = () =>
            NetworkManager.RelayHost?.GlobalCode;
        NetworkManager.RelayRoomCodeFunc = () =>
            NetworkManager.RelayHost?.RoomCode;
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
            NetworkServer server = NetworkManager.NetworkServer;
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
                    NetworkManager.RelayHost?.Disconnect();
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
        NetworkManager.QueuePickableCreateAction = (pickable) => NetworkManager.Queue(new PickableCreatePacket(pickable));
        NetworkManager.QueuePickableUpdateAction = (pickables) => NetworkManager.Queue(new PickableUpdatePacket(pickables));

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
            Run(LatencyProbe.Reset);
            Run(PlayerBodyUpdatePacket.ClearSnapshots);
            Run(EntityBodyUpdatePacket.Clear);
            Run(FurnitureHammerPacket.ClearState);
            Run(ResetInteractionConfirmations);
            Run(TerrainChangeBatchRuntime.Clear);
            Run(InventoryPacketHelpers.ClearPendingSync);
            Run(RequestSkinPacket.ClearPendingSessions);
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
        NetworkClient client = NetworkManager.NetworkClient;
        RelayClient relay = NetworkManager.RelayClient;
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
