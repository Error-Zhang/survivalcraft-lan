using Engine;
using System.Collections.ObjectModel;

using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Players")]
    public class SubsystemPlayers : Subsystem, IUpdateable {
        public SubsystemTime m_subsystemTime;

        readonly List<PlayerData> m_playersData = [];
        readonly ReadOnlyList<PlayerData> m_playersDataView;

        readonly List<ComponentPlayer> m_componentPlayers = [];
        readonly ReadOnlyList<ComponentPlayer> m_componentPlayersView;

        public int m_nextPlayerIndex;

        public bool PlayerStartedPlaying;

        public ReadOnlyList<PlayerData> PlayersData => m_playersDataView;

        public ReadOnlyList<ComponentPlayer> ComponentPlayers => m_componentPlayersView;

        public bool ShouldEnterCreate;

        public Vector3 GlobalSpawnPosition { get; set; }

        public UpdateOrder UpdateOrder => UpdateOrder.SubsystemPlayers;

        public event Action<PlayerData> PlayerAdded;

        public event Action<PlayerData> PlayerRemoved;

        private PlayerData m_mainPlayer;

        private Dictionary<int, PlayerData> usedIndies = new Dictionary<int, PlayerData>();
        WorldLocalPlayerSnapshots m_localPlayerSnapshots;

        readonly Dictionary<string, string> m_blackPlayerGuidList = new(StringComparer.Ordinal);
        readonly ReadOnlyDictionary<string, string> m_blackPlayerGuidListView;
        readonly List<string> m_noMsgPlayerGuidList = [];
        readonly ReadOnlyCollection<string> m_noMsgPlayerGuidListView;

        readonly Dictionary<int, EntityData> m_offlinePlayerEntities = [];
        readonly ReadOnlyDictionary<int, EntityData> m_offlinePlayerEntitiesView;

        public IReadOnlyDictionary<int, EntityData> OfflinePlayerEntities => m_offlinePlayerEntitiesView;

        public IReadOnlyDictionary<string, string> BlackPlayerGuidList => m_blackPlayerGuidListView;

        public IReadOnlyList<string> NoMsgPlayerGuidList => m_noMsgPlayerGuidListView;

        public SubsystemPlayers()
        {
            m_playersDataView = new(m_playersData);
            m_componentPlayersView = new(m_componentPlayers);
            m_offlinePlayerEntitiesView = new(m_offlinePlayerEntities);
            m_blackPlayerGuidListView = new(m_blackPlayerGuidList);
            m_noMsgPlayerGuidListView = m_noMsgPlayerGuidList.AsReadOnly();
        }

        /// <summary>
        /// 为无实体生命周期的最小测试场景注入玩家数据。
        /// </summary>
        internal void AddPlayerDataForTesting(PlayerData playerData)
        {
            ArgumentNullException.ThrowIfNull(playerData);
            if (m_playersData.Contains(playerData))
            {
                throw new InvalidOperationException("Player already added.");
            }
            m_playersData.Add(playerData);
        }

        internal void SetOfflinePlayerEntityForTesting(int playerIndex, EntityData entityData)
        {
            ArgumentNullException.ThrowIfNull(entityData);
            m_offlinePlayerEntities[playerIndex] = entityData;
        }

        public bool TryGetOfflinePlayerEntity(int playerIndex, out EntityData entityData) =>
            m_offlinePlayerEntities.TryGetValue(playerIndex, out entityData);

        public bool RemoveOfflinePlayerEntity(int playerIndex) => m_offlinePlayerEntities.Remove(playerIndex);

        public void SetBlackPlayer(string playerGuid, string displayName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(playerGuid);
            m_blackPlayerGuidList[playerGuid] = displayName ?? string.Empty;
        }

        public bool RemoveBlackPlayer(string playerGuid) => m_blackPlayerGuidList.Remove(playerGuid);

        public void AddNoMsgPlayer(string playerIndex)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(playerIndex);
            if (!m_noMsgPlayerGuidList.Contains(playerIndex, StringComparer.Ordinal))
            {
                m_noMsgPlayerGuidList.Add(playerIndex);
            }
        }

        public bool RemoveNoMsgPlayer(string playerIndex) => m_noMsgPlayerGuidList.Remove(playerIndex);

        public PlayerData MainPlayerData {
            get {
                if (m_mainPlayer == null) {
                    m_mainPlayer = PlayersData.FirstOrDefault(p => p.IsMainPlayer);
                }
                return m_mainPlayer;
            }
        }

        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemGameInfo m_subsystemGameInfo;


        public Func<int, bool> IsClientOnline;
        private PlayerStartLoadouts m_startLoadouts;
        internal PlayerStartLoadouts StartLoadouts => m_startLoadouts ??= PlayerStartLoadouts.Load(GameRuntimeServices.ForProject(Project));

        public ComponentPlayer MainPlayer => MainPlayerData?.ComponentPlayer;

        public string PlayerEntitiesDir = string.Empty;

        public bool IsPlayer(Entity entity) {
            foreach (ComponentPlayer componentPlayer in m_componentPlayers) {
                if (entity == componentPlayer.Entity) {
                    return true;
                }
            }
            return false;
        }

        public ComponentPlayer FindNearestPlayer(Vector3 position) {
            ComponentPlayer result = null;
            float num = float.MaxValue;
            foreach (ComponentPlayer componentPlayer in ComponentPlayers) {
                float num2 = Vector3.DistanceSquared(componentPlayer.ComponentBody.Position, position);
                if (num2 < num) {
                    num = num2;
                    result = componentPlayer;
                }
            }
            return result;
        }

        public void FindUnusedIndex(PlayerData playerData) {
            if (NetworkManager.IsClientRunning) {
                if (playerData.PlayerIndex < 0) {
                    return;
                }
                usedIndies[playerData.PlayerIndex] = playerData;
                return;
            }

            for (int i = 0; i < int.MaxValue; i++) {
                bool isUsedByPlayer = m_playersData.Any(other => other != playerData && other.PlayerIndex == i);
                bool isUsedByIndexMap = usedIndies.TryGetValue(i, out PlayerData indexedPlayer) && indexedPlayer != playerData;
                if (!isUsedByPlayer && !isUsedByIndexMap && m_localPlayerSnapshots?.ReservesPlayerIndex(i) != true) {
                    usedIndies[i] = playerData;
                    playerData.PlayerIndex = i;
                    return;
                }
            }
        }

        public void AddPlayerData(PlayerData playerData) {
            AddPlayerData(playerData, false);
        }

        public void AddPlayerData(PlayerData playerData, bool preservePlayerIndex) {
            if (m_playersData.Contains(playerData)) {
                throw new InvalidOperationException("Player already added.");
            }

            m_playersData.Add(playerData);
            m_mainPlayer = null;

            if (preservePlayerIndex
                && !NetworkManager.IsClientRunning
                && playerData.PlayerIndex >= 0
                && !usedIndies.ContainsKey(playerData.PlayerIndex)
                && m_localPlayerSnapshots?.ReservesPlayerIndex(playerData.PlayerIndex) != true) {
                usedIndies[playerData.PlayerIndex] = playerData;
            }
            else {
                FindUnusedIndex(playerData);
            }

            PlayerAdded?.Invoke(playerData);

            if (playerData.m_stateMachine.CurrentState == null) {
                playerData.m_stateMachine.TransitionTo("FirstUpdate");
            }

            m_subsystemTerrain?.TerrainUpdater?.SetLastChunksUpdateCenter(-1, null);
        }

        public void RemovePlayerData(PlayerData playerData, bool disposeEntity = true) {
            if (!m_playersData.Contains(playerData)) {
                throw new InvalidOperationException("Player does not exist.");
            }
            m_playersData.Remove(playerData);
            if (ReferenceEquals(m_mainPlayer, playerData))
            {
                m_mainPlayer = null;
            }
            if (usedIndies.ContainsKey(playerData.PlayerIndex)) {
                usedIndies.Remove(playerData.PlayerIndex);
            }
            m_subsystemTerrain?.TerrainUpdater?.RemoveUpdateLocation(playerData.PlayerIndex);
            if (playerData.ComponentPlayer != null) {
                try {
                    Project.RemoveEntity(playerData.ComponentPlayer.Entity, disposeEntity);
                }
                catch {
                }
            }
            PlayerRemoved?.Invoke(playerData);
            playerData.Dispose();
            m_subsystemTerrain?.TerrainUpdater?.SetLastChunksUpdateCenter(-1, null);
        }

        public virtual void Update(float dt) {
            bool waitingForDebugMultiplayerPlayer = Program.IsDebugMultiplayerClient
                && Program.DebugMultiplayerPlayerCreationStarted
                && NetworkManager.IsClientRunning;
            if (!GameRuntimeServices.IsHeadless && !waitingForDebugMultiplayerPlayer
                && (m_playersData.Count == 0 || m_playersData.All(p => !p.IsMainPlayer))) {
                ScreensManager.SwitchScreen("Player", PlayerScreen.Mode.Initial, Project);
            }
            foreach (PlayerData playersDatum in m_playersData) {
                if (GameRuntimeServices.IsHeadless && m_localPlayerSnapshots?.ReservesPlayerIndex(playersDatum.PlayerIndex) == true) {
                    // 专用服务端只保留本地玩家数据，等待原所有者联机，不在服务端生成临时玩家实体。
                    continue;
                }
                playersDatum.Update();
            }
        }

        public override void Dispose() {
            foreach (PlayerData playersDatum in m_playersData) {
                playersDatum.Dispose();
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>();
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>();
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_localPlayerSnapshots = GameRuntimeServices.ForProject(Project)?.LocalPlayerSnapshots;
            m_nextPlayerIndex = valuesDictionary.GetValue<int>("NextPlayerIndex");
            GlobalSpawnPosition = valuesDictionary.GetValue<Vector3>("GlobalSpawnPosition");
            var blackPlayers = valuesDictionary.GetValue("BlackPlayerGuidList", new ValuesDictionary());
            foreach (var item in blackPlayers) {
                SetBlackPlayer(item.Key, (string)item.Value);
            }
            var noMsgPlayers = valuesDictionary.GetValue("NoMsgPlayerGuidList", new ValuesDictionary());
            foreach (string item in noMsgPlayers.Values) {
                AddNoMsgPlayer(item);
            }
            foreach (ValuesDictionary item in valuesDictionary.GetValue("Players", new ValuesDictionary()).Values) {
                var playerData = new PlayerData(Project);
                playerData.Load(item);
                AddPlayerData(playerData, preservePlayerIndex: true);
            }

            foreach (KeyValuePair<string, object> item in valuesDictionary.GetValue("OfflinePlayerEntities", new ValuesDictionary())) {
                if (int.TryParse(item.Key, out int res)) {
                    var entityData = new EntityData(Project.GameDatabase, (ValuesDictionary)item.Value);
                    m_offlinePlayerEntities.Add(res, entityData);
                }
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            var OnlinePlayersListVD = new ValuesDictionary();
            bool isStorageServerSave = GameManager.IsSavingProjectToStorage && NetworkManager.IsServerRunning;
            Dictionary<int, ClientSession> sessionsByPlayerIndex = isStorageServerSave
                ? NetworkManager.ServerSessions
                    .Where(s => s != null && s.PlayerIndex >= 0)
                    .GroupBy(s => s.PlayerIndex)
                    .ToDictionary(g => g.Key, g => g.First())
                : null;
            int num = 0;
            foreach (PlayerData playersDatum in m_playersData) {
                if (isStorageServerSave && !playersDatum.IsMainPlayer) {
                    if (playersDatum.ComponentPlayer != null
                        && sessionsByPlayerIndex != null
                        && sessionsByPlayerIndex.TryGetValue(playersDatum.PlayerIndex, out ClientSession session)
                        && session.NetworkGuid != Guid.Empty) {
                        NetworkManager.SavePlayerEntity(playersDatum.ComponentPlayer, session.NetworkGuid);
                    }
                    continue;
                }
                var valuesDictionary3 = new ValuesDictionary();
                playersDatum.Save(valuesDictionary3);
                OnlinePlayersListVD.SetValue(num++.ToString(), valuesDictionary3);
            }
            var blackPlayers = new ValuesDictionary();
            foreach (var bpgl in BlackPlayerGuidList) {
                blackPlayers.SetValue(bpgl.Key, bpgl.Value);
            }
            valuesDictionary.SetValue("BlackPlayerGuidList", blackPlayers);
            var noMsgPlayers = new ValuesDictionary();
            for (int i = 0; i < NoMsgPlayerGuidList.Count; i++) {
                noMsgPlayers.SetValue(i.ToString(), NoMsgPlayerGuidList[i]);
            }
            valuesDictionary.SetValue("NoMsgPlayerGuidList", noMsgPlayers);
            valuesDictionary.SetValue("GlobalSpawnPosition", GlobalSpawnPosition);
            valuesDictionary.SetValue("Players", OnlinePlayersListVD);
            var offlines = new ValuesDictionary();
            valuesDictionary.SetValue("OfflinePlayerEntities", offlines);
        }

        public override void OnEntityAdded(Entity entity) {
            foreach (PlayerData playersDatum in m_playersData) {
                playersDatum.OnEntityAdded(entity);
            }
            UpdateComponentPlayers();
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (PlayerData playersDatum in m_playersData) {
                playersDatum.OnEntityRemoved(entity);
            }
            UpdateComponentPlayers();
        }

        public void UpdateComponentPlayers() {
            m_componentPlayers.Clear();
            foreach (PlayerData playersDatum in m_playersData) {
                if (playersDatum.ComponentPlayer != null) {
                    m_componentPlayers.Add(playersDatum.ComponentPlayer);
                }
            }
        }

        public PlayerData FindPlayerData(Func<PlayerData, bool> f) {
            return m_playersData.FirstOrDefault(f);
        }

        public static bool IsMainPlayer(Entity e) {
            var player = e.FindComponent<ComponentPlayer>();
            return player != null && player.PlayerData.IsMainPlayer;
        }
    }
}

