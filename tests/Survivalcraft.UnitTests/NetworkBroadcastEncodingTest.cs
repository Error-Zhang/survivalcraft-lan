using System.Net;
using Game;
using Game.Network;
using LiteNetLib;
using Survivalcraft.Transport;
using Survivalcraft.Transport.LiteNetLib;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class NetworkBroadcastEncodingTest {
    const int FragmentSize = 256;
    static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(8);

    [Fact]
    public void LanBroadcastEncodesOnceAndPreservesTargetsAndOrdering() {
        int previousPort = SettingsManager.ServerPort;
        int previousFragmentSize = SettingsManager.NetworkChunkSize;
        NetworkServer server = new();
        Receiver[] receivers = [];
        try {
            SettingsManager.ServerPort = 0;
            SettingsManager.NetworkChunkSize = FragmentSize;
            GameRuntimeServices.ConfigureApplicationFromSettings();
            server.Start();
            CheckEmptyBroadcast(server.Board);
            receivers = Enumerable.Range(0, 4).Select(_ => new Receiver(relay: false)).ToArray();
            List<ClientSession> sessions = [];
            foreach (Receiver receiver in receivers) {
                receiver.Manager.Connect(new IPEndPoint(IPAddress.Loopback, server.Port), ConnectPacket.LanConnectionKey);
                int expectedCount = sessions.Count + 1;
                PumpUntil(() => server.Sessions.Count == expectedCount && receiver.Peer != null, Pump);
                ClientSession session = Assert.Single(server.Sessions.Except(sessions));
                sessions.Add(session);
            }
            CheckBroadcast(server.Board, sessions, index => receivers[index].Payloads(0), Pump);
        }
        finally {
            server.Stop();
            foreach (Receiver receiver in receivers) {
                receiver.Dispose();
            }
            SettingsManager.ServerPort = previousPort;
            SettingsManager.NetworkChunkSize = previousFragmentSize;
            GameRuntimeServices.ConfigureApplicationFromSettings();
        }

        void Pump() {
            server.Update();
            foreach (Receiver receiver in receivers) {
                receiver.Manager.PollEvents();
            }
        }
    }

    [Fact]
    public void RelayBroadcastEncodesOnceAndPreservesDestinationIdsAndOrdering() {
        using Receiver relay = new(relay: true);
        int previousFragmentSize = SettingsManager.NetworkChunkSize;
        RelayHost previousHost = NetworkManager.RelayHost;
        RelayHostCodeStatus previousStatus = NetworkManager.RelayHostCodeStatus;
        RelayHost host = new();
        try {
            SettingsManager.NetworkChunkSize = FragmentSize;
            GameRuntimeServices.ConfigureApplicationFromSettings();
            NetworkManager.RelayHost = host;
            host.Start(new IPEndPoint(IPAddress.Loopback, relay.Manager.LocalPort));
            PumpUntil(() => relay.RoomRequestReceived, Pump);
            CheckEmptyBroadcast(host.Board);
            List<ClientSession> sessions = [];
            for (int id = 1; id <= 4; id++) {
                var frame = RelayFrameAdapter.Begin(RelayMessageType.PeerJoined);
                frame.Put(id);
                relay.Peer.Send(frame, DeliveryMethod.ReliableOrdered);
                int expectedCount = id;
                PumpUntil(() => host.Sessions.Count == expectedCount, Pump);
                sessions.Add(Assert.Single(host.Sessions.Except(sessions)));
            }
            CheckBroadcast(host.Board, sessions, index => relay.Payloads(index + 1), Pump);
        }
        finally {
            host.Disconnect();
            NetworkManager.RelayHost = previousHost;
            NetworkManager.RelayHostCodeStatus = previousStatus;
            SettingsManager.NetworkChunkSize = previousFragmentSize;
            GameRuntimeServices.ConfigureApplicationFromSettings();
        }

        void Pump() {
            host.Update();
            relay.Manager.PollEvents();
        }
    }

    static void CheckBroadcast(Action<Packet> board, List<ClientSession> sessions, Func<int, List<byte[]>> deliveries, Action pump) {
        CountingPacket gated = new(7);
        board(gated);
        Assert.Equal(0, gated.SerializeCount);

        sessions[1].NetworkState = NetworkState.Playing;
        sessions[2].NetworkState = NetworkState.Playing;
        sessions[3].NetworkState = NetworkState.Playing;
        CountingPacket first = new(40) { Except = sessions[3] };
        CountingPacket second = new(41) { Except = sessions[3] };
        CountingPacket directed = new(42) { To = sessions[3], Except = sessions[3] };
        board(first);
        board(second);
        board(directed);
        PumpUntil(() => deliveries(1).Count >= 2 && deliveries(2).Count >= 2 && deliveries(3).Count >= 1, pump);

        Assert.Equal(1, first.SerializeCount);
        Assert.Equal(1, second.SerializeCount);
        Assert.Equal(1, directed.SerializeCount);
        byte[] firstBytes = PacketCodec.Encode(first);
        byte[] secondBytes = PacketCodec.Encode(second);
        Assert.Collection(deliveries(1), packet => Assert.Equal(firstBytes, packet), packet => Assert.Equal(secondBytes, packet));
        Assert.Collection(deliveries(2), packet => Assert.Equal(firstBytes, packet), packet => Assert.Equal(secondBytes, packet));
        Assert.Equal(PacketCodec.Encode(directed), Assert.Single(deliveries(3)));
        Assert.Empty(deliveries(0));

        CountingPacket failedEncode = new(43) { Except = sessions[3], FailNextEncode = true };
        CountingPacket failedSend = new(44) { Except = sessions[3], FailNextSend = true };
        board(failedEncode);
        board(failedSend);
        PumpUntil(() => deliveries(2).Count >= 4, pump);

        Assert.Equal(2, failedEncode.SerializeCount);
        Assert.Equal(1, failedSend.SerializeCount);
        Assert.Equal(PacketCodec.Encode(failedEncode), deliveries(2)[2]);
        Assert.Equal(PacketCodec.Encode(failedSend), deliveries(2)[3]);
        Assert.Equal(2, deliveries(1).Count);
        Assert.Single(deliveries(3));
        Assert.Empty(deliveries(0));
    }

    static void CheckEmptyBroadcast(Action<Packet> board) {
        CountingPacket empty = new(6);
        board(empty);
        Assert.Equal(0, empty.SerializeCount);
    }

    static void PumpUntil(Func<bool> condition, Action pump) => Assert.True(SpinWait.SpinUntil(() => {
        pump();
        return condition();
    }, s_timeout));

    sealed class Receiver : IDisposable {
        readonly PacketReassembler<int> m_fragments = new(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(1));
        readonly Dictionary<int, List<byte[]>> m_received = [];
        readonly bool m_relay;
        public readonly NetManager Manager;
        public NetPeer Peer { get; private set; }
        public bool RoomRequestReceived { get; private set; }

        public Receiver(bool relay) {
            m_relay = relay;
            EventBasedNetListener listener = new();
            listener.PeerConnectedEvent += peer => Peer = peer;
            string key = relay ? RelayFrameCodec.ConnectionKey : ConnectPacket.LanConnectionKey;
            listener.ConnectionRequestEvent += request => request.AcceptIfKey(key);
            listener.NetworkReceiveEvent += OnReceive;
            Manager = new NetManager(listener) { ChannelsCount = RelayFrameCodec.ChannelsCount };
            Assert.True(Manager.Start());
        }

        public List<byte[]> Payloads(int id) {
            if (!m_received.TryGetValue(id, out List<byte[]> packets)) {
                packets = [];
                m_received.Add(id, packets);
            }
            return packets;
        }

        void OnReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod delivery) {
            try {
                int id = 0;
                ReadOnlySpan<byte> frame;
                if (m_relay) {
                    Assert.True(RelayFrameAdapter.TryReadHeader(reader, out RelayMessageType type));
                    if (type == RelayMessageType.CreateRoom) {
                        RoomRequestReceived = true;
                        return;
                    }
                    Assert.Equal(RelayMessageType.DataToPeer, type);
                    id = reader.GetInt();
                    frame = reader.GetBytesWithLength();
                }
                else {
                    frame = reader.GetRemainingBytesSpan();
                }
                Assert.Equal(DeliveryMethod.ReliableOrdered, delivery);
                Assert.Equal(NetworkChannels.Terrain, channel);
                if (m_fragments.TryReceive(frame, id, FragmentSize, 0, out byte[] payload)) {
                    Payloads(id).Add(payload);
                }
            }
            finally {
                reader.Recycle();
            }
        }

        public void Dispose() => Manager.Stop();
    }

    sealed class CountingPacket : Packet {
        byte[] m_payload = new byte[1600];
        public int SerializeCount;
        public bool FailNextEncode;
        public bool FailNextSend;
        public override byte ID => 254;
        public override byte Channel {
            get {
                if (FailNextSend) {
                    FailNextSend = false;
                    throw new InvalidOperationException("模拟第一个接收端发送失败。");
                }
                return NetworkChannels.Terrain;
            }
        }
        public override NetworkState MinNeedState => NetworkState.Playing;

        public CountingPacket(int seed) => new System.Random(seed).NextBytes(m_payload);

        public override void Serialize(PacketSerializer archive) {
            SerializeCount++;
            if (FailNextEncode) {
                FailNextEncode = false;
                throw new InvalidOperationException("模拟首次序列化失败。");
            }
            archive.Buffer(ref m_payload, 2000);
        }

        public override void Handle(bool isServer) { }
    }
}
