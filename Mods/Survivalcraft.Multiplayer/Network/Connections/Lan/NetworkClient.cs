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
    public ClientSession MySession => IsConnected && !_transport.ShutdownRequested ? _receiveSession : null;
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
            ClearConnection();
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
        if (!ReferenceEquals(peer, _serverPeer) || MySession is not PacketReceiveSession session
            || !ReferenceEquals(NetworkManager.MySession, session)
            || !session.TryReassemble(reader.GetRemainingBytesSpan(), out byte[] payload)) {
            return;
        }
        session.DispatchClientPackets(PacketManager.DecodePackets(payload));
    }

    public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) {
        Log.Information($"Unconnected receive by: {remoteEndPoint}");
    }

    public void OnPeerConnected(NetPeer peer) {
        if (_transport.ShutdownRequested || !ReferenceEquals(NetworkManager.NetworkClient, this)) {
            return;
        }
        ClearConnection();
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
        if (_serverPeer != null && !ReferenceEquals(peer, _serverPeer)) {
            return;
        }
        ClientSession activeSession = NetworkManager.MySession;
        bool ownsConnection = ReferenceEquals(NetworkManager.NetworkClient, this)
            && (activeSession == null || ReferenceEquals(activeSession, _receiveSession));
        ClearConnection();

        Log.Information($"Disconnected: {_serverAddress}, Reason: {disconnectInfo.Reason}");

        if (!ownsConnection) {
            return;
        }
        LatencyProbe.Reset();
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

    private void ClearConnection() {
        _serverPeer = null;
        IsConnected = false;
        if (_receiveSession != null) {
            _receiveSession.DiscardFragments();
            _receiveSession.NetworkState = NetworkState.NotConnected;
            _receiveSession = null;
        }
    }
}
