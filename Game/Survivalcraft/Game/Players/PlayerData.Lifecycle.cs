using Engine;

namespace Game {
    public partial class PlayerData {
        const float SpawnSearchDistance = 64f;
        const float InitialVisibilityRange = 32f;

        bool ControlsLocalTerrainDemand => !NetworkManager.IsClientRunning || IsMainPlayer;

        void InitializeLifecycle() {
            m_stateMachine.AddState("FirstUpdate", null, UpdateFirstSpawn, null);
            m_stateMachine.AddState("PrepareSpawn", BeginSpawnPreparation, UpdateSpawnPreparation, null);
            m_stateMachine.AddState("WaitForTerrain", BeginTerrainWait, UpdateTerrainWait, null);
            m_stateMachine.AddState("WaitForPlayerEntity", BeginLoadingWait, UpdatePlayerEntityWait, null);
            m_stateMachine.AddState("Playing", BeginPlaying, UpdatePlaying, null);
            m_stateMachine.AddState("PlayerDead", BeginDeathWait, UpdateDeathWait, null);
        }

        void UpdateFirstSpawn() {
            if (ComponentPlayer != null) {
                ShowSpawnProgress();
                m_stateMachine.TransitionTo("WaitForTerrain");
                return;
            }
#if DEBUG
            Log.Debug($"玩家实体尚未创建，准备进入生成流程。ID: {PlayerIndex}");
#endif
            m_stateMachine.TransitionTo("PrepareSpawn");
        }

        void BeginSpawnPreparation() {
            if (SpawnPosition != Vector3.Zero) {
                m_spawnMode = PlayerSpawnMode.Respawn;
            }
            else {
                if (m_subsystemGameInfo.WorldSettings.Rules.RandomSpawnPosition) {
                    SubsystemPlayers.GlobalSpawnPosition = Vector3.Zero;
                }
                if (SubsystemPlayers.GlobalSpawnPosition == Vector3.Zero) {
                    SpawnPosition = m_subsystemTerrain.TerrainContentsGenerator.FindCoarseSpawnPosition();
                    m_spawnMode = NetworkManager.IsClientRunning ? PlayerSpawnMode.InitialIntro : PlayerSpawnMode.InitialNoIntro;
                    SubsystemPlayers.GlobalSpawnPosition = SpawnPosition;
                }
                else {
                    SpawnPosition = SubsystemPlayers.GlobalSpawnPosition;
                    m_spawnMode = PlayerSpawnMode.InitialNoIntro;
                }
            }

            if (m_spawnMode == PlayerSpawnMode.Respawn) {
                string title = NetworkManager.IsClientRunning ? "重生 {0} 的世界中 (等级 {1})" : LanguageControl.Get(fName, 2);
                UpdateSpawnDialog(string.Format(title, Name, MathUtils.Floor(Level)), LanguageControl.Get(fName, 3), 0f, resetProgress: true);
            }
            else {
                ShowSpawnProgress();
            }

            if (ControlsLocalTerrainDemand) {
                m_subsystemTerrain.TerrainUpdater.SetUpdateLocation(PlayerIndex, SpawnPosition, 0f, SpawnSearchDistance);
            }
            BeginLoadingWait();
        }

        void ShowSpawnProgress() =>
            UpdateSpawnDialog(string.Format(LanguageControl.Get(fName, 4), Name, MathUtils.Floor(Level)), null, 0f, resetProgress: true);

        void UpdateSpawnPreparation() {
            if (!ShouldPollPeriodicState()) {
                return;
            }
            float progress = m_subsystemTerrain.TerrainUpdater.GetUpdateProgress(PlayerIndex, 0f, SpawnSearchDistance);
            UpdateSpawnDialog(null, null, 0.5f * progress, resetProgress: false);
            if (progress < 1f && !HasLoadingWaitReached(TerrainMaxWaitTime)) {
                return;
            }

            SpawnPosition = m_spawnMode switch {
                PlayerSpawnMode.InitialIntro => FindIntroSpawnPosition(SpawnPosition.XZ),
                PlayerSpawnMode.InitialNoIntro => FindNoIntroSpawnPosition(SpawnPosition, respawn: false),
                PlayerSpawnMode.Respawn => FindNoIntroSpawnPosition(SpawnPosition, respawn: true),
                _ => throw new InvalidOperationException(LanguageControl.Get(fName, 5))
            };
            m_stateMachine.TransitionTo("WaitForTerrain");
        }

        void BeginTerrainWait() {
            BeginLoadingWait();
            if (ControlsLocalTerrainDemand) {
                Vector3 center = ComponentPlayer?.ComponentBody.Position ?? SpawnPosition;
                float radius = MathUtils.Min(
                    m_subsystemTerrain.RuntimeServices.SimulationSettings.VisibilityRange,
                    InitialVisibilityRange);
                m_subsystemTerrain.TerrainUpdater.SetUpdateLocation(PlayerIndex, center, radius, 0f);
            }
        }

        void UpdateTerrainWait() {
            if (!ShouldPollPeriodicState()) {
                return;
            }

            float radius = MathUtils.Min(
                m_subsystemTerrain.RuntimeServices.SimulationSettings.VisibilityRange,
                SpawnSearchDistance);
            float progress = m_subsystemTerrain.TerrainUpdater.GetUpdateProgress(PlayerIndex,
                radius, GameRuntimeServices.IsHeadless ? radius : 0f);
            UpdateSpawnDialog(null, null, 0.5f + 0.5f * progress, resetProgress: false);
            if (!(progress >= 1f && HasLoadingWaitReached(2.0)) && !HasLoadingWaitReached(TerrainMaxWaitTime)) {
                return;
            }

            if (ComponentPlayer == null) {
                if (NetworkManager.IsClientRunning) {
                    m_stateMachine.TransitionTo("WaitForPlayerEntity");
                    return;
                }
                SpawnPlayer(SpawnPosition, m_spawnMode);
                SubsystemPlayers.PlayerStartedPlaying = true;
            }
            m_stateMachine.TransitionTo("Playing");
        }

        void UpdatePlayerEntityWait() {
            UpdateSpawnDialog("Waiting for player entity from server", null, 0f, resetProgress: false);
            if (ShouldPollPeriodicState() && ComponentPlayer != null) {
                m_stateMachine.TransitionTo("Playing");
            }
        }

        void BeginPlaying() {
            HideSpawnDialog();
            if (NetworkManager.IsClientRunning) {
                ModsManager.HookAction(nameof(ModLoader.OnNetworkPlayerPlaying), loader => loader.OnNetworkPlayerPlaying(this));
            }
            Log.Verbose($"Player into playing. Index: {PlayerIndex}");
        }

        void UpdatePlaying() {
            if (ComponentPlayer == null) {
                if (ControlsLocalTerrainDemand) {
                    m_stateMachine.TransitionTo("PrepareSpawn");
                }
            }
            else if (m_playerDeathTime.HasValue) {
                m_stateMachine.TransitionTo("PlayerDead");
            }
            else if (ComponentPlayer.ComponentHealth.Health <= 0f) {
                m_playerDeathTime = m_subsystemUpdate.ElapsedUpdateTime;
            }
        }

        void BeginDeathWait() {
            isSetStatus = false;
            ModsManager.HookAction(nameof(ModLoader.OnPlayerDead), loader => loader.OnPlayerDead(this));
        }

        void UpdateDeathWait() {
            if (!ControlsLocalTerrainDemand) {
                // 远端玩家的重生由服务端同步。
                if (ComponentPlayer != null && ComponentPlayer.ComponentHealth.Health > 0f) {
                    m_playerDeathTime = null;
                    IsDead = false;
                    readyToRestart = false;
                    m_stateMachine.TransitionTo("Playing");
                }
                return;
            }

            if (ComponentPlayer == null) {
                if (IsDead && readyToRestart) {
                    IsDead = false;
                    readyToRestart = false;
                    m_stateMachine.TransitionTo("PrepareSpawn");
                }
                return;
            }

            bool restartRequested = IsMainPlayer && HasDeathWaitReached && !DialogsManager.HasDialogs(ComponentPlayer.GuiWidget)
                && ComponentPlayer.GameWidget.Input.Any;
            if (restartRequested || readyToRestart) {
                if (NetworkManager.IsClientRunning && IsMainPlayer) {
                    ModsManager.HookAction(nameof(ModLoader.OnNetworkPlayerRestart), loader => loader.OnNetworkPlayerRestart(this));
                }
                IsDead = true;
                readyToRestart = true;
                Restart();
            }
        }

        internal bool IsCruelWorld => m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Cruel;

        internal bool CanRespawn => !IsCruelWorld && m_subsystemGameInfo.WorldSettings.Rules.IsAdventureRespawnAllowed;

        public void Restart() {
            if (GameRuntimeServices.IsHeadless && !CanRespawn) {
                return;
            }
            if (IsCruelWorld) {
                // 残酷模式禁止重生，直接提示并断开当前联机会话。
                m_stateMachine.TransitionTo(null);
                DialogsManager.ShowDialog(ComponentPlayer.GuiWidget, new MessageDialog("Notice", "You died in cruel mode and cannot respawn.", LanguageControl.Yes, LanguageControl.No, btn => {
                    NetworkManager.Stop();
                }));
            }
            else if (!m_subsystemGameInfo.WorldSettings.Rules.IsAdventureRespawnAllowed) {
                // 当前世界禁用了重生，直接提示并断开当前联机会话。
                m_stateMachine.TransitionTo(null);
                DialogsManager.ShowDialog(ComponentPlayer.GuiWidget, new MessageDialog("Notice", "The server has disabled player respawn.", LanguageControl.Yes, LanguageControl.No, btn => {
                    NetworkManager.Stop();
                }));
            }
            else {
                m_project.RemoveEntity(ComponentPlayer.Entity, disposeEntity: true);
            }
        }

        public virtual void Dispose() {
            try {
                m_stateMachine.TransitionTo(null);
            }
            finally {
                HideSpawnDialog();
            }
        }
    }
}
