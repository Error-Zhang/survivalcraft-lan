using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Engine;
using LiteNetLib;
using LiteNetLib.Utils;
using Survivalcraft.Transport;
using Survivalcraft.Transport.LiteNetLib;

namespace Game.Network;

public sealed class RelayHost : INetEventListener {
    private readonly ConnectionRegistry<int, PacketReceiveSession> _sessions = new();
    private double _lastFragmentCleanupTime;
    private readonly LiteNetEndpoint _transport;
    private NetPeer _relayPeer;
    private bool _hasRetried;
    public bool IsConnected { get; private set; }
    public string RoomCode { get; set; }
    public string GlobalCode { get; set; }
    public IReadOnlyCollection<ClientSession> Sessions => _sessions.Connections;

    public RelayHost() {
        _transport = new(this, RelayFrameCodec.ChannelsCount, 10000, maxConnectAttempts: 6);
    }

    public void Start(IPEndPoint relayAddress) {
        if (!_transport.TryStart()) {
            throw new InvalidOperationException("Failed to start relay host transport.");
        }
        _transport.Connect(relayAddress, RelayFrameCodec.ConnectionKey);
        Log.Information($"Connecting relay {relayAddress}");
    }

    public void Update() {
        _transport.PollEvents();
        PacketReceiveSession.CleanupSessions(_sessions.Connections, ref _lastFragmentCleanupTime);
    }

    public void Disconnect() {
        try {
            _transport.Stop();
        }
        finally {
            ClearConnection();
        }
    }

    public void Board(Packet packet) {
        if (packet.To != null) {
            Send(packet, packet.To);
            return;
        }
        byte[][] encoded = null;
        foreach (ClientSession session in Sessions.ToArray()) {
            if (session == packet.Except || !CanSend(packet, session, out int connectionId, out NetPeer peer)) {
                continue;
            }
            // 分片在接收端之间共用。中继转发表头仍写入各自的连接编号。
            try {
                encoded ??= PacketManager.EncodePacket(packet).ToArray();
                SendEncoded(packet, peer, connectionId, encoded);
            }
            catch (Exception error) {
                Log.Warning(error);
            }
        }
    }

    public void Send(Packet packet, ClientSession session) => TrySend(packet, session);

    internal bool TrySend(Packet packet, ClientSession session) {
        if (!CanSend(packet, session, out int connectionId, out NetPeer peer)) {
            return false;
        }
        return SendEncoded(packet, peer, connectionId, PacketManager.EncodePacket(packet));
    }

    bool CanSend(Packet packet, ClientSession session, out int connectionId, out NetPeer peer) {
        connectionId = 0;
        peer = _relayPeer;
        if (_transport.ShutdownRequested || session is not PacketReceiveSession receiveSession || packet.MinNeedState > session.NetworkState
            || !_sessions.TryGetId(receiveSession, out connectionId) || connectionId == 0
            || peer is not { ConnectionState: ConnectionState.Connected }) {
            return false;
        }
        return true;
    }

    static bool SendEncoded(Packet packet, NetPeer relayPeer, int connectionId, IEnumerable<byte[]> encoded) {
        foreach (byte[] chunk in encoded) {
            if (relayPeer.ConnectionState != ConnectionState.Connected) {
                return false;
            }
            NetDataWriter frame = RelayFrameAdapter.Begin(RelayMessageType.DataToPeer);
            frame.Put(connectionId);
            frame.PutBytesWithLength(chunk);
            relayPeer.Send(frame, packet.Channel, DeliveryMethod.ReliableOrdered);
        }
        return relayPeer.ConnectionState == ConnectionState.Connected;
    }

    public void OnPeerConnected(NetPeer peer) {
        if (_transport.ShutdownRequested || !ReferenceEquals(NetworkManager.RelayHost, this)) {
            return;
        }
        _relayPeer = peer;
        peer.Send(RelayFrameAdapter.Begin(RelayMessageType.CreateRoom), DeliveryMethod.ReliableOrdered);
    }

    public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) {
        if (!IsCurrentPeer(peer) || !RelayFrameAdapter.TryReadHeader(reader, out RelayMessageType type)) {
            return;
        }
        if (type == RelayMessageType.RoomCreated) {
            RoomCode = reader.GetString();
            GlobalCode = reader.AvailableBytes > 0 ? reader.GetString() : null;
            IsConnected = true;
            _hasRetried = false;
            Log.Information(string.IsNullOrWhiteSpace(GlobalCode)
                ? $"Relay room created: {RoomCode}"
                : $"Relay room created: {RoomCode}, global={GlobalCode}");
            NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Ready;
        }
        else if (type == RelayMessageType.PeerJoined) {
            int id = reader.GetInt();
            Log.Information($"Relay peer joined: connection={id}");
            GetOrCreateSession(id);
        }
        else if (type == RelayMessageType.PeerLeft) {
            int id = reader.GetInt();
            if (_sessions.Remove(id, out PacketReceiveSession session)) {
                session.RetireServerSession();
            }
        }
        else if (type == RelayMessageType.DataToHost) {
            int id = reader.GetInt();
            // 加入通知和玩家的首个数据包可能以任意顺序到达。
            PacketReceiveSession session = GetOrCreateSession(id);
            byte[] data = reader.GetBytesWithLength();
            if (session.TryReassemble(data, out byte[] payload)) {
                foreach (Packet packet in PacketManager.DecodePackets(payload)) {
                    if (!IsCurrentPeer(peer) || !_sessions.TryGetConnection(id, out PacketReceiveSession current)
                        || !ReferenceEquals(current, session)) {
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
        }
    }

    bool IsCurrentPeer(NetPeer peer) => !_transport.ShutdownRequested
        && ReferenceEquals(peer, _relayPeer) && ReferenceEquals(NetworkManager.RelayHost, this);

    private PacketReceiveSession GetOrCreateSession(int id) {
        if (!_sessions.TryGetConnection(id, out PacketReceiveSession session)) {
            session = new PacketReceiveSession {
                PlayerIndex = -1,
                NetworkGuid = Guid.Empty,
                NetworkState = NetworkState.NotConnected
            };
            _sessions.TryAdd(id, session);
        }
        return session;
    }

    public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) {
        if (_relayPeer != null && !ReferenceEquals(_relayPeer, peer)) {
            return;
        }
        ClearConnection();
        Log.Information($"Relay disconnected: {peer.Address}, Reason: {disconnectInfo.Reason}");

        if (!ReferenceEquals(NetworkManager.RelayHost, this)) {
            return;
        }
        NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Failed;
        if (!_transport.ShutdownRequested) {
            bool retry = !_hasRetried;
            _hasRetried = true;
            if (retry) {
                Log.Information("Attempting to retry to create relay host.");
                NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Creating;
            }
            int generation = _transport.Generation;
            _ = Task.Run(() => FinishDisconnectAsync(generation, retry));
        }
    }

    private void ClearConnection() {
        _relayPeer = null;
        IsConnected = false;
        RoomCode = null;
        GlobalCode = null;
        PacketReceiveSession.RetireServerSessions(_sessions);
    }

    private async Task FinishDisconnectAsync(int generation, bool retry) {
        IPEndPoint nextAddress = null;
        Exception failure = null;
        if (retry) {
            try {
                nextAddress = await CenterServerClient.GetBestRelayEndPointAsync(2);
            }
            catch (Exception ex) {
                failure = ex;
            }
        }

        Dispatcher.Dispatch(() => {
            if (_transport.ShutdownRequested || _transport.Generation != generation || !ReferenceEquals(NetworkManager.RelayHost, this)) {
                return;
            }

            // 断线回调结束后释放旧端点，再开启下一次连接。
            _transport.Stop(flushDisconnectEvents: false);
            if (nextAddress != null) {
                try {
                    Start(nextAddress);
                }
                catch (Exception ex) {
                    failure = ex;
                }
            }
            if (failure != null) {
                Log.Warning($"Failed to retry relay host: {failure.Message}");
                NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Failed;
            }
        });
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
