using System.Runtime.ExceptionServices;
using Engine;

using GameEntitySystem;

namespace Game {
    public static partial class GameManager {
        public static WorldInfo m_worldInfo;

        public static Project m_project;

        public static SubsystemUpdate m_subsystemUpdate;


        public static Project Project => m_project;

        public static WorldInfo WorldInfo => m_worldInfo;

        public static bool IsProjectAutoUpdateEnabled { get; set; } = true;


        public static bool IsNetworkProject { get; private set; }

        public static event Action<Project> ProjectDisposed;

        public const string fName = "GameManager";

        static bool s_processProjectHooksBound;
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
                ScreensManager.SwitchScreen("Play");
                ViewGameLogDialog dialog = new();
                dialog.SetErrorHead(11, 14);
                DialogsManager.ShowDialog(null, dialog);
            });
        }

        public static void DisposeProject() {
            if (m_project is not Project project || m_disposingProject) {
                return;
            }

            m_disposingProject = true;
            List<Exception> errors = null;
            try {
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

        static void BindModProjectHooks() {
            // Project.Dispose 会清除这三个事件，每次加载都要重新绑定。
            Project.OnProjectLoad += delegate (Project project) {
                PlayedTimeTracker.StartProject(project);
                ModsManager.HookAction(
                    "OnProjectLoaded",
                    loader => {
                        loader.OnProjectLoaded(project);
                        return false;
                    }
                );
            };
            Project.EntityAdded += (_, arg) => {
                ModsManager.HookAction(
                    "OnEntityAdd",
                    loader => {
                        loader.OnEntityAdd(arg.Entity);
                        return false;
                    }
                );
            };
            Project.EntityRemoved += (_, arg) => {
                ModsManager.HookAction(
                    "OnEntityRemove",
                    loader => {
                        loader.OnEntityRemove(arg.Entity);
                        return false;
                    }
                );
            };
            // 这两个事件会跨世界保留，每个进程只绑定一次。
            if (s_processProjectHooksBound) {
                return;
            }
            Entity.EntityComponentsInitialized += (entity, componentList) => {
                ModsManager.HookAction(
                    "EntityComponentsInitialized",
                    loader => {
                        loader.EntityComponentsInitialized(entity, componentList);
                        return false;
                    }
                );
            };
            Project.BeforeSubsystemsAndEntitiesLoad += project => {
                ModsManager.HookAction(
                    "ProjectBeforeSubsystemsAndEntitiesLoad",
                    loader => {
                        loader.ProjectBeforeSubsystemsAndEntitiesLoad(project);
                        return false;
                    }
                );
            };
            s_processProjectHooksBound = true;
        }
    }
}


