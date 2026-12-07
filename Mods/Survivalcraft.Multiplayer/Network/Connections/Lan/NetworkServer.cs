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

    public void Start() {
        if (!_transport.TryStart(SettingsManager.ServerPort)) {
            throw new InvalidOperationException($"Failed to start server on port {SettingsManager.ServerPort}.");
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
            foreach (PacketReceiveSession session in _sessions.Connections) {
                session.DiscardFragments();
            }
            _sessions.Clear();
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
        foreach (ClientSession session in Sessions) {
            if (session != packet.Except) {
                Send(packet, session);
            }
        }
    }

    public void Send(Packet packet, ClientSession session) => TrySend(packet, session);

    internal bool TrySend(Packet packet, ClientSession session) {
        if (session is not PacketReceiveSession receiveSession || packet.MinNeedState > session.NetworkState
            || !_sessions.TryGetId(receiveSession, out NetPeer peer) || peer.ConnectionState != ConnectionState.Connected) {
            return false;
        }
        foreach (byte[] chunk in PacketManager.EncodePacket(packet)) {
            if (peer.ConnectionState != ConnectionState.Connected) {
                return false;
            }
            peer.Send(chunk, packet.Channel, DeliveryMethod.ReliableOrdered);
        }
        return peer.ConnectionState == ConnectionState.Connected;
    }

    public void OnConnectionRequest(ConnectionRequest request) {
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
        if (!_sessions.TryGetConnection(peer, out PacketReceiveSession session)
            || !session.TryReassemble(reader.GetRemainingBytesSpan(), out byte[] payload)) {
            return;
        }

        foreach (Packet packet in PacketManager.DecodePackets(payload)) {
            if (!_sessions.TryGetConnection(peer, out PacketReceiveSession current) || current != session) {
                break;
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
        PacketReceiveSession session = new() {
            PlayerIndex = -1,
            NetworkGuid = Guid.Empty,
            NetworkState = NetworkState.Connected
        };
        _sessions.TryAdd(peer, session);

        Log.Information($"Connected: {peer}");
    }

    public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) {
        if (_sessions.TryGetConnection(peer, out PacketReceiveSession session)) {
            try {
                GameManager.Project?.FindSubsystem<SubsystemNetwork>().MakePlayerOffline(session);
                PlayerBodyUpdatePacket.RemoveSnapshotsForSession(session);
                EntityBodyUpdatePacket.RemoveSnapshotsForSession(session);
            }
            finally {
                _sessions.Remove(peer, out _);
                session.DiscardFragments();
                session.NetworkState = NetworkState.NotConnected;
            }
        }

        if (!_transport.ShutdownRequested) {
            Log.Information($"Disconnected: {peer}, {disconnectInfo}");
        }
    }
}
