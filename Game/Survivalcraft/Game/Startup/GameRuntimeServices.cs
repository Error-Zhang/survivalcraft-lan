using Engine;
using GameEntitySystem;
using Survivalcraft.Simulation.Configuration;

namespace Game {
    internal readonly record struct PlayerInteractionSettings(float CreativeReach, float VisibilityRange, float CreativeDigTime);

    internal sealed class GameRuntimeServices(Project project) : IDisposable {
        static int m_headless;
        SimulationSettings m_simulationSettings = SimulationSettingsDefaults.Create();
        ServerRuntimeOptions m_serverRuntimeOptions = ServerRuntimeOptionsDefaults.Create();
        private volatile BlockRegistrySnapshot m_worldBlockRegistry;

        internal static GameRuntimeServices Application { get; } = new(null);
        internal static bool IsHeadless => Volatile.Read(ref m_headless) != 0;
        internal static bool TryEnterHeadlessMode() => Interlocked.CompareExchange(ref m_headless, 1, 0) == 0;
        internal static void ExitHeadlessMode() => Volatile.Write(ref m_headless, 0);

        internal static GameRuntimeServices CreateForProject(Project project) => new(project) {
            m_simulationSettings = Application.SimulationSettings,
            m_serverRuntimeOptions = Application.ServerRuntimeOptions
        };

        internal static GameRuntimeServices CreateForProject(Project project, WorldLocalPlayerSnapshots localPlayers) =>
            new(project) {
                LocalPlayerSnapshots = localPlayers,
                m_simulationSettings = Application.SimulationSettings,
                m_serverRuntimeOptions = Application.ServerRuntimeOptions
            };

        internal Project Project { get; } = project;
        internal WorldLocalPlayerSnapshots LocalPlayerSnapshots { get; init; }
        internal GameDatabase Database => Project == null ? DatabaseManager.GameDatabase : Project.GameDatabase;
        internal BlockRegistrySnapshot BlockRegistry => Project == null ? global::Game.BlockRegistry.Current : m_worldBlockRegistry;
        internal SimulationSettings SimulationSettings => Volatile.Read(ref m_simulationSettings);
        internal ServerRuntimeOptions ServerRuntimeOptions => Volatile.Read(ref m_serverRuntimeOptions);
        internal PlayerInteractionSettings InteractionSettings =>
            new(SimulationSettings.CreativeReach, SimulationSettings.VisibilityRange, SimulationSettings.CreativeDigTime);
        internal bool DisplayLoadingLog => SettingsManager.DisplayLog;

        internal T GetContent<T>(string name, string suffix = null) where T : class => ContentManager.Get<T>(name, suffix);

        internal void CaptureBlockRegistry(BlockRegistrySnapshot snapshot) => m_worldBlockRegistry = snapshot;

        internal static void ConfigureApplicationFromSettings() {
            SimulationSettings simulationDefaults = SimulationSettingsDefaults.Create();
            ServerRuntimeOptions serverDefaults = ServerRuntimeOptionsDefaults.Create();
            Application.m_simulationSettings = new SimulationSettings {
                VisibilityRange = SettingsManager.VisibilityRange > 0 ? SettingsManager.VisibilityRange : simulationDefaults.VisibilityRange,
                CreativeReach = SettingsManager.CreativeReach > 0f ? SettingsManager.CreativeReach : simulationDefaults.CreativeReach,
                CreativeDigTime = SettingsManager.CreativeDigTime > 0f ? SettingsManager.CreativeDigTime : simulationDefaults.CreativeDigTime,
                LowFpsToTimeDeceleration = SettingsManager.LowFPSToTimeDeceleration > 0f
                    ? SettingsManager.LowFPSToTimeDeceleration
                    : simulationDefaults.LowFpsToTimeDeceleration,
                UseApiSleepTimeAcceleration = SettingsManager.UseAPISleepTimeAcceleration,
                MultithreadedTerrainUpdate = SettingsManager.MultithreadedTerrainUpdate
            };
            Application.m_simulationSettings.Validate();
            Application.m_serverRuntimeOptions = new ServerRuntimeOptions {
                ServerPort = SettingsManager.ServerPort is >= 0 and <= 65535 ? SettingsManager.ServerPort : serverDefaults.ServerPort,
                NetworkChunkSize = SettingsManager.NetworkChunkSize > 0 ? SettingsManager.NetworkChunkSize : serverDefaults.NetworkChunkSize,
                AllowLanConnection = SettingsManager.AllowLanConnection,
                CenterServerUrl = string.IsNullOrWhiteSpace(SettingsManager.CenterServerUrl)
                    ? serverDefaults.CenterServerUrl
                    : SettingsManager.CenterServerUrl
            };
            Application.m_serverRuntimeOptions.Validate();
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
