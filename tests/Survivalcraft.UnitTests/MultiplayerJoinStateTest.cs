using Game;
using Game.Network;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class MultiplayerJoinStateTest : IDisposable {
    readonly Project m_previousProject = GameManager.Project;
    readonly Func<IEnumerable<ClientSession>> m_previousSessions = NetworkManager.ServerSessionsFunc;
    readonly Action<Packet> m_previousQueue = NetworkManager.QueueAction;
    readonly Project m_project = new();
    readonly List<object> m_emittedPackets = [];

    public MultiplayerJoinStateTest() {
        GameManager.m_project = m_project;
        NetworkManager.QueueAction = m_emittedPackets.Add;
    }

    [Fact]
    public void DuplicateJoinDoesNotChangeTheExistingPlayerSession() {
        ClientSession active = new() { NetworkGuid = Guid.NewGuid(), NetworkState = NetworkState.Playing, PlayerIndex = 4 };
        ClientSession incoming = new() { PlayerIndex = -1 };
        NetworkManager.ServerSessionsFunc = () => [active, incoming];

        new ConnectPacket(active.NetworkGuid) { From = incoming }.Handle(isServer: true);

        Assert.Equal(NetworkState.Playing, active.NetworkState);
        Assert.Equal(NetworkState.NotConnected, incoming.NetworkState);
        Assert.Equal(Guid.Empty, incoming.NetworkGuid);
        Assert.Empty(m_emittedPackets);
    }

    [Theory]
    [InlineData(NetworkState.Connected, NetworkState.Playing)]
    [InlineData(NetworkState.ProjectLoaded, NetworkState.ProjectLoaded)]
    [InlineData(NetworkState.Playing, NetworkState.NotConnected)]
    public void InvalidJoinTransitionKeepsTheServerState(NetworkState current, NetworkState requested) {
        ClientSession session = new() { NetworkState = current, PlayerIndex = 4 };
        new StatePacket(session.PlayerIndex, requested) { From = session }.Handle(isServer: true);

        Assert.Equal(current, session.NetworkState);
        Assert.Empty(m_emittedPackets);
    }

    public void Dispose() {
        NetworkManager.ServerSessionsFunc = m_previousSessions;
        NetworkManager.QueueAction = m_previousQueue;
        GameManager.m_project = m_previousProject;
        m_project.Dispose();
    }
}
