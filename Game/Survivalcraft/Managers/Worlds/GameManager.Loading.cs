using System.Xml.Linq;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;
using XmlUtilities;

namespace Game;

public static partial class GameManager {
    static bool m_loadingProject;

    public static void LoadProject(byte[] messagePackData) => LoadProject(messagePackData, gamesWidget: null);

    public static void LoadProject(WorldInfo worldInfo) => LoadProject(worldInfo, gamesWidget: null);

    public static void LoadProject(byte[] messagePackData, ContainerWidget gamesWidget) {
        LoadWorld(networkProject: true, new WorldInfo(), () => {
            GameDatabase database = GameRuntimeServices.Application.Database;
            ProjectData data = new(database, messagePackData, CreateWorldOverrides("NetWorld", gamesWidget), ignoreInvalidEntities: true);
            return new Project(database, data, ConfigureProject);
        });
        Log.Information("Loading network project...");
    }

    public static void LoadProject(WorldInfo worldInfo, ContainerWidget gamesWidget) {
        LoadWorld(networkProject: false, worldInfo, () => ReadLocalProject(worldInfo, gamesWidget));
        Log.Information(
            LanguageControl.Get(fName, "1"),
            LanguageControl.Get("GameMode", worldInfo.WorldSettings.Rules.GameMode.ToString()),
            LanguageControl.Get("StartingPositionMode", worldInfo.WorldSettings.SessionRules.StartingPositionMode.ToString()),
            worldInfo.WorldSettings.Identity.Name,
            SettingsManager.VisibilityRange.ToString(),
            LanguageControl.Get("ResolutionMode", SettingsManager.ResolutionMode.ToString())
        );
    }

    static Project ReadLocalProject(WorldInfo world, ContainerWidget gamesWidget) {
        WaitForProjectSave(world.DirectoryName);
        WorldsManager.RepairWorldIfNeeded(world.DirectoryName);
        using Stream stream = Storage.OpenFile(Storage.CombinePaths(world.DirectoryName, "Project.xml"), OpenFileMode.Read);
        XElement projectNode = XmlUtils.LoadXmlFromStream(stream, null, true);
        WorldsManager.ValidateProjectFormat(projectNode);
        XElement blockRegistry = projectNode.Element("Subsystems")?.Elements("Values")
            .SingleOrDefault(node => (string)node.Attribute("Name") == "BlocksManager");
        if (blockRegistry?.Elements("Values").Any(node => (string)node.Attribute("Name") == SubsystemBlocksManager.BlockIdsKey) != true) {
            throw new InvalidDataException("The world has no saved block ID table.");
        }
        ModsManager.HookAction(nameof(ModLoader.ProjectXmlLoad), loader => {
#pragma warning disable CS0618
            loader.ProjectXmlLoad(projectNode);
#pragma warning restore CS0618
            loader.ProjectXmlLoad(projectNode, world, gamesWidget);
            return false;
        });
        GameDatabase database = GameRuntimeServices.Application.Database;
        WorldLocalPlayerSnapshots localPlayers = GameRuntimeServices.IsHeadless ? WorldLocalPlayerSnapshots.Detach(projectNode) : null;
        ProjectData data = new(database, projectNode, CreateWorldOverrides(world.DirectoryName, gamesWidget), ignoreInvalidEntities: true);
        if (localPlayers == null) {
            return new Project(database, data, ConfigureProject);
        }
        data.NextEntityID = localPlayers.GetNextEntityId(data.NextEntityID);
        return new Project(database, data, project => ConfigureProject(project, localPlayers));
    }

    static GameRuntimeServices ConfigureProject(Project project) => ConfigureProject(project, null);

    static GameRuntimeServices ConfigureProject(Project project, WorldLocalPlayerSnapshots localPlayers) {
        project.Loaded += static loaded => {
            PlayedTimeTracker.StartProject(loaded);
            ModsManager.HookAction(nameof(ModLoader.OnProjectLoaded), loader => loader.OnProjectLoaded(loaded));
        };
        project.EntityAdded += static (_, args) =>
            ModsManager.HookAction(nameof(ModLoader.OnEntityAdd), loader => loader.OnEntityAdd(args.Entity));
        project.EntityRemoved += static (_, args) =>
            ModsManager.HookAction(nameof(ModLoader.OnEntityRemove), loader => loader.OnEntityRemove(args.Entity));
        project.EntityComponentsInitialized += static (entity, components) =>
            ModsManager.HookAction(nameof(ModLoader.EntityComponentsInitialized), loader => loader.EntityComponentsInitialized(entity, components));
        project.BeforeSubsystemsAndEntitiesLoad += static loading =>
            ModsManager.HookAction(nameof(ModLoader.ProjectBeforeSubsystemsAndEntitiesLoad), loader => loader.ProjectBeforeSubsystemsAndEntitiesLoad(loading));
        return GameRuntimeServices.CreateForProject(project, localPlayers);
    }

    static ValuesDictionary CreateWorldOverrides(string directory, ContainerWidget gamesWidget) {
        ValuesDictionary gameInfo = new();
        gameInfo.SetValue("WorldDirectoryName", directory);
        ValuesDictionary views = new();
        views.SetValue("GamesWidget", gamesWidget);
        ValuesDictionary overrides = new();
        overrides.SetValue("GameInfo", gameInfo);
        overrides.SetValue("Views", views);
        return overrides;
    }

    internal static void LoadWorld(bool networkProject, WorldInfo world, Func<Project> createProject) {
        if (m_disposingProject || m_loadingProject || IsSavingProjectToStorage || m_writingProjectSave) {
            throw new InvalidOperationException("当前世界正在切换或存档，不能从回调内加载另一个世界。");
        }

        m_loadingProject = true;
        try {
            DisposeProject();
            IsNetworkProject = networkProject;
            Project candidate = null;
            try {
                if (SettingsManager.LetRamdomStatic) {
                    Random.ResetSeedSequence(0);
                }
                candidate = createProject();
                SubsystemUpdate update = candidate.FindSubsystem<SubsystemUpdate>(throwOnError: true);
                // 模组可在构建期间询问联机模式。项目、更新器和世界信息在校验成功后才发布。
                m_subsystemUpdate = update;
                m_worldInfo = world;
                m_project = candidate;
            }
            catch (Exception loadError) {
                List<Exception> errors = [loadError];
                if (candidate != null) {
                    RunProjectCleanupStep(candidate.Dispose, ref errors);
                }
                IsNetworkProject = false;
                RunProjectCleanupStep(PlayedTimeTracker.StopProject, ref errors);
                if (errors.Count > 1) {
                    throw new AggregateException(errors);
                }
                throw;
            }
        }
        finally {
            m_loadingProject = false;
        }
    }
}
