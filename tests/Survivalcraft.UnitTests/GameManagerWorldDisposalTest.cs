using System.Runtime.CompilerServices;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class GameManagerWorldDisposalTest : IDisposable {
    readonly Project m_previousProject = GameManager.m_project;
    readonly SubsystemUpdate m_previousUpdate = GameManager.m_subsystemUpdate;
    readonly WorldInfo m_previousWorld = GameManager.m_worldInfo;
    readonly Func<bool> m_previousServerRunning = NetworkManager.IsServerRunningFunc;
    readonly Action m_previousStop = NetworkManager.StopAction;
    readonly RelayHostCodeStatus m_previousRelayStatus = NetworkManager.RelayHostCodeStatus;
    readonly CommunityServerManager.Info m_previousCommunity = CommunityServerManager.CurrentChineseInfo;
    readonly bool m_previousFixedSeed = SettingsManager.LetRamdomStatic;

    public GameManagerWorldDisposalTest() {
        GameManager.m_project = null;
        GameManager.m_subsystemUpdate = null;
        GameManager.m_worldInfo = null;
        NetworkManager.IsServerRunningFunc = static () => false;
        NetworkManager.StopAction = null;
        SettingsManager.LetRamdomStatic = false;
        // 空项目没有游玩会话，凭据恢复只检查这个测试地址对应的本地文件。
        CommunityServerManager.CurrentChineseInfo = new(CommunityServerManager.Type.Chinese, "Test", $"https://{Guid.NewGuid():N}.invalid");
    }

    [Fact]
    public void NetworkStopAndProjectDisposedCanReenterWithoutClosingTwice() {
        List<string> calls = [];
        RecordingProject project = new(() => calls.Add("dispose"));
        InstallProject(project);
        int stops = 0;
        int notifications = 0;
        NetworkManager.IsServerRunningFunc = static () => true;
        NetworkManager.StopAction = () => {
            calls.Add("stop");
            if (++stops == 1) {
                GameManager.DisposeProject();
            }
        };
        void OnDisposed(Project closing) {
            calls.Add("notify");
            Assert.Same(project, closing);
            if (++notifications == 1) {
                GameManager.DisposeProject();
            }
        }

        GameManager.ProjectDisposed += OnDisposed;
        try {
            GameManager.DisposeProject();
            GameManager.DisposeProject();
        }
        finally {
            GameManager.ProjectDisposed -= OnDisposed;
        }

        Assert.Equal(["stop", "notify", "dispose"], calls);
        Assert.Equal(1, project.DisposeCount);
        AssertGameManagerCleared();
    }

    [Fact]
    public void AThrowingDisposalSubscriberDoesNotBlockLaterCallbacksOrCleanup() {
        InvalidOperationException failure = new("模拟世界关闭回调异常。");
        RecordingProject project = new();
        InstallProject(project);
        Project notified = null;
        void Fail(Project _) => throw failure;
        void Record(Project closing) => notified = closing;
        const string hookName = nameof(ModLoader.OnProjectDisposed);
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previousHook);
        RecordingDisposedHook observer = new();
        ModsManager.ModHook hook = new(hookName);
        hook.Add(observer);
        ModsManager.SetHookForTesting(hookName, hook);
        GameManager.ProjectDisposed += Fail;
        GameManager.ProjectDisposed += Record;
        try {
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(GameManager.DisposeProject));
        }
        finally {
            GameManager.ProjectDisposed -= Fail;
            GameManager.ProjectDisposed -= Record;
            if (previousHook == null) {
                ModsManager.RemoveHookForTesting(hookName);
            }
            else {
                ModsManager.SetHookForTesting(hookName, previousHook);
            }
        }

        Assert.Same(project, notified);
        Assert.Equal(1, project.DisposeCount);
        Assert.Equal(1, observer.Calls);
        AssertGameManagerCleared();
    }

    [Fact]
    public void LoadingWithoutAnUpdateSubsystemDisposesTheCandidateAndClearsNetworkMode() {
        RecordingProject candidate = new();
        WorldInfo world = CreateWorld();
        bool networkModeWhileCreating = false;

        Exception error = Assert.Throws<Exception>(() => GameManager.LoadWorld(true, world, () => {
            networkModeWhileCreating = GameManager.IsNetworkProject;
            return candidate;
        }));

        Assert.Contains(nameof(SubsystemUpdate), error.Message);
        Assert.True(networkModeWhileCreating);
        Assert.Equal(1, candidate.DisposeCount);
        AssertGameManagerCleared();
    }

    public void Dispose() {
        NetworkManager.IsServerRunningFunc = m_previousServerRunning;
        NetworkManager.StopAction = m_previousStop;
        NetworkManager.RelayHostCodeStatus = m_previousRelayStatus;
        CommunityServerManager.CurrentChineseInfo = m_previousCommunity;
        SettingsManager.LetRamdomStatic = m_previousFixedSeed;
        GameManager.m_project = m_previousProject;
        GameManager.m_subsystemUpdate = m_previousUpdate;
        GameManager.m_worldInfo = m_previousWorld;
    }

    static void InstallProject(Project project) {
        GameManager.m_project = project;
        GameManager.m_subsystemUpdate = new SubsystemUpdate();
        GameManager.m_worldInfo = CreateWorld();
    }

    static WorldInfo CreateWorld() => (WorldInfo)RuntimeHelpers.GetUninitializedObject(typeof(WorldInfo));

    static void AssertGameManagerCleared() {
        Assert.Null(GameManager.Project);
        Assert.Null(GameManager.m_subsystemUpdate);
        Assert.Null(GameManager.WorldInfo);
        Assert.False(GameManager.IsNetworkProject);
    }

    sealed class RecordingProject(Action onDispose = null) : Project {
        public int DisposeCount { get; private set; }

        public override void Dispose() {
            DisposeCount++;
            onDispose?.Invoke();
        }
    }

    sealed class RecordingDisposedHook : ModLoader {
        public int Calls { get; private set; }

        public override void OnProjectDisposed() => Calls++;
    }
}
