using Engine;
using GameEntitySystem;

namespace Game {
    internal readonly record struct PlayerInteractionSettings(float CreativeReach, float VisibilityRange, float CreativeDigTime);

    internal sealed class GameRuntimeServices(Project project) : IDisposable {
        private volatile BlockRegistrySnapshot m_worldBlockRegistry;

        internal static GameRuntimeServices Application { get; } = new(null);

        internal static GameRuntimeServices CreateForProject(Project project) => new(project);

        internal Project Project { get; } = project;
        internal GameDatabase Database => Project == null ? DatabaseManager.GameDatabase : Project.GameDatabase;
        internal BlockRegistrySnapshot BlockRegistry => Project == null ? global::Game.BlockRegistry.Current : m_worldBlockRegistry;
        internal PlayerInteractionSettings InteractionSettings =>
            new(SettingsManager.CreativeReach, SettingsManager.VisibilityRange, SettingsManager.CreativeDigTime);
        internal bool DisplayLoadingLog => SettingsManager.DisplayLog;

        internal T GetContent<T>(string name, string suffix = null) where T : class => ContentManager.Get<T>(name, suffix);

        internal void CaptureBlockRegistry(BlockRegistrySnapshot snapshot) => m_worldBlockRegistry = snapshot;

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
