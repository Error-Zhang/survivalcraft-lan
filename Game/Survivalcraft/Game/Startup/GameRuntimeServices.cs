using Engine;
using GameEntitySystem;
using Survivalcraft.Simulation.Configuration;

namespace Game {
    internal readonly record struct PlayerInteractionSettings(float CreativeReach, float VisibilityRange, float CreativeDigTime);

    internal sealed class GameRuntimeServices(Project project) : IDisposable {
        static int m_headless;
        RuntimeConfigurationStore m_configurationStore = new(RuntimeConfigurationSnapshotDefaults.Create());
        private volatile BlockRegistrySnapshot m_worldBlockRegistry;

        internal static GameRuntimeServices Application { get; } = new(null);
        internal static bool IsHeadless => Volatile.Read(ref m_headless) != 0;
        internal static bool TryEnterHeadlessMode() => Interlocked.CompareExchange(ref m_headless, 1, 0) == 0;
        internal static void ExitHeadlessMode() => Volatile.Write(ref m_headless, 0);

        internal static GameRuntimeServices CreateForProject(Project project) => new(project) {
            m_configurationStore = Application.m_configurationStore
        };

        internal static GameRuntimeServices CreateForProject(Project project, WorldLocalPlayerSnapshots localPlayers) =>
            new(project) {
                LocalPlayerSnapshots = localPlayers,
                m_configurationStore = Application.m_configurationStore
            };

        internal Project Project { get; } = project;
        internal WorldLocalPlayerSnapshots LocalPlayerSnapshots { get; init; }
        internal GameDatabase Database => Project == null ? DatabaseManager.GameDatabase : Project.GameDatabase;
        internal BlockRegistrySnapshot BlockRegistry => Project == null ? global::Game.BlockRegistry.Current : m_worldBlockRegistry;
        internal RuntimeConfigurationSnapshot Configuration => m_configurationStore.Current;
        internal SimulationSettings SimulationSettings => Configuration.Simulation;
        internal ServerRuntimeOptions ServerRuntimeOptions => Configuration.Server;
        internal PlayerInteractionSettings InteractionSettings =>
            new(SimulationSettings.CreativeReach, SimulationSettings.VisibilityRange, SimulationSettings.CreativeDigTime);
        internal bool DisplayLoadingLog => SettingsManager.DisplayLog;

        internal T GetContent<T>(string name, string suffix = null) where T : class => ContentManager.Get<T>(name, suffix);

        internal void CaptureBlockRegistry(BlockRegistrySnapshot snapshot) => m_worldBlockRegistry = snapshot;

        internal static void ConfigureApplicationFromSettings() {
            SimulationSettings simulationDefaults = SimulationSettingsDefaults.Create();
            ServerRuntimeOptions serverDefaults = ServerRuntimeOptionsDefaults.Create();
            SimulationSettings simulationSettings = new() {
                VisibilityRange = SettingsManager.VisibilityRange > 0 ? SettingsManager.VisibilityRange : simulationDefaults.VisibilityRange,
                CreativeReach = SettingsManager.CreativeReach > 0f ? SettingsManager.CreativeReach : simulationDefaults.CreativeReach,
                CreativeDigTime = SettingsManager.CreativeDigTime > 0f ? SettingsManager.CreativeDigTime : simulationDefaults.CreativeDigTime,
                LowFpsToTimeDeceleration = SettingsManager.LowFPSToTimeDeceleration > 0f
                    ? SettingsManager.LowFPSToTimeDeceleration
                    : simulationDefaults.LowFpsToTimeDeceleration,
                UseApiSleepTimeAcceleration = SettingsManager.UseAPISleepTimeAcceleration,
                MultithreadedTerrainUpdate = SettingsManager.MultithreadedTerrainUpdate
            };
            simulationSettings.Validate();
            ServerRuntimeOptions serverRuntimeOptions = new() {
                ServerPort = SettingsManager.ServerPort is >= 0 and <= 65535 ? SettingsManager.ServerPort : serverDefaults.ServerPort,
                NetworkChunkSize = SettingsManager.NetworkChunkSize > 0 ? SettingsManager.NetworkChunkSize : serverDefaults.NetworkChunkSize,
                AllowLanConnection = SettingsManager.AllowLanConnection,
                CenterServerUrl = string.IsNullOrWhiteSpace(SettingsManager.CenterServerUrl)
                    ? serverDefaults.CenterServerUrl
                    : SettingsManager.CenterServerUrl
            };
            serverRuntimeOptions.Validate();
            RuntimeConfigurationSnapshot snapshot = new(simulationSettings, serverRuntimeOptions);
            snapshot.Validate();
            Application.m_configurationStore.Replace(snapshot);
        }

        internal static GameRuntimeServices ForProject(Project project) => (GameRuntimeServices)project.RuntimeServices;

        internal static void QueueEntityRealTimeExecution(Entity entity, double time, Action action) {
            Time.QueueTimeDelayedExecution(time, () => {
                if (entity.IsAddedToProject) {
                    action();
                }
            }, owner: entity.Project);
        }

        public void Dispose() {
            if (Project != null) {
                Time.CancelDelayedExecutions(Project);
            }
        }
    }
}
