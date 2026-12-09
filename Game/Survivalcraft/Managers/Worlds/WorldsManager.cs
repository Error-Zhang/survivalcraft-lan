using System.Xml.Linq;
using Engine;
using TemplatesDatabase;
using XmlUtilities;

namespace Game {
    public static partial class WorldsManager {
        static WorldInfo[] m_worldInfos = [];

        public static ReadOnlyList<string> m_newWorldNames;

        public static string WorldsDirectoryName = ModsManager.WorldsDirectoryName;

        public const int MaxAllowedWorlds = 30;

        public const string ProjectFormatVersion = "4";
        public const string WorldProjectTemplateName = "GameProject";

        public static ReadOnlyList<string> NewWorldNames => m_newWorldNames;

        public static ReadOnlyList<WorldInfo> WorldInfos => new(Volatile.Read(ref m_worldInfos));

        public static event Action<string> WorldDeleted;
        public static bool Loaded;

        public static void Initialize() => Initialize(GameRuntimeServices.Application);

        internal static void Initialize(GameRuntimeServices runtime) {
            if (Loaded) {
                return;
            }
            Storage.CreateDirectory(WorldsDirectoryName);
            RecoverInterruptedWorldRestores(WorldsDirectoryName, Storage.SupportsDirectoryMove);
            string text = runtime.GetContent<string>("NewWorldNames");
            m_newWorldNames = new ReadOnlyList<string>(text.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries));
            Loaded = true;
        }

        public static void DeleteWorld(string directoryName) {
            GameManager.WaitForProjectSave(directoryName);
            lock (s_worldArchiveLock) {
                if (Storage.DirectoryExists(directoryName)) {
                    DeleteWorldContents(directoryName, null);
                    Storage.DeleteDirectory(directoryName);
                }
            }
            WorldDeleted?.Invoke(directoryName);
        }

        public static void RepairWorldIfNeeded(string directoryName) {
            string projectPath = Storage.CombinePaths(directoryName, "Project.xml");
            XElement project = ReadProjectFile(projectPath);
            if (project?.Name == "Project") {
                ValidateProjectFormat(project);
                return;
            }

            string backupPath = Storage.CombinePaths(directoryName, "Project.bak");
            if (!IsCurrentProject(ReadProjectFile(backupPath))) {
                throw new InvalidOperationException("The world project is damaged and has no valid backup.");
            }
            Log.Warning($"Restoring world project from backup at \"{backupPath}\".");
            Storage.CopyFile(backupPath, projectPath);
        }

        internal static void ValidateProjectFormat(XElement project) {
            if (!IsCurrentProject(project)) {
                throw new InvalidDataException($"Unsupported world format '{(string)project?.Attribute("Version")}'.");
            }
        }

        static bool IsCurrentProject(XElement project) =>
            project?.Name == "Project" && (string)project.Attribute("Version") == ProjectFormatVersion;

        public static void MakeQuickWorldBackup(string directoryName) {
            string text = Storage.CombinePaths(directoryName, "Project.xml");
            if (Storage.FileExists(text)) {
                string destinationPath = Storage.CombinePaths(directoryName, "Project.bak");
                Storage.CopyFile(text, destinationPath);
            }
        }

        public static void UpdateWorldsList() => PublishWorldInfos(ReadWorldInfos());

        internal static WorldInfo[] ReadWorldInfos(CancellationToken cancellation = default) {
            cancellation.ThrowIfCancellationRequested();
            string worldsDirectory = WorldsDirectoryName;
            RecoverInterruptedWorldRestores(worldsDirectory, Storage.SupportsDirectoryMove);
            List<WorldInfo> worlds = [];
            foreach (string item in Storage.ListDirectoryNames(worldsDirectory)) {
                cancellation.ThrowIfCancellationRequested();
                if (IsWorldArchiveStagingName(item)) {
                    continue;
                }
                WorldInfo worldInfo = GetWorldInfo(Storage.CombinePaths(worldsDirectory, item));
                if (worldInfo != null) {
                    worlds.Add(worldInfo);
                }
            }
            return worlds.ToArray();
        }

        internal static void PublishWorldInfos(WorldInfo[] worlds) => Volatile.Write(ref m_worldInfos, worlds);

        public static bool ValidateWorldName(string name) {
            if (string.IsNullOrEmpty(name)
                || name.Contains('\\')
                || name.Contains('\n')
                || name.Length > 128) {
                return false;
            }
            return true;
        }

        public static WorldInfo GetWorldInfo(string directoryName) {
            if (Storage.FileExists(Storage.CombinePaths(directoryName, ArchivePublishingMarker))) {
                return null;
            }
            bool hasFiles = false;
            long size = 0;
            DateTime newestFile = DateTime.MinValue;
            try {
                foreach ((long fileSize, DateTime lastWrite) in Storage.EnumerateFileTreeMetadata(directoryName)) {
                    hasFiles = true;
                    size += fileSize;
                    if (lastWrite > newestFile) {
                        newestFile = lastWrite;
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                Log.Error(ExceptionManager.MakeFullErrorMessage($"Error enumerating world files in \"{directoryName}\".", error));
            }

            string projectPath = Storage.CombinePaths(directoryName, "Project.xml");
            bool hasProject = Storage.FileExists(projectPath);
            if (!hasFiles && !hasProject) {
                return null;
            }

            WorldInfo worldInfo = new() { DirectoryName = directoryName, Size = size, LastSaveTime = newestFile };
            if (hasProject) {
                try {
                    ReadWorldProjectInfo(worldInfo, projectPath);
                }
                catch (Exception error) {
                    Log.Error(ExceptionManager.MakeFullErrorMessage($"Error getting data from project file \"{projectPath}\".", error));
                }
            }
            return worldInfo;
        }

        static void ReadWorldProjectInfo(WorldInfo worldInfo, string projectPath) {
            using Stream stream = Storage.OpenFile(projectPath, OpenFileMode.Read);
            XElement project = XmlUtils.LoadXmlFromStream(stream, null, true);
            worldInfo.SerializationVersion = XmlUtils.GetAttributeValue(project, "Version", string.Empty);
            worldInfo.APIVersion = XmlUtils.GetAttributeValue(project, "APIVersion", string.Empty);
            ValidateProjectFormat(project);

            ValuesDictionary settings = new();
            settings.ApplyOverrides(GetGameInfoNode(project));
            WorldSettingsSerializer.Load(worldInfo.WorldSettings, settings);
            XElement players = GetPlayersNode(project).Elements().First(element => XmlUtils.GetAttributeValue<string>(element, "Name") == "Players");
            foreach (XElement player in players.Elements()) {
                XElement skin = player.Elements().FirstOrDefault(element => XmlUtils.GetAttributeValue(element, "Name", string.Empty) == "CharacterSkinName");
                PlayerInfo playerInfo = new();
                worldInfo.PlayerInfos.Add(playerInfo);
                if (skin != null) {
                    playerInfo.CharacterSkinName = XmlUtils.GetAttributeValue(skin, "Value", string.Empty);
                }
            }
        }

        public static WorldSettings CreateNewWorldSettings(string name) {
            WorldSettings settings = NewWorldDefaults.Create();
            settings.Identity.Name = name;
            return settings;
        }

        public static WorldInfo CreateWorld(WorldSettings worldSettings) => CreateWorld(worldSettings, GameRuntimeServices.Application);

        internal static WorldInfo CreateWorld(WorldSettings worldSettings, GameRuntimeServices runtime) =>
            CreateWorld(worldSettings, runtime, WorldsDirectoryName, Storage.SupportsDirectoryMove);

        internal static WorldInfo CreateWorld(WorldSettings worldSettings, GameRuntimeServices runtime,
            string worldsDirectory, bool supportsDirectoryMove) {
            if (!ValidateWorldName(worldSettings.Identity.Name)) {
                throw new InvalidOperationException($"World name \"{worldSettings.Identity.Name}\" is invalid.");
            }
            ValuesDictionary settings = new();
            WorldSettingsSerializer.Save(worldSettings, settings, false);
            settings.SetValue("WorldSeed", GetWorldSeed(worldSettings));
            ValuesDictionary blockRegistry = new();
            blockRegistry.SetValue(SubsystemBlocksManager.BlockIdsKey, runtime.BlockRegistry.SaveBlockIds());

            lock (s_worldArchiveLock) {
                string destination = GetUnusedWorldDirectoryName(worldsDirectory);
                settings.SetValue("WorldDirectoryName", destination);
                XElement project = CreateWorldProject(settings, blockRegistry);
                string staged = Storage.CombinePaths(worldsDirectory, ArchiveStagingPrefix + Guid.NewGuid().ToString("N"));
                try {
                    Storage.CreateDirectory(staged);
                    string stagedProject = Storage.CombinePaths(staged, "Project.xml");
                    GameManager.WriteProjectXml(stagedProject, project);
                    WorldInfo world = new() {
                        DirectoryName = destination,
                        Size = Storage.GetFileSize(stagedProject),
                        LastSaveTime = Storage.GetFileLastWriteTime(stagedProject)
                    };
                    ReadWorldProjectInfo(world, stagedProject);
                    if (supportsDirectoryMove) {
                        Storage.MoveDirectory(staged, destination);
                    }
                    else {
                        PublishNewWorldByCopy(staged, destination);
                    }
                    return world;
                }
                finally {
                    CleanupArchiveStaging(staged);
                }
            }
        }

        static int GetWorldSeed(WorldSettings settings) {
            if (settings.Identity.CustomWorldSeed) {
                return settings.Identity.WorldSeed;
            }
            if (string.IsNullOrEmpty(settings.Identity.Seed)) {
                return (int)(long)(Time.RealTime * 1000.0);
            }
            if (settings.Identity.Seed == "0") {
                return 0;
            }
            int seed = 0;
            int weight = 1;
            foreach (char character in settings.Identity.Seed) {
                seed += character * weight;
                weight += 29;
            }
            return seed;
        }

        static XElement CreateWorldProject(ValuesDictionary settings, ValuesDictionary blockRegistry) {
            ValuesDictionary players = new();
            players.SetValue("Players", new ValuesDictionary());
            XElement gameInfoNode = new("Values", new XAttribute("Name", "GameInfo"));
            XElement playersNode = new("Values", new XAttribute("Name", "Players"));
            XElement blocksNode = new("Values", new XAttribute("Name", "BlocksManager"));
            settings.Save(gameInfoNode);
            players.Save(playersNode);
            blockRegistry.Save(blocksNode);
            return new XElement("Project", new XAttribute("Name", WorldProjectTemplateName),
                new XAttribute("Version", ProjectFormatVersion), new XAttribute("APIVersion", ModsManager.APIVersionString),
                new XElement("Subsystems", gameInfoNode, playersNode, blocksNode));
        }

        public static void ChangeWorld(string directoryName, WorldSettings worldSettings) {
            GameManager.WaitForProjectSave(directoryName);
            lock (s_worldArchiveLock) {
                string path = Storage.CombinePaths(directoryName, "Project.xml");
                if (!Storage.FileExists(path)) {
                    return;
                }
                XElement project;
                using (Stream stream = Storage.OpenFile(path, OpenFileMode.Read)) {
                    project = XmlUtils.LoadXmlFromStream(stream, null, true);
                }
                XElement gameInfoNode = GetGameInfoNode(project);
                ValuesDictionary settings = new();
                settings.ApplyOverrides(gameInfoNode);
                GameMode previousMode = settings.GetValue<GameMode>("GameMode");
                WorldSettingsSerializer.Save(worldSettings, settings, true);
                gameInfoNode.RemoveNodes();
                settings.Save(gameInfoNode);

                if (previousMode == worldSettings.Rules.GameMode) {
                    GameManager.WriteProjectXml(path, project);
                }
                else {
                    ChangeAdventureMode(directoryName, path, project, worldSettings.Rules.GameMode == GameMode.Adventure);
                }
            }
        }

        static void ChangeAdventureMode(string directoryName, string projectPath, XElement project, bool adventure) {
            const string snapshotName = "AdventureRestart";
            // 回滚文件与 Project.xml 同目录。快照不会收录 .snapshot 文件。
            string rollback = MakeSnapshotFilename(directoryName, ArchiveStagingPrefix + Guid.NewGuid().ToString("N"));
            bool preserveRollback = false;
            try {
                Storage.CopyFile(projectPath, rollback);
                GameManager.WriteProjectXml(projectPath, project);
                try {
                    if (adventure) {
                        WriteWorldSnapshot(directoryName, snapshotName);
                    }
                    else {
                        Storage.DeleteFileIfExists(MakeSnapshotFilename(directoryName, snapshotName));
                    }
                }
                catch (Exception snapshotError) {
                    try {
                        Storage.MoveFile(rollback, projectPath);
                    }
                    catch (Exception rollbackError) {
                        preserveRollback = true;
                        throw new IOException($"无法恢复世界设置 {projectPath}，原文件保留在 {rollback}。",
                            new AggregateException(snapshotError, rollbackError));
                    }
                    throw;
                }
            }
            finally {
                if (!preserveRollback && !Storage.TryDeleteFile(rollback)) {
                    Log.Warning($"无法清理世界设置的回滚文件 {rollback}。");
                }
            }
        }

        public static string GetUnusedWorldDirectoryName() => GetUnusedWorldDirectoryName(WorldsDirectoryName);

        static string GetUnusedWorldDirectoryName(string worldsDirectory) {
            string text = Storage.CombinePaths(worldsDirectory, "World");
            for (int i = 0; i < 1000; i++) {
                string arg = Storage.CombinePaths(Storage.GetDirectoryName(text), Storage.GetFileNameWithoutExtension(text));
                string extension = Storage.GetExtension(text);
                string text2 = $"{arg}{(i > 0 ? i.ToString() : string.Empty)}{extension}";
                if (!Storage.DirectoryExists(text2)
                    && !Storage.FileExists(text2)) {
                    return text2;
                }
            }
            throw new InvalidOperationException($"Out of filenames for root \"{text}\".");
        }

        public static void RecursiveEnumerateDirectory(string directoryName,
            List<string> files,
            List<string> directories,
            Func<string, bool> filesFilter) {
            try {
                foreach (string item in Storage.ListDirectoryNames(directoryName)) {
                    string text = Storage.CombinePaths(directoryName, item);
                    RecursiveEnumerateDirectory(text, files, directories, filesFilter);
                    directories?.Add(text);
                }
                if (files != null) {
                    foreach (string item2 in Storage.ListFileNames(directoryName)) {
                        string text2 = Storage.CombinePaths(directoryName, item2);
                        if (filesFilter == null
                            || filesFilter(text2)) {
                            files.Add(text2);
                        }
                    }
                }
            }
            catch (Exception ex) {
                Log.Error($"Error enumerating files/directories. Reason: {ex.Message}");
            }
        }

        public static XElement GetGameInfoNode(XElement projectNode) {
            XElement xElement = (from n in projectNode.Element("Subsystems")?.Elements("Values")
                                 where XmlUtils.GetAttributeValue(n, "Name", string.Empty) == "GameInfo"
                                 select n).FirstOrDefault();
            if (xElement != null) {
                return xElement;
            }
            throw new InvalidOperationException("GameInfo node not found in project.");
        }

        public static XElement GetSubsystemNode(XElement projectNode, string subsystemName) => GetSubsystemNode(projectNode, subsystemName, true);

        /// <summary>
        ///     保证和旧引用的兼容性，这里不使用默认参数
        /// </summary>
        public static XElement GetSubsystemNode(XElement projectNode, string subsystemName, bool throwOnError) {
            XElement xElement = (from n in projectNode.Element("Subsystems")?.Elements("Values")
                                 where XmlUtils.GetAttributeValue(n, "Name", string.Empty) == subsystemName
                                 select n).FirstOrDefault();
            if (xElement != null) {
                return xElement;
            }
            if (throwOnError) {
                throw new InvalidOperationException($"{subsystemName} node not found in project.");
            }
            return null;
        }

        public static XElement GetPlayersNode(XElement projectNode) {
            XElement xElement = (from n in projectNode.Element("Subsystems")?.Elements("Values")
                                 where XmlUtils.GetAttributeValue(n, "Name", string.Empty) == "Players"
                                 select n).FirstOrDefault();
            if (xElement != null) {
                return xElement;
            }
            throw new InvalidOperationException("Players node not found in project.");
        }

        public static XElement GetProjectNode(WorldInfo worldInfo) {
            string text = Storage.CombinePaths(worldInfo.DirectoryName, "Project.xml");
            try {
                if (Storage.FileExists(text)) {
                    using (Stream stream = Storage.OpenFile(text, OpenFileMode.Read)) {
                        XElement xElement = XmlUtils.LoadXmlFromStream(stream, null, true);
                        return xElement;
                    }
                }
                return null;
            }
            catch (Exception) {
                return null;
            }
        }

        public static void DeleteWorldContents(string directoryName, Func<string, bool> filter) {
            List<string> list = new();
            List<string> list2 = new();
            RecursiveEnumerateDirectory(directoryName, list, list2, filter);
            foreach (string item in list) {
                Storage.DeleteFile(item);
            }
            foreach (string item2 in list2) {
                Storage.DeleteDirectory(item2);
            }
        }

        static XElement ReadProjectFile(string fileName) {
            try {
                if (Storage.FileExists(fileName)) {
                    using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
                    return XmlUtils.LoadXmlFromStream(stream, null, false);
                }
                return null;
            }
            catch (Exception) {
                return null;
            }
        }
    }
}
