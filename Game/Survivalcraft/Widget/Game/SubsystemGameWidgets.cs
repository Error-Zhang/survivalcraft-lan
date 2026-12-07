using Engine;

using GameEntitySystem;
using TemplatesDatabase;

namespace Game;

[SubsystemTemplate("GameWidgets")]
public class SubsystemGameWidgets : Subsystem, IUpdateable {
    readonly List<GameWidget> m_updateViews = [];
    bool m_updatingViews;
    bool m_disposed;

    public const int MaxMassageCount = 200;

    public SubsystemPlayers m_subsystemPlayers;

    public List<GameWidget> m_gameWidgets = new List<GameWidget>();

    public GameWidget mainPlayerWidget;

    public GamesWidget GamesWidget {
        get;
        set;
    }

    public ReadOnlyList<GameWidget> GameWidgets {
        get {
            return new ReadOnlyList<GameWidget>(m_gameWidgets);
        }
    }

    public SubsystemTerrain SubsystemTerrain {
        get;
        set;
    }

    internal event Action<GameWidget> GameWidgetRemoved;

    public UpdateOrder UpdateOrder => UpdateOrder.Views;


    public float CalculateSquaredDistanceFromNearestView(Vector3 p) {
        float num = float.MaxValue;
        foreach (GameWidget gameWidget in m_gameWidgets) {
            float num2 = Vector3.DistanceSquared(p, gameWidget.ActiveCamera.ViewPosition);
            if (num2 < num) {
                num = num2;
            }
        }
        return num;
    }

    public float CalculateDistanceFromNearestView(Vector3 p) {
        return MathUtils.Sqrt(CalculateSquaredDistanceFromNearestView(p));
    }

    public void Update(float dt) {
        if (m_updatingViews) {
            return;
        }
        m_updatingViews = true;
        try {
            // 摄像机回调可增删视图，新视图从下一帧开始更新。
            m_updateViews.AddRange(m_gameWidgets);
            for (int index = 0; index < m_updateViews.Count; index++) {
                GameWidget gameWidget = m_updateViews[index];
                if ((index < m_gameWidgets.Count && ReferenceEquals(m_gameWidgets[index], gameWidget))
                    || m_gameWidgets.Contains(gameWidget)) {
                    gameWidget.ActiveCamera.Update(Time.FrameDuration);
                }
            }
        }
        finally {
            m_updateViews.Clear();
            m_updatingViews = false;
        }
    }

    public override void Load(ValuesDictionary valuesDictionary) {
        m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(throwOnError: true);
        SubsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(throwOnError: true);
        if (GameRuntimeServices.IsHeadless) {
            return;
        }
        GamesWidget = valuesDictionary.GetValue<GamesWidget>("GamesWidget");
        m_subsystemPlayers.PlayerAdded += AddGameWidgetForPlayer;
        m_subsystemPlayers.PlayerRemoved += RemovePlayerGameWidget;
        foreach (PlayerData playersDatum in m_subsystemPlayers.PlayersData) {
            AddGameWidgetForPlayer(playersDatum);
        }
    }

    public override void Save(ValuesDictionary valuesDictionary) {
    }

    public override void Dispose() {
        if (m_disposed) {
            return;
        }
        m_disposed = true;
        if (m_subsystemPlayers != null) {
            m_subsystemPlayers.PlayerAdded -= AddGameWidgetForPlayer;
            m_subsystemPlayers.PlayerRemoved -= RemovePlayerGameWidget;
        }
        List<Exception> errors = null;
        while (m_gameWidgets.Count > 0) {
            try {
                RemoveGameWidget(m_gameWidgets[0]);
            }
            catch (Exception error) {
                (errors ??= []).Add(error);
            }
        }
        GameWidgetRemoved = null;
        if (errors != null) {
            throw new AggregateException(errors);
        }
    }

    public void AddGameWidgetForPlayer(PlayerData playerData) {
        if (m_disposed || GameRuntimeServices.IsHeadless) {
            return;
        }
        var gameWidget = new GameWidget(playerData, playerData.PlayerIndex);
        if (m_disposed) {
            gameWidget.Dispose();
            return;
        }
        m_gameWidgets.Add(gameWidget);
        GamesWidget.Children.Add(gameWidget);
        playerData.GameWidget = gameWidget;
    }

    void RemovePlayerGameWidget(PlayerData playerData) {
        if (playerData.GameWidget is GameWidget gameWidget) {
            RemoveGameWidget(gameWidget);
        }
    }

    public void RemoveGameWidget(GameWidget gameWidget) {
        if (!m_gameWidgets.Remove(gameWidget)) {
            return;
        }

        if (ReferenceEquals(mainPlayerWidget, gameWidget)) {
            mainPlayerWidget = null;
        }
        Action<GameWidget> removedHandlers = GameWidgetRemoved;
        PlayerData playerData = gameWidget.PlayerData;
        try {
            // 出生对话框关闭时仍需要旧视图里的输入层级。
            if (ReferenceEquals(playerData?.GameWidget, gameWidget) && playerData.m_spawnDialog != null) {
                playerData.HideSpawnDialog();
            }
        }
        catch (Exception error) {
            Log.Error($"玩家视图 {gameWidget.GameWidgetIndex} 的出生对话框关闭失败：{error}");
        }

        try {
            GamesWidget?.Children.Remove(gameWidget);
        }
        finally {
            try {
                NotifyGameWidgetRemoved(removedHandlers, gameWidget);
            }
            finally {
                try {
                    gameWidget.Dispose();
                }
                finally {
                    if (ReferenceEquals(playerData?.GameWidget, gameWidget)) {
                        playerData.GameWidget = null;
                    }
                }
            }
        }
    }

    static void NotifyGameWidgetRemoved(Action<GameWidget> handlers, GameWidget gameWidget) {
        foreach (Action<GameWidget> handler in Delegate.EnumerateInvocationList(handlers)) {
            try {
                handler(gameWidget);
            }
            catch (Exception error) {
                Log.Error($"玩家视图 {gameWidget.GameWidgetIndex} 的移除回调 {handler.Method.Name} 失败：{error}");
            }
        }
    }
}

