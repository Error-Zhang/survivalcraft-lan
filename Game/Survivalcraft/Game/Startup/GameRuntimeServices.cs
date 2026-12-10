using Engine;
using GameEntitySystem;
using Survivalcraft.Simulation.Configuration;

namespace Game {
    internal readonly record struct PlayerInteractionSettings(float CreativeReach, float VisibilityRange, float CreativeDigTime);

    internal sealed class GameRuntimeServices(Project project) : IDisposable {
        static int m_headless;
        SimulationSettings m_simulationSettings = SimulationSettingsDefaults.Create();
        private volatile BlockRegistrySnapshot m_worldBlockRegistry;

        internal static GameRuntimeServices Application { get; } = new(null);
        internal static bool IsHeadless => Volatile.Read(ref m_headless) != 0;
        internal static bool TryEnterHeadlessMode() => Interlocked.CompareExchange(ref m_headless, 1, 0) == 0;
        internal static void ExitHeadlessMode() => Volatile.Write(ref m_headless, 0);

        internal static GameRuntimeServices CreateForProject(Project project) => new(project);

        internal static GameRuntimeServices CreateForProject(Project project, WorldLocalPlayerSnapshots localPlayers) =>
            new(project) { LocalPlayerSnapshots = localPlayers };

        internal Project Project { get; } = project;
        internal WorldLocalPlayerSnapshots LocalPlayerSnapshots { get; init; }
        internal GameDatabase Database => Project == null ? DatabaseManager.GameDatabase : Project.GameDatabase;
        internal BlockRegistrySnapshot BlockRegistry => Project == null ? global::Game.BlockRegistry.Current : m_worldBlockRegistry;
        internal SimulationSettings SimulationSettings => Volatile.Read(ref m_simulationSettings);
        internal PlayerInteractionSettings InteractionSettings =>
            new(SimulationSettings.CreativeReach, SimulationSettings.VisibilityRange, SimulationSettings.CreativeDigTime);
        internal bool DisplayLoadingLog => SettingsManager.DisplayLog;

        internal T GetContent<T>(string name, string suffix = null) where T : class => ContentManager.Get<T>(name, suffix);

        internal void CaptureBlockRegistry(BlockRegistrySnapshot snapshot) => m_worldBlockRegistry = snapshot;

        internal static void ConfigureApplicationFromSettings() {
            Application.m_simulationSettings = new SimulationSettings {
                VisibilityRange = SettingsManager.VisibilityRange,
                CreativeReach = SettingsManager.CreativeReach,
                CreativeDigTime = SettingsManager.CreativeDigTime,
                LowFpsToTimeDeceleration = SettingsManager.LowFPSToTimeDeceleration,
                UseApiSleepTimeAcceleration = SettingsManager.UseAPISleepTimeAcceleration,
                MultithreadedTerrainUpdate = SettingsManager.MultithreadedTerrainUpdate
            };
            Application.m_simulationSettings.Validate();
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
