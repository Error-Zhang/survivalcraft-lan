using System.Reflection;
using Engine;
using Game;
using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("Engine dispatcher")]
public sealed class MultiplayerClientSessionDispatchTest : IDisposable {
    readonly Func<ClientSession> m_previousSession = NetworkManager.MySessionFunc;
    readonly Action m_previousStop = NetworkManager.StopAction;
    readonly Dictionary<string, Screen> m_previousScreens = ScreensManager.m_screens;
    ClientSession m_current;

    public MultiplayerClientSessionDispatchTest() {
        NetworkManager.MySessionFunc = () => m_current;
    }

    public void Dispose() {
        NetworkManager.MySessionFunc = m_previousSession;
        NetworkManager.StopAction = m_previousStop;
        ScreensManager.m_screens = m_previousScreens;
    }

    [Fact]
    public void SwitchingSessionDuringDispatchSkipsTheRemainingOldPackets() {
        Guid sharedAccount = Guid.NewGuid();
        PacketReceiveSession previous = new() { NetworkGuid = sharedAccount };
        PacketReceiveSession replacement = new() { NetworkGuid = sharedAccount };
        m_current = previous;
        ProbePacket first = new((packet, server) => {
            Assert.False(server);
            Assert.Same(previous, packet.From);
            m_current = replacement;
        });
        ProbePacket stale = new((_, _) => throw new InvalidOperationException("旧会话包进入新连接"));
        ProbePacket fresh = new((packet, _) => Assert.Same(replacement, packet.From));

        previous.DispatchClientPackets([first, stale]);
        replacement.DispatchClientPackets([fresh]);

        Assert.Same(previous, first.From);
        Assert.Null(stale.From);
        Assert.Same(replacement, fresh.From);
    }

    [Fact]
    public void ProjectReplyAdvancesOnlyWhenTheCurrentLoadingScreenAcceptsIt() {
        Guid sharedAccount = Guid.NewGuid();
        ClientSession previous = new() { NetworkGuid = sharedAccount };
        ClientSession replacement = new() { NetworkGuid = sharedAccount };
        m_current = replacement;
        ScreensManager.m_screens = [];

        new ProjectPacket([]) { From = previous }.Handle(false);
        new ProjectPacket([]) { From = replacement }.Handle(false);

        Assert.Equal(NetworkState.NotConnected, previous.NetworkState);
        Assert.Equal(NetworkState.NotConnected, replacement.NetworkState);
    }

    [Fact]
    public void StopClearsRelayHostStatusWhenTheTransportThrows() {
        RelayHostCodeStatus previousStatus = NetworkManager.RelayHostCodeStatus;
        InvalidOperationException failure = new("测试传输关闭失败。");
        NetworkManager.StopAction = () => throw failure;
        NetworkManager.RelayHostCodeStatus = RelayHostCodeStatus.Creating;
        try {
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(NetworkManager.Stop));
            Assert.Equal(RelayHostCodeStatus.Inactive, NetworkManager.RelayHostCodeStatus);
        }
        finally {
            NetworkManager.RelayHostCodeStatus = previousStatus;
        }
    }

    [Fact]
    public void DeferredProtocolErrorDoesNotStopAReplacementSession() {
        ClientSession previous = new();
        ClientSession replacement = new() { NetworkGuid = previous.NetworkGuid };
        m_current = previous;
        int stopCount = 0;
        NetworkManager.StopAction = () => stopCount++;
        ProjectPacket reply = new([]) { From = previous };
        typeof(ProjectPacket).GetField("m_protocolVersion", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(reply, "TestPreviousVersion");
        Dispatcher.Initialize();
        try {
            Exception workerError = null;
            Thread worker = new(() => workerError = Record.Exception(() => reply.Handle(false))) { IsBackground = true };
            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
            Assert.Null(workerError);
            m_current = replacement;
            Dispatcher.ExecuteActionsOnCurrentThread();

            Assert.Equal(0, stopCount);
            Assert.Equal(NetworkState.NotConnected, replacement.NetworkState);
        }
        finally {
            Dispatcher.Shutdown();
        }
    }

    sealed class ProbePacket(Action<ProbePacket, bool> handle) : Packet {
        public override byte ID => 0;

        public override void Handle(bool isServer) => handle(this, isServer);

        public override void Serialize(PacketSerializer archive) { }
    }
}
