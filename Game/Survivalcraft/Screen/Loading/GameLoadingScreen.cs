using System.Net;
using System.Xml.Linq;
using Engine;

namespace Game;

public class GameLoadingScreen : Screen {
    const string LanguageKey = nameof(GameLoadingScreen);

    LoadRequest m_request;
    LoadStage m_stage;
    byte[] m_networkProjectData;
    ClientSession m_replySession;
    UnSeasonSpawnDialog m_connectionDialog;
    string m_progressMessage;
    int m_progressDots = -1;

    public WorldInfo PendingLocalWorld => (m_request as LocalRequest)?.World;

    public GameLoadingScreen() {
        LoadContents(this, ContentManager.Get<XElement>("Screens/GameLoadingScreen"));
    }

    public override void Enter(object[] parameters) {
        LoadRequest request = ParseRequest(parameters);
        if (m_request != null) {
            Leave();
        }
        m_request = request;
        m_networkProjectData = null;
        m_replySession = null;
        m_stage = LoadStage.WaitingForFade;
        ProgressManager.UpdateProgress("Loading World", 0f);

        OriginalCommunityContentScreen community = ScreensManager.FindScreen<OriginalCommunityContentScreen>("OriginalCommunityContent");
        if (community != null) {
            community.m_listPanel.ClearItems();
            community.m_listPanel.ScrollPosition = 0f;
            community.m_itemsCacheExpiryTime = 0;
        }
    }

    public override void Leave() {
        LoadStage stage = m_stage;
        bool leavingConnection = m_request is RemoteRequest && IsWaitingForNetwork(stage);
        ClearRequest();
        if (leavingConnection) {
            StopConnection();
        }
    }

    public override void Update() {
        if (m_request == null) {
            return;
        }
        if (Input.Back || Input.Cancel) {
            ReturnFromLoading();
            return;
        }

        try {
            switch (m_stage) {
                case LoadStage.WaitingForFade when !ScreensManager.IsAnimating:
                    BeginRequest();
                    break;
                case LoadStage.RestoringSnapshot:
                    RestoreWorld((LocalRequest)m_request);
                    break;
                case LoadStage.LoadingLocal:
                    LoadLocalWorld((LocalRequest)m_request);
                    break;
                case LoadStage.WaitingForNetwork:
                    WaitForConnection();
                    break;
                case LoadStage.WaitingForProject:
                    LoadNetworkWorldWhenReady();
                    break;
            }
        }
        catch (Exception error) {
            ReturnFromLoading(error);
        }
    }

    public bool ReplyCall(ClientSession session, byte[] projectData) {
        if (session == null || !ReferenceEquals(session, NetworkManager.MySession)
            || m_request is not RemoteRequest || !IsWaitingForNetwork(m_stage) || ReferenceEquals(m_replySession, session)) {
            return false;
        }

        m_networkProjectData = projectData ?? throw new ArgumentNullException(nameof(projectData));
        m_replySession = session;
        return true;
    }

    void BeginRequest() {
        if (m_request is LocalRequest local) {
            m_stage = string.IsNullOrEmpty(local.Snapshot) ? LoadStage.LoadingLocal : LoadStage.RestoringSnapshot;
            return;
        }

        RemoteRequest remote = (RemoteRequest)m_request;
        m_stage = LoadStage.WaitingForNetwork;
        UnSeasonSpawnDialog dialog = new();
        m_connectionDialog = dialog;
        SetConnectionProgress("连接服务器", 0.2f);
        if (remote.Relay is { } relay) {
            NetworkManager.ConnectRelay(relay.EndPoint, relay.RoomCode);
        }
        else {
            NetworkManager.ConnectServer(remote.EndPoint);
        }
        if (ReferenceEquals(m_request, remote)) {
            DialogsManager.ShowDialog(this, dialog);
        }
    }

    void WaitForConnection() {
        SetConnectionProgress("等待服务器响应", 0.25f);
        if (NetworkManager.MyState != NetworkState.Connected) {
            return;
        }

        m_stage = LoadStage.WaitingForProject;
        ModsManager.HookAction(nameof(ModLoader.OnNetworkPlayerStateChanged), loader => loader.OnNetworkPlayerStateChanged(NetworkState.Connected));
    }

    void LoadNetworkWorldWhenReady() {
        if (NetworkManager.MyState != NetworkState.Connected) {
            ReturnFromLoading();
            return;
        }

        SetConnectionProgress("等待 Project 和材质", 0.4f);
        if (m_networkProjectData is not byte[] data) {
            return;
        }
        if (!ReferenceEquals(m_replySession, NetworkManager.MySession)) {
            m_networkProjectData = null;
            m_replySession = null;
            return;
        }

        SetConnectionProgress("加载服务器 Project", 0.6f);
        LoadRequest request = m_request;
        GameManager.LoadProject(data, FindGamesWidget());
        if (!ReferenceEquals(m_request, request)) {
            return;
        }
        ModsManager.HookAction(nameof(ModLoader.OnNetworkPlayerStateChanged), loader => loader.OnNetworkPlayerStateChanged(NetworkState.ProjectLoaded));
        FinishLoading();
    }

    void RestoreWorld(LocalRequest request) {
        GameManager.DisposeProject();
        WorldsManager.RestoreWorldFromSnapshot(request.World.DirectoryName, request.Snapshot);
        m_stage = LoadStage.LoadingLocal;
    }

    void LoadLocalWorld(LocalRequest request) {
        GameManager.LoadProject(request.World, FindGamesWidget());
        if (!ReferenceEquals(m_request, request)) {
            return;
        }
        if (Program.IsDebugMultiplayerHost) {
            SubsystemPlayers players = GameManager.Project.FindSubsystem<SubsystemPlayers>(throwOnError: true);
            if (!players.PlayersData.Any(player => player.IsMainPlayer)) {
                // 开始监听前预留主玩家编号，防止连接中的客户端抢先注册。
                players.AddPlayerData(new PlayerData(GameManager.Project));
            }
        }

        string lanError = null;
        if (request.World.WorldSettings.SessionRules.OpenToLan || request.ReopenLan || request.StartRelay || Program.IsDebugMultiplayerHost) {
            if (!NetworkManager.TryStartLanHost(out lanError) && Program.IsDebugMultiplayerHost) {
                throw new InvalidOperationException(lanError);
            }
            if (lanError == null && request.StartRelay) {
                _ = NetworkManager.StartRelayHostAsync();
            }
        }

        if (request.Snapshot == "AdventureRestart" && NetworkManager.IsClientRunning) {
            ModsManager.HookAction(nameof(ModLoader.OnNetworkPlayerIntoPlaying), loader => loader.OnNetworkPlayerIntoPlaying());
        }
        FinishLoading();
        if (lanError != null) {
            DialogsManager.Alert(LanguageControl.GetContentWidgets("LanMultiplayer", "Room"), lanError);
        }
    }

    void FinishLoading() {
        m_stage = LoadStage.Completed;
        m_networkProjectData = null;
        m_replySession = null;
        ScreensManager.SwitchScreen("Game");
    }

    void ReturnFromLoading(Exception error = null) {
        Screen previous = ScreensManager.PreviousScreen;
        ClearRequest();
        StopConnection();
        try {
            GameManager.DisposeProject();
        }
        catch (Exception cleanupError) {
            Log.Error(cleanupError);
        }

        if (previous != null && !ReferenceEquals(previous, this)) {
            ScreensManager.SwitchScreen(previous);
        }
        else {
            ScreensManager.SwitchScreen("MainMenu");
        }
        if (error == null) {
            return;
        }

        Log.Error(error);
        DialogsManager.ShowDialog(null, new MessageDialog(
            LanguageControl.Get(LanguageKey, 1),
            ExceptionManager.MakeFullErrorMessage(error),
            LanguageControl.Get("Usual", "ok"),
            null,
            null
        ));
    }

    void ClearRequest() {
        m_stage = LoadStage.Inactive;
        m_request = null;
        m_networkProjectData = null;
        m_replySession = null;
        if (m_connectionDialog != null) {
            DialogsManager.HideDialog(m_connectionDialog);
            m_connectionDialog = null;
        }
        m_progressMessage = null;
        m_progressDots = -1;
    }

    void SetConnectionProgress(string message, float progress) {
        int dots = (int)Time.RealTime % 4;
        if (m_progressMessage != message || m_progressDots != dots) {
            m_progressMessage = message;
            m_progressDots = dots;
            m_connectionDialog.LargeMessage = dots == 0 ? message : message + new string('.', dots);
        }
        m_connectionDialog.Progress = progress;
    }

    static bool IsWaitingForNetwork(LoadStage stage) => stage is LoadStage.WaitingForNetwork or LoadStage.WaitingForProject;

    static void StopConnection() {
        try {
            NetworkManager.Stop();
        }
        catch (Exception cleanupError) {
            Log.Error(cleanupError);
        }
    }

    static ContainerWidget FindGamesWidget() =>
        ScreensManager.FindScreen<GameScreen>("Game").Children.Find<ContainerWidget>("GamesWidget");

    static LoadRequest ParseRequest(object[] parameters) {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Length > 0 && parameters[0] is WorldInfo world) {
            string snapshot = parameters.Length > 1 ? (string)parameters[1] : null;
            bool startRelay = parameters.Length > 2 && parameters[2] is true;
            bool reopenLan = snapshot == "AdventureRestart" && NetworkManager.IsServerRunning;
            return new LocalRequest(world, snapshot, startRelay, reopenLan);
        }
        return parameters.Length > 2 ? parameters[2] switch {
            RelayJoinInfo relay => new RemoteRequest(null, relay),
            IPEndPoint endPoint => new RemoteRequest(endPoint, null),
            _ => throw new ArgumentException("缺少联机服务器地址。", nameof(parameters))
        } : throw new ArgumentException("缺少待加载的世界或服务器地址。", nameof(parameters));
    }

    enum LoadStage {
        Inactive,
        WaitingForFade,
        RestoringSnapshot,
        LoadingLocal,
        WaitingForNetwork,
        WaitingForProject,
        Completed
    }

    abstract record LoadRequest;
    sealed record LocalRequest(WorldInfo World, string Snapshot, bool StartRelay, bool ReopenLan) : LoadRequest;
    sealed record RemoteRequest(IPEndPoint EndPoint, RelayJoinInfo Relay) : LoadRequest;
}
