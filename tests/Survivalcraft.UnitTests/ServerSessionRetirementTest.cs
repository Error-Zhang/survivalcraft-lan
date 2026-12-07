using System.Reflection;
using System.Runtime.CompilerServices;
using Game;
using Game.Network;
using GameEntitySystem;
using LiteNetLib;
using Survivalcraft.Transport;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ServerSessionRetirementTest {
    [Fact]
    public void RelayShutdownClearsOnlyItsPlayersAndSnapshotsBeforeReentrantCallbacks() {
        using SessionFixture fixture = new();
        NetworkServer lan = new();
        RelayHost relay = new() { RoomCode = "TestRoom", GlobalCode = "TestCode" };
        PacketReceiveSession lanSession = fixture.AddPlayer(1);
        PacketReceiveSession first = fixture.AddPlayer(2);
        PacketReceiveSession second = fixture.AddPlayer(3);
        Register(lan, (NetPeer)RuntimeHelpers.GetUninitializedObject(typeof(NetPeer)), lanSession);
        Register(relay, 1, first);
        Register(relay, 2, second);
        NetworkManager.ServerSessionsFunc = () => lan.Sessions.Concat(relay.Sessions);
        List<int> removed = [];
        bool revokedBeforeCallbacks = true;
        fixture.Players.PlayerRemoved += player => {
            removed.Add(player.PlayerIndex);
            PacketReceiveSession session = player.PlayerIndex == 2 ? first : second;
            revokedBeforeCallbacks &= relay.Sessions.Count == 0
                && first.NetworkState == NetworkState.NotConnected
                && second.NetworkState == NetworkState.NotConnected
                && fixture.SnapshotsCleared(session);
            if (player.PlayerIndex == 2) {
                relay.Disconnect();
                throw new InvalidOperationException("模拟第一个玩家的离线回调失败");
            }
        };

        relay.Disconnect();
        relay.Disconnect();

        Assert.Equal([2, 3], removed);
        Assert.True(revokedBeforeCallbacks);
        Assert.Empty(relay.Sessions);
        Assert.False(relay.IsConnected);
        Assert.Null(relay.RoomCode);
        Assert.Null(relay.GlobalCode);
        Assert.Same(lanSession, Assert.Single(lan.Sessions));
        Assert.Equal(NetworkState.Playing, lanSession.NetworkState);
        Assert.Equal(1, Assert.Single(fixture.Players.PlayersData).PlayerIndex);
        Assert.True(fixture.SnapshotsCleared(first));
        Assert.True(fixture.SnapshotsCleared(second));
        Assert.True(EntityBodyUpdatePacket.s_lastBodyStates.ContainsKey(lanSession));
        Assert.True(PlayerBodyUpdatePacket.s_playerBodySyncSnapshots.ContainsKey(new(lanSession, 1)));
    }

    [Fact]
    public void LanShutdownRevokesUnflushedSessionsBeforeNotifyingOffline() {
        using SessionFixture fixture = new();
        NetworkServer lan = new();
        PacketReceiveSession session = fixture.AddPlayer(4);
        Register(lan, (NetPeer)RuntimeHelpers.GetUninitializedObject(typeof(NetPeer)), session);
        NetworkManager.ServerSessionsFunc = () => lan.Sessions;
        int notifications = 0;
        bool revokedBeforeCallback = false;
        fixture.Players.PlayerRemoved += _ => {
            notifications++;
            revokedBeforeCallback = lan.Sessions.Count == 0 && session.NetworkState == NetworkState.NotConnected
                && fixture.SnapshotsCleared(session);
            lan.Stop();
        };

        lan.Stop();
        lan.Stop();

        Assert.Equal(1, notifications);
        Assert.True(revokedBeforeCallback);
        Assert.Empty(lan.Sessions);
        Assert.Empty(fixture.Players.PlayersData);
        Assert.True(fixture.SnapshotsCleared(session));
    }

    static void Register<TId>(object transport, TId id, PacketReceiveSession session) where TId : notnull {
        FieldInfo field = transport.GetType().GetField("_sessions", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var registry = (ConnectionRegistry<TId, PacketReceiveSession>)field.GetValue(transport)!;
        Assert.True(registry.TryAdd(id, session));
    }

    sealed class SessionFixture : IDisposable {
        readonly Project m_previousProject = GameManager.m_project;
        readonly Func<IEnumerable<ClientSession>> m_previousSessions = NetworkManager.ServerSessionsFunc;
        readonly Func<bool> m_previousClientRunning = NetworkManager.IsClientRunningFunc;
        readonly Action<Packet> m_previousQueue = NetworkManager.QueueAction;
        readonly List<PacketReceiveSession> m_sessions = [];
        readonly Project m_project = new();
        public readonly SubsystemPlayers Players = new();

        public SessionFixture() {
            m_project.RegisterSubsystem(Players);
            m_project.RegisterSubsystem(new SubsystemNetwork { m_subsystemPlayers = Players, m_subsystemTerrain = new SubsystemTerrain() });
            GameManager.m_project = m_project;
            NetworkManager.IsClientRunningFunc = static () => true;
            NetworkManager.QueueAction = null;
        }

        public PacketReceiveSession AddPlayer(int index) {
            Players.m_playersData.Add(new PlayerData { PlayerIndex = index });
            PacketReceiveSession session = new() { PlayerIndex = index, NetworkState = NetworkState.Playing };
            m_sessions.Add(session);
            EntityBodyUpdatePacket.s_lastBodyStates.Add(session, []);
            PlayerBodyUpdatePacket.s_playerBodySyncSnapshots.Add(new(session, index), default);
            PlayerBodyUpdatePacket.s_playerBodySyncSnapshots.Add(new(null, index), default);
            return session;
        }

        public bool SnapshotsCleared(PacketReceiveSession session) =>
            !EntityBodyUpdatePacket.s_lastBodyStates.ContainsKey(session)
            && !PlayerBodyUpdatePacket.s_playerBodySyncSnapshots.ContainsKey(new(session, session.PlayerIndex))
            && !PlayerBodyUpdatePacket.s_playerBodySyncSnapshots.ContainsKey(new(null, session.PlayerIndex));

        public void Dispose() {
            foreach (PacketReceiveSession session in m_sessions) {
                EntityBodyUpdatePacket.RemoveSnapshotsForSession(session);
                PlayerBodyUpdatePacket.RemoveSnapshotsForSession(session);
                PlayerBodyUpdatePacket.RemoveSnapshotsForPlayer(session.PlayerIndex);
            }
            GameManager.m_project = m_previousProject;
            NetworkManager.ServerSessionsFunc = m_previousSessions;
            NetworkManager.IsClientRunningFunc = m_previousClientRunning;
            NetworkManager.QueueAction = m_previousQueue;
            m_project.Dispose();
        }
    }
}
