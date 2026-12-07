using System.Xml.Linq;
using System.Reflection;
using Engine;

using GameEntitySystem;
using TemplatesDatabase;
using XmlUtilities;

namespace Game {
    public static class GameManager {
        public static WorldInfo m_worldInfo;

        public static Project m_project;

        public static SubsystemUpdate m_subsystemUpdate;

        public static ManualResetEvent m_saveCompleted = new(true);

        public static Project Project => m_project;

        public static WorldInfo WorldInfo => m_worldInfo;

        public static List<Func<bool>> SyncDispatcher = [];

        public static bool IsProjectAutoUpdateEnabled { get; set; } = true;

        public static bool IsSavingProjectToStorage { get; private set; }

        public static bool IsNetworkProject { get; private set; }

        public static event Action<Project> ProjectDisposed;

        public const string fName = "GameManager";

        static bool s_processProjectHooksBound;

        public static void LoadProject(byte[] messagePackData, ContainerWidget gamesWidget, bool useNetProj = true) {
            DisposeProject();
            IsNetworkProject = true;
            if (SettingsManager.LetRamdomStatic) Random.ResetSeedSequence(0);
            var valuesDictionary = new ValuesDictionary();
            var valuesDictionary2 = new ValuesDictionary();
            valuesDictionary.SetValue("GameInfo", valuesDictionary2);
            valuesDictionary2.SetValue("WorldDirectoryName", "NetWorld");
            var valuesDictionary3 = new ValuesDictionary();
            valuesDictionary.SetValue("Views", valuesDictionary3);
            valuesDictionary3.SetValue("GamesWidget", gamesWidget);
            BindModProjectHooks();
            GameDatabase database = GameRuntimeServices.Application.Database;
            var projectData = new ProjectData(database, messagePackData, valuesDictionary, ignoreInvalidEntities: true);
            m_project = new Project(database, projectData, project => GameRuntimeServices.CreateForProject(project));
            m_subsystemUpdate = m_project.FindSubsystem<SubsystemUpdate>(throwOnError: true);
            m_worldInfo = new WorldInfo();
            Log.Information("Loading network project...");
        }

        public static void LoadProject(WorldInfo worldInfo, ContainerWidget gamesWidget, bool useNetProj = true) {
            DisposeProject();
            IsNetworkProject = false;
            if (SettingsManager.LetRamdomStatic) Random.ResetSeedSequence(0);
            WorldsManager.RepairWorldIfNeeded(worldInfo.DirectoryName);
            using (Stream stream = Storage.OpenFile(Storage.CombinePaths(worldInfo.DirectoryName, "Project.xml"), OpenFileMode.Read)) {
                ValuesDictionary valuesDictionary = new();
                ValuesDictionary valuesDictionary2 = new();
                valuesDictionary.SetValue("GameInfo", valuesDictionary2);
                valuesDictionary2.SetValue("WorldDirectoryName", worldInfo.DirectoryName);
                ValuesDictionary valuesDictionary3 = new();
                valuesDictionary.SetValue("Views", valuesDictionary3);
                valuesDictionary3.SetValue("GamesWidget", gamesWidget);
                XElement projectNode = XmlUtils.LoadXmlFromStream(stream, null, true);
                WorldsManager.ValidateProjectFormat(projectNode);
                XElement blockRegistry = projectNode.Element("Subsystems")?.Elements("Values")
                    .SingleOrDefault(node => (string)node.Attribute("Name") == "BlocksManager");
                if (blockRegistry?.Elements("Values").Any(node => (string)node.Attribute("Name") == SubsystemBlocksManager.BlockIdsKey) != true) {
                    throw new InvalidDataException("The world has no saved block ID table.");
                }
                ModsManager.HookAction(
                    "ProjectXmlLoad",
                    loader => {
#pragma warning disable CS0618
                        loader.ProjectXmlLoad(projectNode);
#pragma warning restore CS0618
                        loader.ProjectXmlLoad(projectNode, worldInfo, gamesWidget);
                        return false;
                    }
                );
                BindModProjectHooks();
                GameDatabase database = GameRuntimeServices.Application.Database;
                ProjectData projectData = new(database, projectNode, valuesDictionary, true);
                m_project = new Project(database, projectData, project => GameRuntimeServices.CreateForProject(project));
                m_subsystemUpdate = m_project.FindSubsystem<SubsystemUpdate>(true);
            }
            m_worldInfo = worldInfo;
            Log.Information(
                LanguageControl.Get(fName, "1"),
                LanguageControl.Get("GameMode", worldInfo.WorldSettings.GameMode.ToString()),
                LanguageControl.Get("StartingPositionMode", worldInfo.WorldSettings.StartingPositionMode.ToString()),
                worldInfo.WorldSettings.Name,
                SettingsManager.VisibilityRange.ToString(),
                LanguageControl.Get("ResolutionMode", SettingsManager.ResolutionMode.ToString())
            );
        }

        public static void SaveProject(bool waitForCompletion, bool showErrorDialog) =>
            SaveProject(waitForCompletion, showErrorDialog, TerrainSavePurpose.Deterministic);

        internal static void SaveProject(bool waitForCompletion, bool showErrorDialog, TerrainSavePurpose purpose) {
            if (m_project != null && !IsNetworkProject) {
                double realTime = Time.RealTime;
                ProjectData projectData;
                IsSavingProjectToStorage = true;
                try {
                    projectData = CaptureProjectDataForSave(m_project, purpose);
                    RemoveRemotePlayerEntitiesFromStorageSave(projectData);
                }
                finally {
                    IsSavingProjectToStorage = false;
                }
                m_saveCompleted.WaitOne();
                m_saveCompleted.Reset();
                SubsystemGameInfo subsystemGameInfo = m_project.FindSubsystem<SubsystemGameInfo>(true);
                Task.Run(() => InternalSaveProject(projectData, subsystemGameInfo.DirectoryName, showErrorDialog));
                if (waitForCompletion) {
                    m_saveCompleted.WaitOne();
                }
                Log.Verbose(string.Format(LanguageControl.Get(fName, "4"), Math.Round((Time.RealTime - realTime) * 1000.0)));
            }
        }

        internal static ProjectData CaptureProjectDataForSave(Project project, TerrainSavePurpose purpose) {
            SubsystemTerrain terrain = project.FindSubsystem<SubsystemTerrain>();
            if (terrain == null) {
                return project.Save();
            }

            TerrainSavePurpose previous = terrain.SavePurpose;
            terrain.SavePurpose = purpose;
            try {
                return project.Save();
            }
            finally {
                terrain.SavePurpose = previous;
            }
        }

        public static void InternalSaveProject(ProjectData projectData, string directoryName, bool showErrorDialog) {
            try {
                string projectFileName = Storage.CombinePaths(directoryName, "Project.xml");
                WorldsManager.MakeQuickWorldBackup(directoryName);
                XElement xElement = new("Project");
                ModsManager.HookAction(
                    "ProjectXmlSave",
                    loader => {
                        loader.ProjectXmlSave(xElement);
                        return false;
                    }
                );
                projectData.Save(xElement);
                XmlUtils.SetAttributeValue(xElement, "Version", WorldsManager.ProjectFormatVersion);
                XmlUtils.SetAttributeValue(xElement, "APIVersion", ModsManager.APIVersionString);
                Storage.CreateDirectory(directoryName);
                PlayedTimeTracker.OnProjectXmlSaved();
                ModsManager.HookAction(
                    "OnProjectXmlSaved",
                    loader => {
                        loader.OnProjectXmlSaved(xElement);
                        return false;
                    }
                );
                WriteProjectXml(projectFileName, xElement);
            }
            catch (Exception ex) {
                if (showErrorDialog) {
                    Dispatcher.Dispatch(
                        delegate {
                            DialogsManager.ShowDialog(
                                null,
                                new MessageDialog(
                                    LanguageControl.Get(fName, "2"),
                                    $"{ex.Message}\n{LanguageControl.Get(fName, "3")}",
                                    LanguageControl.Ok,
                                    null,
                                    null
                                )
                            );
                        }
                    );
                }
                Log.Error($"{LanguageControl.Get(fName, "2")}\n{ex}");
            }
            finally {
                m_saveCompleted.Set();
            }
        }

        internal static void WriteProjectXml(string projectFileName, XElement project) {
            string pendingFileName = $"{projectFileName}.{Guid.NewGuid():N}.tmp";
            try {
                // 写完并关闭同目录临时文件后，再替换上一份完整存档。
                using (Stream stream = Storage.OpenFile(pendingFileName, OpenFileMode.Create)) {
                    XmlUtils.SaveXmlToStream(project, stream, null, true);
                }
                Storage.MoveFile(pendingFileName, projectFileName);
            }
            finally {
                Storage.TryDeleteFile(pendingFileName);
            }
        }

        public static void RemoveRemotePlayerEntitiesFromStorageSave(ProjectData projectData) {
            if (!NetworkManager.IsServerRunning || projectData?.EntityDataList?.EntitiesData == null || m_project == null) {
                return;
            }
            SubsystemPlayers subsystemPlayers = m_project.FindSubsystem<SubsystemPlayers>();
            HashSet<int> localPlayerIndexes = subsystemPlayers.PlayersData
                .Where(playerData => playerData.IsMainPlayer)
                .Select(playerData => playerData.PlayerIndex)
                .ToHashSet();
            projectData.EntityDataList.EntitiesData.RemoveAll(entityData => {
                ValuesDictionary playerComponentValues = entityData.ValuesDictionary.GetValue<ValuesDictionary>("Player", null);
                if (playerComponentValues == null) {
                    return false;
                }
                int playerIndex = playerComponentValues.GetValue("PlayerIndex", -1);
                return playerIndex >= 0 && !localPlayerIndexes.Contains(playerIndex);
            });
        }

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
            if (fixedDt == null 
                && !IsProjectAutoUpdateEnabled) {
                return;
            }
            if (SyncDispatcher.Count > 0
                && SyncDispatcher[0].Invoke()) {
                SyncDispatcher.RemoveAt(0);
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
                DisposeProject();
                ScreensManager.SwitchScreen("Play");
                ViewGameLogDialog dialog = new();
                dialog.SetErrorHead(11, 14);
                DialogsManager.ShowDialog(null, dialog);
            });
        }

        public static void DisposeProject() {
            if (m_project != null) {
                if (!IsNetworkProject && NetworkManager.IsServerRunning) {
                    NetworkManager.Stop();
                }
                ProjectDisposed?.Invoke(m_project);
                m_project.Dispose();
                m_project = null;
                m_subsystemUpdate = null;
                m_worldInfo = null;
                IsNetworkProject = false;
                PlayedTimeTracker.StopProject();
                ModsManager.HookAction(
                    "OnProjectDisposed",
                    loader => {
                        loader.OnProjectDisposed();
                        return false;
                    }
                );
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


