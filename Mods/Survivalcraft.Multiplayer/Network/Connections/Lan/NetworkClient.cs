using System;
using System.Net;
using System.Net.Sockets;
using Engine;
using LiteNetLib;
using LiteNetLib.Utils;
using Survivalcraft.Transport.LiteNetLib;

namespace Game.Network;

public class NetworkClient : INetEventListener {
    private NetPeer _serverPeer;
    private readonly LiteNetEndpoint _transport;
    private IPEndPoint _serverAddress;
    private PacketReceiveSession _receiveSession;
    public ClientSession MySession => _receiveSession;
    public bool IsConnected { get; set; }
    public bool IsRunning => _transport.IsRunning;

    public NetworkClient() {
        _transport = new(this, NetworkChannels.Count, 10000, maxConnectAttempts: 6, unconnectedMessagesEnabled: true, reuseAddress: true);
    }

    public void Connect(IPEndPoint serverAddress) {
        if (!_transport.TryStart()) {
            throw new InvalidOperationException("Failed to start client transport.");
        }

        _serverAddress = serverAddress;
        _transport.Connect(_serverAddress, ConnectPacket.LanConnectionKey);

        Log.Information($"Connecting {_serverAddress}");
    }

    public void Disconnect() {
        try {
            _transport.Stop();
        }
        finally {
            _receiveSession?.DiscardFragments();
        }
    }

    public void Update() {
        LatencyProbe.Update();
        _transport.PollEvents();
        _receiveSession?.CleanupFragments(Time.RealTime);
    }

    public void Send(Packet packet) {
        foreach (byte[] chunk in PacketManager.EncodePacket(packet)) {
            _serverPeer?.Send(chunk, packet.Channel, DeliveryMethod.ReliableOrdered);
        }
    }

    public void OnConnectionRequest(ConnectionRequest request) {
        Log.Information($"Connection request by: {request.RemoteEndPoint}");
    }

    public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) {
        Log.Error($"Network error on: {socketError}");
    }

    public void OnNetworkLatencyUpdate(NetPeer peer, int latency) {
        // 可以用来计算网络延迟
    }

    public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) {
        if (!ReferenceEquals(peer, _serverPeer) || _receiveSession == null
            || !_receiveSession.TryReassemble(reader.GetRemainingBytesSpan(), out byte[] payload)) {
            return;
        }

        foreach (Packet packet in PacketManager.DecodePackets(payload)) {
            if (packet.MinNeedState < NetworkState.ProjectLoaded || GameManager.Project != null) {
                packet.Handle(false);
            }
        }
    }

    public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) {
        Log.Information($"Unconnected receive by: {remoteEndPoint}");
    }

    public void OnPeerConnected(NetPeer peer) {
        _receiveSession?.DiscardFragments();
        _serverPeer = peer;
        Log.Information($"Connected: {_serverAddress}");

        _receiveSession = new PacketReceiveSession {
            PlayerIndex = -1,
            NetworkGuid = Guid.Parse(SettingsManager.OnlineAccessToken),
            NetworkState = NetworkState.NotConnected,
        };
        IsConnected = true;
        Send(new ConnectPacket(MySession.NetworkGuid));
    }

    public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) {
        _serverPeer = null;
        IsConnected = false;
        _receiveSession?.DiscardFragments();
        _receiveSession?.NetworkState = NetworkState.NotConnected;

        LatencyProbe.Reset();
        Log.Information($"Disconnected: {_serverAddress}, Reason: {disconnectInfo.Reason}");

        if (!_transport.ShutdownRequested) {
            GameManager.DisposeProject();
            ScreensManager.SwitchScreen("MainMenu");
            DialogsManager.Alert("Disconnected", disconnectInfo.Reason.ToString());
            Dispatcher.Dispatch(() => {
                if (ReferenceEquals(NetworkManager.NetworkClient, this)) {
                    NetworkManager.Stop();
                }
            });
        }
    }
}
