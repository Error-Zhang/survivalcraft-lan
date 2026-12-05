using System.Diagnostics;
using System.Net;
using System.Text;
using System.Xml.Linq;
using Engine;

namespace Game;

public class GameLoadingScreen : Screen {

    public WorldInfo m_worldInfo;
    public string m_worldSnapshotName;
    public StateMachine m_stateMachine = new StateMachine();
    public static string fName = "GameLoadingScreen";
    public UnSeasonSpawnDialog spawnDialog = new UnSeasonSpawnDialog();
    private IPEndPoint m_serverEndPoint;
    private RelayJoinInfo m_relayJoinInfo;
    public byte[] m_projectXmlData;
    public bool IsServerReply;
    private string m_password;
    private bool IsAdventureRestart;
    private bool m_startRelayHostWithCenter;
    private bool m_reopenLan;

    public GameLoadingScreen() {
        XElement node = ContentManager.Get<XElement>("Screens/GameLoadingScreen");
        LoadContents(this, node);
        m_stateMachine.AddState("WaitingForFadeIn", null, delegate {
            if (!ScreensManager.IsAnimating) {
                if (string.IsNullOrEmpty(m_worldSnapshotName)) {
                    SetSpwanDialogMessage("连接服务器", 0.2f);
                    if (m_serverEndPoint != null || m_relayJoinInfo != null) {
                        if (m_relayJoinInfo != null) NetworkManager.ConnectRelay(m_relayJoinInfo.EndPoint, m_relayJoinInfo.RoomCode);
                        else NetworkManager.ConnectServer(m_serverEndPoint);
                        DialogsManager.ShowDialog(this, spawnDialog);
                        m_stateMachine.TransitionTo("WaitServerReply");
                    }
                    else {
                        m_stateMachine.TransitionTo("Loading");
                    }
                }
                else {
                    m_stateMachine.TransitionTo("RestoringSnapshot");
                }
            }
        }, null);

        m_stateMachine.AddState("WaitServerReply", delegate {
        }, delegate {
            SetSpwanDialogMessage("等待服务器响应", 0.25f);
            if (NetworkManager.MyState == NetworkState.Connected) {
                m_stateMachine.TransitionTo("Loading");
            }
        }, delegate {
            if (NetworkManager.MyState == NetworkState.Connected) {
                ModsManager.HookAction("OnNetworkPlayerStateChanged", loader => loader.OnNetworkPlayerStateChanged(NetworkState.Connected));
            }
        });
        m_stateMachine.AddState("Loading", null,
        delegate {
            if (m_serverEndPoint != null || m_relayJoinInfo != null) {
                SetSpwanDialogMessage("等待Project和材质", 0.4f);
                if (IsServerReply) {
                    m_stateMachine.TransitionTo("LoadServerReply");
                }
                if (NetworkManager.MyState != NetworkState.Connected) {
                    NetworkManager.Stop();
                }
            }
            else {
                ContainerWidget gamesWidget = ScreensManager.FindScreen<GameScreen>("Game").Children.Find<ContainerWidget>("GamesWidget");
                GameManager.LoadProject(m_worldInfo, gamesWidget);
                if (Program.IsDebugMultiplayerHost) {
                    SubsystemPlayers subsystemPlayers = GameManager.Project.FindSubsystem<SubsystemPlayers>(true);
                    if (!subsystemPlayers.PlayersData.Any(playerData => playerData.IsMainPlayer)) {
                        // Reserve index 0 before the listen socket is opened.
                        // This makes the server authoritative even if a client
                        // sends its create packet immediately after connecting.
                        subsystemPlayers.AddPlayerData(new PlayerData(GameManager.Project));
                    }
                }
                string lanError = null;
                if (m_worldInfo.WorldSettings.OpenToLan || m_reopenLan || m_startRelayHostWithCenter || Program.IsDebugMultiplayerHost) {
                    if (!NetworkManager.TryStartLanHost(out lanError) && Program.IsDebugMultiplayerHost) {
                        throw new InvalidOperationException(lanError);
                    }
                    if (lanError == null && m_startRelayHostWithCenter) {
                        _ = NetworkManager.StartRelayHostAsync();
                    }
                }
                if (IsAdventureRestart && NetworkManager.IsClientRunning) {
                    // 需要注入主玩家的概念
                    ModsManager.HookAction("OnNetworkPlayerIntoPlaying", loader => loader.OnNetworkPlayerIntoPlaying());
                }
                ScreensManager.SwitchScreen("Game");
                if (lanError != null) {
                    DialogsManager.Alert(LanguageControl.GetContentWidgets("LanMultiplayer", "Room"), lanError);
                }
            }
        }, delegate {
            IsServerReply = false;
        });
        m_stateMachine.AddState("LoadServerReply", null, delegate {
            SetSpwanDialogMessage("加载服务器 Project", 0.6f);
            if (NetworkManager.MyState == NetworkState.Connected) {
                try {
                    GameManager.LoadProject(m_projectXmlData, ScreensManager.FindScreen<GameScreen>("Game").Children.Find<ContainerWidget>("GamesWidget"));
                }
                finally {
                    m_projectXmlData = null;
                    IsServerReply = false;
                }
                ModsManager.HookAction("OnNetworkPlayerStateChanged", loader => loader.OnNetworkPlayerStateChanged(NetworkState.ProjectLoaded));
                ScreensManager.SwitchScreen("Game");
            }
        }, null);


        m_stateMachine.AddState("RestoringSnapshot", null, delegate {
            GameManager.DisposeProject();
            WorldsManager.RestoreWorldFromSnapshot(m_worldInfo.DirectoryName, m_worldSnapshotName);
            m_stateMachine.TransitionTo("Loading");
        }, null);
    }

    public void ReplyCall(byte[] projectData) {
        IsServerReply = true;
        m_projectXmlData = projectData;
    }

    private StringBuilder builder = new StringBuilder();

    public void SetSpwanDialogMessage(string msg, float Progress) {
        builder.Clear();
        builder.Append(msg);
        int d = (int)Time.RealTime;
        d %= 4;
        switch (d) {
            case 1:
                builder.Append(".");
                break;
            case 2:
                builder.Append("..");
                break;
            case 3:
                builder.Append("...");
                break;
        }
        spawnDialog.LargeMessage = builder.ToString();
        spawnDialog.Progress = Progress;
    }
    public override void Update() {
        if (Input.Back || Input.Cancel) { 
            ScreensManager.SwitchScreen(ScreensManager.PreviousScreen);
            NetworkManager.Stop();
            GameManager.DisposeProject();
            return;
        }
        try {
            GameManager.UpdateProject();
            m_stateMachine.Update();
        }
        catch (Exception e) {
            Log.Error(e);
            ScreensManager.SwitchScreen(ScreensManager.PreviousScreen);
            NetworkManager.Stop();
            GameManager.DisposeProject();
            DialogsManager.ShowDialog(null, new MessageDialog(LanguageControl.Get(fName, 1), ExceptionManager.MakeFullErrorMessage(e), LanguageControl.Get("Usual", "ok"), null, null));
        }
    }
    public override void Leave() {
        DialogsManager.HideDialog(spawnDialog);
    }

    public override void Enter(object[] parameters) {
        m_startRelayHostWithCenter = false;
        m_reopenLan = false;
        if (parameters.Length >= 1 && parameters[0] is WorldInfo) {
            m_worldInfo = (WorldInfo)parameters[0];
            m_worldSnapshotName = (string)parameters[1];
            m_serverEndPoint = null;
            m_relayJoinInfo = null;
            m_startRelayHostWithCenter = parameters.Length > 2 && parameters[2] is bool startRelayHostWithCenter && startRelayHostWithCenter;
            IsAdventureRestart = m_worldSnapshotName == "AdventureRestart";
            m_reopenLan = IsAdventureRestart && NetworkManager.IsServerRunning;
        }
        else {
            m_worldSnapshotName = null;
            m_serverEndPoint = null;
            m_relayJoinInfo = null;
            IsAdventureRestart = false;
            if (parameters[2] is RelayJoinInfo relayJoinInfo) m_relayJoinInfo = relayJoinInfo;
            else m_serverEndPoint = (IPEndPoint)parameters[2];
            if (parameters.Length == 4) m_password = (string)parameters[3];
        }
        m_stateMachine.TransitionTo("WaitingForFadeIn");
        ProgressManager.UpdateProgress("Loading World", 0f);
        OriginalCommunityContentScreen originalCommunityContentScreen = ScreensManager.FindScreen<OriginalCommunityContentScreen>("OriginalCommunityContent");
        if (originalCommunityContentScreen != null) {
            originalCommunityContentScreen.m_listPanel.ClearItems();
            originalCommunityContentScreen.m_listPanel.ScrollPosition = 0f;
            originalCommunityContentScreen.m_itemsCacheExpiryTime = 0;
        }
    }
}


