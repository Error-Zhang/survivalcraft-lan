using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Engine;
using LiteNetLib;
using LiteNetLib.Utils;
using Survivalcraft.Transport;
using Survivalcraft.Transport.LiteNetLib;
namespace Game.Network;

public class NetworkServer : INetEventListener {
    private readonly LiteNetEndpoint _transport;
    private readonly ConnectionRegistry<NetPeer, PacketReceiveSession> _sessions = new();
    private double _lastFragmentCleanupTime;
    public bool IsRunning => _transport.IsRunning;
    public int Port => _transport.LocalPort;
    public IReadOnlyCollection<ClientSession> Sessions => _sessions.Connections;

    public NetworkServer() {
        _transport = new(this, NetworkChannels.Count, 10000, maxConnectAttempts: 6, unconnectedMessagesEnabled: true);
    }

    public void Start() => Start(SettingsManager.ServerPort, null);

    internal void Start(int port, IPAddress listenAddress) {
        if (!_transport.TryStart(port, listenAddress)) {
            throw new InvalidOperationException($"无法监听 UDP {listenAddress ?? IPAddress.Any}:{port}。");
        }

        Log.Information("Server started");
    }

    public void Disconnect(ClientSession session) {
        if (session is PacketReceiveSession receiveSession && _sessions.TryGetId(receiveSession, out NetPeer peer)) {
            _transport.Disconnect(peer);
        }
    }

    public void Stop() {
        try {
            _transport.Stop();
        }
        finally {
            PacketReceiveSession.RetireServerSessions(_sessions);
        }
        Log.Information("Server stopped.");
    }

    public void Update() {
        _transport.PollEvents();
        PacketReceiveSession.CleanupSessions(_sessions.Connections, ref _lastFragmentCleanupTime);
    }

    public void Board(Packet packet) {
        if (packet.To != null) {
            Send(packet, packet.To);
            return;
        }
        byte[][] encoded = null;
        foreach (ClientSession session in Sessions) {
            if (session == packet.Except || !CanSend(packet, session, out NetPeer peer)) {
                continue;
            }
            // 通用广播仅在首个接收端通过门槛后编码。各接收端按原分片顺序发送。
            try {
                encoded ??= PacketManager.EncodePacket(packet).ToArray();
                SendEncoded(packet, peer, encoded);
            }
            catch (Exception error) {
                Log.Warning(error);
            }
        }
    }

    public void Send(Packet packet, ClientSession session) => TrySend(packet, session);

    internal bool TrySend(Packet packet, ClientSession session) {
        if (!CanSend(packet, session, out NetPeer peer)) {
            return false;
        }
        return SendEncoded(packet, peer, PacketManager.EncodePacket(packet));
    }

    bool CanSend(Packet packet, ClientSession session, out NetPeer peer) {
        peer = null;
        if (_transport.ShutdownRequested || session is not PacketReceiveSession receiveSession || packet.MinNeedState > session.NetworkState
            || !_sessions.TryGetId(receiveSession, out peer) || peer.ConnectionState != ConnectionState.Connected) {
            return false;
        }
        return true;
    }

    static bool SendEncoded(Packet packet, NetPeer peer, IEnumerable<byte[]> encoded) {
        foreach (byte[] chunk in encoded) {
            if (peer.ConnectionState != ConnectionState.Connected) {
                return false;
            }
            peer.Send(chunk, packet.Channel, DeliveryMethod.ReliableOrdered);
        }
        return peer.ConnectionState == ConnectionState.Connected;
    }

    public void OnConnectionRequest(ConnectionRequest request) {
        if (_transport.ShutdownRequested) {
            return;
        }
        Log.Information($"Connection request by: {request.RemoteEndPoint}");
        request.AcceptIfKey(ConnectPacket.LanConnectionKey);
    }

    public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) {
        Log.Error($"Network error on {endPoint}: {socketError}");
    }

    public void OnNetworkLatencyUpdate(NetPeer peer, int latency) {
        // 可以用来计算延迟
    }

    public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) {
        if (_transport.ShutdownRequested || peer.ConnectionState != ConnectionState.Connected
            || !_sessions.TryGetConnection(peer, out PacketReceiveSession session)
            || !session.TryReassemble(reader.GetRemainingBytesSpan(), out byte[] payload)) {
            return;
        }

        foreach (Packet packet in PacketManager.DecodePackets(payload)) {
            if (_transport.ShutdownRequested || peer.ConnectionState != ConnectionState.Connected
                || !_sessions.TryGetConnection(peer, out PacketReceiveSession current) || !ReferenceEquals(current, session)) {
                break;
            }
            if (session.NetworkState == NetworkState.NotConnected && packet is not ConnectPacket) {
                continue;
            }
            if (packet.MinNeedState <= session.NetworkState) {
                packet.From = session;
                packet.Handle(true);
            }
        }
    }

    public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) {
        Log.Information($"Unconnected receive by: {remoteEndPoint}");
    }

    public void OnPeerConnected(NetPeer peer) {
        if (_transport.ShutdownRequested) {
            return;
        }
        PacketReceiveSession session = new() {
            PlayerIndex = -1,
            NetworkGuid = Guid.Empty,
            NetworkState = NetworkState.NotConnected
        };
        _sessions.TryAdd(peer, session);

        Log.Information($"Connected: {peer}");
    }

    public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) {
        if (_sessions.Remove(peer, out PacketReceiveSession session)) {
            session.RetireServerSession();
        }

        if (!_transport.ShutdownRequested) {
            Log.Information($"Disconnected: {peer}, {disconnectInfo}");
        }
    }
}
