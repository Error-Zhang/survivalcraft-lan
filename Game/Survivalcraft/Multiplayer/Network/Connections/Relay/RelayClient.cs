using System;
using System.Net;
using System.Net.Sockets;
using Engine;
using LiteNetLib;
using LiteNetLib.Utils;
using Survivalcraft.Transport;
using Survivalcraft.Transport.LiteNetLib;

namespace Game.Network;

public sealed class RelayClient : INetEventListener {
    private const double ProjectReplyTimeout = 60;
    private readonly string _roomCode;
    private readonly LiteNetEndpoint _transport;
    private NetPeer _relayPeer;
    private PacketReceiveSession _receiveSession;
    private double _projectReplyDeadline;

    public ClientSession MySession => IsConnected && !_transport.ShutdownRequested ? _receiveSession : null;
    public bool IsConnected { get; private set; }
    public bool IsRunning => _transport.IsRunning;

    public RelayClient(string roomCode) {
        _roomCode = roomCode.Trim().ToUpperInvariant();
        _transport = new(this, RelayFrameCodec.ChannelsCount, 10000, maxConnectAttempts: 6);
    }

    public void Connect(IPEndPoint relayAddress) {
        if (!_transport.TryStart()) {
            throw new InvalidOperationException("Failed to start relay client transport.");
        }
        _transport.Connect(relayAddress, RelayFrameCodec.ConnectionKey);
        Log.Information($"Connecting relay {relayAddress}, room={_roomCode}");
    }

    public void Update() {
        LatencyProbe.Update();
        _transport.PollEvents();
        _receiveSession?.CleanupFragments(Time.RealTime);
        ClientSession session = MySession;
        if (session?.NetworkState == NetworkState.NotConnected && ReferenceEquals(NetworkManager.MySession, session)
            && Time.RealTime >= _projectReplyDeadline) {
            NetworkManager.Stop();
            ScreensManager.SwitchScreen("MainMenu");
            DialogsManager.Alert("连接世界超时", "房主未返回世界数据，请确认双方使用同一版本。");
        }
    }

    public void Disconnect() {
        try {
            _transport.Stop();
        }
        finally {
            ClearConnection();
        }
    }

    public void Send(Packet packet) {
        foreach (byte[] chunk in PacketManager.EncodePacket(packet)) {
            NetDataWriter frame = RelayFrameAdapter.Begin(RelayMessageType.DataToHost);
            frame.PutBytesWithLength(chunk);
            _relayPeer?.Send(frame, packet.Channel, DeliveryMethod.ReliableOrdered);
        }
    }

    public void OnPeerConnected(NetPeer peer) {
        if (_transport.ShutdownRequested || !ReferenceEquals(NetworkManager.RelayClient, this)) {
            return;
        }
        ClearConnection();
        _relayPeer = peer;
        _receiveSession = new PacketReceiveSession { PlayerIndex = -1, NetworkState = NetworkState.NotConnected };
        Log.Information($"Relay connected: {peer.Address}, joining room={_roomCode}");
        NetDataWriter writer = RelayFrameAdapter.Begin(RelayMessageType.JoinRoom);
        writer.Put(_roomCode);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) {
        if (_transport.ShutdownRequested || !ReferenceEquals(NetworkManager.RelayClient, this)
            || !ReferenceEquals(peer, _relayPeer) || _receiveSession is not PacketReceiveSession session
            || !RelayFrameAdapter.TryReadHeader(reader, out RelayMessageType type)) {
            return;
        }
        if (type == RelayMessageType.JoinAccepted) {
            _ = reader.GetInt();
            Log.Information($"Relay room joined: {_roomCode}");
            session.NetworkGuid = Guid.Parse(SettingsManager.OnlineAccessToken);
            _projectReplyDeadline = Time.RealTime + ProjectReplyTimeout;
            IsConnected = true;
            Send(new ConnectPacket(MySession.NetworkGuid));
        }
        else if (type == RelayMessageType.JoinRejected) {
            Log.Warning($"Relay room rejected: {_roomCode}");
            DialogsManager.Alert("Relay", reader.GetString());
            NetworkManager.Stop();
        }
        else if (type == RelayMessageType.DataToPeer) {
            if (ReferenceEquals(NetworkManager.MySession, session)
                && session.TryReassemble(reader.GetBytesWithLength(), out byte[] payload)) {
                session.DispatchClientPackets(PacketManager.DecodePackets(payload));
            }
        }
    }

    public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) {
        if (_relayPeer != null && !ReferenceEquals(peer, _relayPeer)) {
            return;
        }
        ClientSession activeSession = NetworkManager.MySession;
        bool ownsConnection = ReferenceEquals(NetworkManager.RelayClient, this)
            && (activeSession == null || ReferenceEquals(activeSession, _receiveSession));
        ClearConnection();

        Log.Information($"Relay disconnected: {peer.Address}, Reason: {disconnectInfo.Reason}");

        if (!ownsConnection) {
            return;
        }
        LatencyProbe.Reset();
        if (!_transport.ShutdownRequested) {
            GameManager.DisposeProject();
            ScreensManager.SwitchScreen("MainMenu");
            DialogsManager.Alert($"Relay disconnected: {peer.Address}", $"Reason: {disconnectInfo.Reason}");
            Dispatcher.Dispatch(() => {
                if (ReferenceEquals(NetworkManager.RelayClient, this)) {
                    NetworkManager.Stop();
                }
            });
        }
    }

    private void ClearConnection() {
        _relayPeer = null;
        IsConnected = false;
        if (_receiveSession != null) {
            _receiveSession.DiscardFragments();
            _receiveSession.NetworkState = NetworkState.NotConnected;
            _receiveSession = null;
        }
    }

    public void OnConnectionRequest(ConnectionRequest request) {
        Log.Information($"Connection request by: {request.RemoteEndPoint}");
    }

    public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) {
        Log.Error($"Relay error on {endPoint}: {socketError}");
    }

    public void OnNetworkLatencyUpdate(NetPeer peer, int latency) {
        // 可以用来计算延迟
    }

    public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) {
        Log.Information($"Unconnected receive by: {remoteEndPoint}");
    }
}
