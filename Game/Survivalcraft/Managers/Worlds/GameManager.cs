using System.Runtime.ExceptionServices;
using Engine;
using GameEntitySystem;

namespace Game {
    public static partial class GameManager {
        internal static WorldInfo m_worldInfo;
        internal static Project m_project;
        internal static SubsystemUpdate m_subsystemUpdate;

        public static Project Project => m_project;

        public static WorldInfo WorldInfo => m_worldInfo;

        public static bool IsProjectAutoUpdateEnabled { get; set; } = true;
        public static bool IsNetworkProject { get; private set; }

        public static event Action<Project> ProjectDisposed;

        public const string fName = "GameManager";

        static bool m_disposingProject;

        public static void UpdateProjectFixed(int ticks, float dt) {
            if (ticks < 0) {
                throw new ArgumentOutOfRangeException(nameof(ticks));
            }
            if (dt < 0f) {
                throw new ArgumentOutOfRangeException(nameof(dt));
            }
            for (int i = 0; i < ticks; i++) {
                m_project?.FindSubsystem<SubsystemTerrain>()?.TerrainUpdater.UpdateFullySynchronously();
                UpdateProject(dt);
            }
        }

        public static void UpdateProject(float? fixedDt = null) {
            if (m_disposingProject || fixedDt == null && !IsProjectAutoUpdateEnabled) {
                return;
            }
            if (m_project != null) {
                if (fixedDt.HasValue) {
                    m_subsystemUpdate.UpdateFixedStep(fixedDt.Value);
                }
                else {
                    m_subsystemUpdate.Update();
                }
            }
        }

        internal static void OnTerrainLoadFailed(TerrainStore serializer) {
            Dispatcher.TryDispatch(() => {
                if (Project?.FindSubsystem<SubsystemTerrain>()?.TerrainSerializer != serializer) {
                    return;
                }
                try {
                    DisposeProject();
                }
                catch (Exception error) {
                    Log.Error(error);
                }
                if (GameRuntimeServices.IsHeadless) {
                    return;
                }
                ScreensManager.SwitchScreen("Play");
                ViewGameLogDialog dialog = new();
                dialog.SetErrorHead(11, 14);
                DialogsManager.ShowDialog(null, dialog);
            });
        }

        public static void DisposeProject() {
            if (m_writingProjectSave || IsSavingProjectToStorage) {
                throw new InvalidOperationException("不能从存档回调内关闭世界。");
            }
            if (m_project is not Project project || m_disposingProject) {
                return;
            }
            if (project.IsReplacingEntities) {
                throw new InvalidOperationException("不能从实体替换回调内关闭世界。");
            }

            m_disposingProject = true;
            List<Exception> errors = null;
            try {
                RunProjectCleanupStep(WaitForPendingProjectSave, ref errors);
                RunProjectCleanupStep(() => {
                    if (!IsNetworkProject && NetworkManager.IsServerRunning) {
                        NetworkManager.Stop();
                    }
                }, ref errors);
                foreach (Action<Project> handler in Delegate.EnumerateInvocationList(ProjectDisposed)) {
                    RunProjectCleanupStep(() => handler(project), ref errors);
                }
                RunProjectCleanupStep(project.Dispose, ref errors);
                m_project = null;
                m_subsystemUpdate = null;
                m_worldInfo = null;
                IsNetworkProject = false;
                RunProjectCleanupStep(PlayedTimeTracker.StopProject, ref errors);
                RunProjectCleanupStep(() => ModsManager.HookAction(nameof(ModLoader.OnProjectDisposed), loader => {
                    loader.OnProjectDisposed();
                    return false;
                }), ref errors);
            }
            finally {
                m_disposingProject = false;
            }

            if (errors is { Count: 1 }) {
                ExceptionDispatchInfo.Throw(errors[0]);
            }
            if (errors != null) {
                throw new AggregateException(errors);
            }
        }

        static void RunProjectCleanupStep(Action cleanup, ref List<Exception> errors) {
            try {
                cleanup();
            }
            catch (Exception error) {
                (errors ??= []).Add(error);
            }
        }
    }
}
