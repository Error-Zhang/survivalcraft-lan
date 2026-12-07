using System.Net;
using System.Xml.Linq;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("Engine dispatcher")]
public sealed class GameLoadingScreenLifecycleTest {
    static readonly IPEndPoint s_endPoint = new(IPAddress.Loopback, 14782);

    [Fact]
    public void RestartedRemoteLoadAcceptsOnlyTheCurrentSessionAndClearsItsPreviousReply() {
        using Fixture fixture = new();
        GameLoadingScreen screen = fixture.CreateScreen();
        ClientSession old = new() { NetworkState = NetworkState.Connected };
        ClientSession first = new() { NetworkState = NetworkState.Connected };
        ClientSession second = new() { NetworkState = NetworkState.Connected };
        fixture.Session = first;

        screen.Enter([null, null, s_endPoint]);
        Assert.False(screen.ReplyCall(first, [1]));
        screen.Update();
        Assert.Equal(s_endPoint, Assert.Single(fixture.Connections));
        Assert.False(screen.ReplyCall(old, [1]));
        Assert.True(screen.ReplyCall(first, [2]));
        Assert.False(screen.ReplyCall(first, [3]));

        screen.Leave();
        Assert.Equal(1, fixture.Stops);
        Assert.False(screen.ReplyCall(first, [4]));

        fixture.Session = second;
        screen.Enter([null, null, s_endPoint]);
        Assert.False(screen.ReplyCall(second, [5]));
        screen.Update();
        screen.Update();

        Assert.Equal(2, fixture.Connections.Count);
        Assert.False(screen.ReplyCall(first, [6]));
        Assert.True(screen.ReplyCall(second, [7]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SnapshotFromAReplacedConnectionIsDiscardedBeforeItCanLoad(bool updateBeforeReply) {
        using Fixture fixture = new();
        GameLoadingScreen screen = fixture.CreateScreen();
        ClientSession first = new() { NetworkState = NetworkState.Connected };
        ClientSession replacement = new() { NetworkState = NetworkState.Connected };
        fixture.Session = first;
        screen.Enter([null, null, s_endPoint]);
        screen.Update();
        screen.Update();
        Assert.True(screen.ReplyCall(first, [1]));

        fixture.Session = replacement;
        if (updateBeforeReply) {
            screen.Update();
        }

        Assert.False(screen.ReplyCall(first, [2]));
        Assert.True(screen.ReplyCall(replacement, [3]));
    }

    sealed class Fixture : IDisposable {
        readonly Func<ClientSession> m_previousSession = NetworkManager.MySessionFunc;
        readonly Action<IPEndPoint> m_previousConnect = NetworkManager.ConnectServerAction;
        readonly Action m_previousStop = NetworkManager.StopAction;
        readonly RelayHostCodeStatus m_previousRelayStatus = NetworkManager.RelayHostCodeStatus;
        readonly Dictionary<string, Screen> m_previousScreens = ScreensManager.m_screens;
        readonly ScreensManager.AnimationData m_previousAnimation = ScreensManager.m_animationData;
        readonly string m_previousOperation = ProgressManager.OperationName;
        readonly float m_previousProgress = ProgressManager.Progress;
        readonly Dictionary<string, List<object>> m_previousCache = [];
        GameLoadingScreen m_screen;
        public ClientSession Session { get; set; }
        public List<IPEndPoint> Connections { get; } = [];
        public int Stops { get; private set; }

        public Fixture() {
            Dispatcher.Initialize();
            ScreensManager.m_screens = [];
            ScreensManager.m_animationData = null;
            NetworkManager.MySessionFunc = () => Session;
            NetworkManager.ConnectServerAction = Connections.Add;
            NetworkManager.StopAction = () => Stops++;
            CacheXml("Screens/GameLoadingScreen", """<Screen xmlns="runtime-namespace:Game" />""");
            CacheXml("Dialogs/UnSeasonSpawnDialog", """
                <Dialog xmlns="runtime-namespace:Game">
                    <LabelWidget Name="UnSeasonSpawnDialog.LargeLabel" />
                    <LabelWidget Name="UnSeasonSpawnDialog.SmallLabel" />
                    <ValueBarWidget Name="UnSeasonSpawnDialog.Progress" />
                </Dialog>
                """);
        }

        public GameLoadingScreen CreateScreen() => m_screen = new GameLoadingScreen();

        void CacheXml(string path, string xml) {
            ContentManager.Caches.TryGetValue(path, out List<object> previous);
            m_previousCache.Add(path, previous);
            ContentManager.Caches[path] = [XElement.Parse(xml)];
        }

        public void Dispose() {
            try {
                if (m_screen != null) {
                    m_screen.Leave();
                    DialogsManager.DismissDialogsOwnedBy(m_screen);
                }
            }
            finally {
                NetworkManager.MySessionFunc = m_previousSession;
                NetworkManager.ConnectServerAction = m_previousConnect;
                NetworkManager.StopAction = m_previousStop;
                NetworkManager.RelayHostCodeStatus = m_previousRelayStatus;
                ScreensManager.m_screens = m_previousScreens;
                ScreensManager.m_animationData = m_previousAnimation;
                ProgressManager.OperationName = m_previousOperation;
                ProgressManager.Progress = m_previousProgress;
                foreach ((string path, List<object> cache) in m_previousCache) {
                    if (cache == null) {
                        ContentManager.Caches.TryRemove(path, out _);
                    }
                    else {
                        ContentManager.Caches[path] = cache;
                    }
                }
                Dispatcher.Shutdown();
            }
        }
    }
}
