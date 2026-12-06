using System.IO.Compression;
using System.Xml.Linq;
using Engine;
using TemplatesDatabase;
using XmlUtilities;

namespace Game {
    public static class WorldsManager {
        public static List<WorldInfo> m_worldInfos = [];

        public static ReadOnlyList<string> m_newWorldNames;

        public static string WorldsDirectoryName = ModsManager.WorldsDirectoryName;

        public const int MaxAllowedWorlds = 30;

        public const string ProjectFormatVersion = "4";
        public const string WorldProjectTemplateName = "GameProject";

        public static ReadOnlyList<string> NewWorldNames => m_newWorldNames;

        public static ReadOnlyList<WorldInfo> WorldInfos => new(m_worldInfos);

        public static event Action<string> WorldDeleted;
        public static bool Loaded;

        public static void Initialize() => Initialize(GameRuntimeServices.Application);

        internal static void Initialize(GameRuntimeServices runtime) {
            if (Loaded) {
                return;
            }
            Storage.CreateDirectory(WorldsDirectoryName);
            string text = runtime.GetContent<string>("NewWorldNames");
            m_newWorldNames = new ReadOnlyList<string>(text.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries));
            Loaded = true;
        }

        public static string ImportWorld(Stream sourceStream) {
            if (MarketplaceManager.IsTrialMode) {
                throw new InvalidOperationException("Cannot import worlds in trial mode.");
            }
            using ZipArchive archive = new(sourceStream, ZipArchiveMode.Read, leaveOpen: true);
            List<(ZipArchiveEntry Entry, string Path)> entries = ReadWorldArchiveEntries(archive);
            ValidateArchivedProject(entries);
            string unusedWorldDirectoryName = GetUnusedWorldDirectoryName();
            Storage.CreateDirectory(unusedWorldDirectoryName);
            UnpackWorld(unusedWorldDirectoryName, entries, true);
            if (!IsCurrentProject(ReadProjectFile(Storage.CombinePaths(unusedWorldDirectoryName, "Project.xml")))) {
                try {
                    DeleteWorld(unusedWorldDirectoryName);
                }
                catch {
                    // ignored
                }
                throw new InvalidOperationException("Cannot import world because it does not contain valid world data.");
            }
            return unusedWorldDirectoryName;
        }

        public static void ExportWorld(string directoryName, Stream targetStream) {
            PackWorld(directoryName, targetStream, null, true);
        }

        public static void DeleteWorld(string directoryName) {
            if (Storage.DirectoryExists(directoryName)) {
                DeleteWorldContents(directoryName, null);
                Storage.DeleteDirectory(directoryName);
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

        public static bool SnapshotExists(string directoryName, string snapshotName) =>
            Storage.FileExists(MakeSnapshotFilename(directoryName, snapshotName));

        public static void TakeWorldSnapshot(string directoryName, string snapshotName) {
            using (Stream targetStream = Storage.OpenFile(MakeSnapshotFilename(directoryName, snapshotName), OpenFileMode.Create)) {
                PackWorld(directoryName, targetStream, fn => Path.GetExtension(fn).ToLower() != ".snapshot", false);
            }
        }

        public static void RestoreWorldFromSnapshot(string directoryName, string snapshotName) {
            if (SnapshotExists(directoryName, snapshotName)) {
                using Stream sourceStream = Storage.OpenFile(MakeSnapshotFilename(directoryName, snapshotName), OpenFileMode.Read);
                using ZipArchive archive = new(sourceStream, ZipArchiveMode.Read, leaveOpen: true);
                List<(ZipArchiveEntry Entry, string Path)> entries = ReadWorldArchiveEntries(archive);
                ValidateArchivedProject(entries);
                DeleteWorldContents(directoryName, fn => Storage.GetExtension(fn).ToLower() != ".snapshot");
                UnpackWorld(directoryName, entries, false);
            }
        }

        public static void DeleteWorldSnapshot(string directoryName, string snapshotName) {
            string path = MakeSnapshotFilename(directoryName, snapshotName);
            if (Storage.FileExists(path)) {
                Storage.DeleteFile(path);
            }
        }

        public static void UpdateWorldsList() {
            m_worldInfos.Clear();
            foreach (string item in Storage.ListDirectoryNames(WorldsDirectoryName)) {
                WorldInfo worldInfo = GetWorldInfo(Storage.CombinePaths(WorldsDirectoryName, item));
                if (worldInfo != null) {
                    m_worldInfos.Add(worldInfo);
                }
            }
        }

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
            WorldInfo worldInfo = new() { DirectoryName = directoryName, LastSaveTime = DateTime.MinValue };
            List<string> list = new();
            RecursiveEnumerateDirectory(directoryName, list, null, null);
            if (list.Count > 0) {
                foreach (string item in list) {
                    DateTime fileLastWriteTime = Storage.GetFileLastWriteTime(item);
                    if (fileLastWriteTime > worldInfo.LastSaveTime) {
                        worldInfo.LastSaveTime = fileLastWriteTime;
                    }
                    try {
                        worldInfo.Size += Storage.GetFileSize(item);
                    }
                    catch (Exception e2) {
                        Log.Error(ExceptionManager.MakeFullErrorMessage($"Error getting size of file \"{item}\".", e2));
                    }
                }
                string text = Storage.CombinePaths(directoryName, "Project.xml");
                try {
                    if (Storage.FileExists(text)) {
                        using (Stream stream = Storage.OpenFile(text, OpenFileMode.Read)) {
                            XElement xElement = XmlUtils.LoadXmlFromStream(stream, null, true);
                            worldInfo.SerializationVersion = XmlUtils.GetAttributeValue(xElement, "Version", string.Empty);
                            worldInfo.APIVersion = XmlUtils.GetAttributeValue(xElement, "APIVersion", string.Empty);
                            ValidateProjectFormat(xElement);
                            XElement gameInfoNode = GetGameInfoNode(xElement);
                            ValuesDictionary valuesDictionary = new();
                            valuesDictionary.ApplyOverrides(gameInfoNode);
                            worldInfo.WorldSettings.Load(valuesDictionary);
                            foreach (XElement item2 in (from e in GetPlayersNode(xElement).Elements()
                                                        where XmlUtils.GetAttributeValue<string>(e, "Name") == "Players"
                                                        select e).First()
                                .Elements()) {
                                PlayerInfo playerInfo = new();
                                worldInfo.PlayerInfos.Add(playerInfo);
                                XElement xElement2 = (from e in item2.Elements()
                                                      where XmlUtils.GetAttributeValue(e, "Name", string.Empty) == "CharacterSkinName"
                                                      select e).FirstOrDefault();
                                if (xElement2 != null) {
                                    playerInfo.CharacterSkinName = XmlUtils.GetAttributeValue(xElement2, "Value", string.Empty);
                                }
                            }
                            return worldInfo;
                        }
                    }
                    return worldInfo;
                }
                catch (Exception e3) {
                    Log.Error(ExceptionManager.MakeFullErrorMessage($"Error getting data from project file \"{text}\".", e3));
                    return worldInfo;
                }
            }
            return null;
        }

        public static WorldSettings CreateNewWorldSettings(string name) {
            WorldSettings settings = NewWorldDefaults.Create();
            settings.Name = name;
            return settings;
        }

        public static WorldInfo CreateWorld(WorldSettings worldSettings) => CreateWorld(worldSettings, GameRuntimeServices.Application);

        internal static WorldInfo CreateWorld(WorldSettings worldSettings, GameRuntimeServices runtime) {
            string unusedWorldDirectoryName = GetUnusedWorldDirectoryName();
            Storage.CreateDirectory(unusedWorldDirectoryName);
            if (!ValidateWorldName(worldSettings.Name)) {
                throw new InvalidOperationException($"World name \"{worldSettings.Name}\" is invalid.");
            }
            int worldSeed;
            if (worldSettings.CustomWorldSeed) {
                worldSeed = worldSettings.WorldSeed;
            }
            else if (string.IsNullOrEmpty(worldSettings.Seed)) {
                worldSeed = (int)(long)(Time.RealTime * 1000.0);
            }
            else if (worldSettings.Seed == "0") {
                worldSeed = 0;
            }
            else {
                worldSeed = 0;
                int num2 = 1;
                string seed = worldSettings.Seed;
                foreach (char c in seed) {
                    worldSeed += c * num2;
                    num2 += 29;
                }
            }
            ValuesDictionary valuesDictionary = new();
            worldSettings.Save(valuesDictionary, false);
            valuesDictionary.SetValue("WorldDirectoryName", unusedWorldDirectoryName);
            valuesDictionary.SetValue("WorldSeed", worldSeed);
            ValuesDictionary valuesDictionary2 = new();
            valuesDictionary2.SetValue("Players", new ValuesDictionary());
            XElement xElement = new("Project");
            XmlUtils.SetAttributeValue(xElement, "Name", WorldProjectTemplateName);
            XmlUtils.SetAttributeValue(xElement, "Version", ProjectFormatVersion);
            XmlUtils.SetAttributeValue(xElement, "APIVersion", ModsManager.APIVersionString);
            XElement xElement2 = new("Subsystems");
            xElement.Add(xElement2);
            XElement xElement3 = new("Values");
            XmlUtils.SetAttributeValue(xElement3, "Name", "GameInfo");
            valuesDictionary.Save(xElement3);
            xElement2.Add(xElement3);
            XElement xElement4 = new("Values");
            XmlUtils.SetAttributeValue(xElement4, "Name", "Players");
            valuesDictionary2.Save(xElement4);
            xElement2.Add(xElement4);
            ValuesDictionary blockRegistry = new();
            blockRegistry.SetValue(SubsystemBlocksManager.BlockIdsKey, runtime.BlockRegistry.SaveBlockIds());
            XElement blockRegistryNode = new("Values", new XAttribute("Name", "BlocksManager"));
            blockRegistry.Save(blockRegistryNode);
            xElement2.Add(blockRegistryNode);
            using (Stream stream = Storage.OpenFile(Storage.CombinePaths(unusedWorldDirectoryName, "Project.xml"), OpenFileMode.Create)) {
                XmlUtils.SaveXmlToStream(xElement, stream, null, true);
            }
            return GetWorldInfo(unusedWorldDirectoryName);
        }

        public static void ChangeWorld(string directoryName, WorldSettings worldSettings) {
            string path = Storage.CombinePaths(directoryName, "Project.xml");
            if (!Storage.FileExists(path)) {
                return;
            }
            XElement xElement;
            using (Stream stream = Storage.OpenFile(path, OpenFileMode.Read)) {
                xElement = XmlUtils.LoadXmlFromStream(stream, null, true);
            }
            XElement gameInfoNode = GetGameInfoNode(xElement);
            ValuesDictionary valuesDictionary = new();
            valuesDictionary.ApplyOverrides(gameInfoNode);
            GameMode value = valuesDictionary.GetValue<GameMode>("GameMode");
            worldSettings.Save(valuesDictionary, true);
            gameInfoNode.RemoveNodes();
            valuesDictionary.Save(gameInfoNode);
            using (Stream stream2 = Storage.OpenFile(path, OpenFileMode.Create)) {
                XmlUtils.SaveXmlToStream(xElement, stream2, null, true);
            }
            if (worldSettings.GameMode != value) {
                if (worldSettings.GameMode == GameMode.Adventure) {
                    TakeWorldSnapshot(directoryName, "AdventureRestart");
                }
                else {
                    DeleteWorldSnapshot(directoryName, "AdventureRestart");
                }
            }
        }

        public static string GetUnusedWorldDirectoryName() {
            string text = Storage.CombinePaths(WorldsDirectoryName, "World");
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

        public static void PackWorld(string directoryName, Stream targetStream, Func<string, bool> filter, bool embedExternalContent) {
            List<string> files = [];
            RecursiveEnumerateDirectory(directoryName, files, null, null);
            if (files.Count == 0) {
                throw new InvalidOperationException("Directory does not contain a world.");
            }

            using ZipArchive zipArchive = new(targetStream, ZipArchiveMode.Create, leaveOpen: true);
            string prefix = directoryName.Replace('\\', '/').TrimEnd('/') + "/";
            foreach (string item in files) {
                if (filter != null && !filter(item)) {
                    continue;
                }

                using Stream source = Storage.OpenFile(item, OpenFileMode.Read);
                string normalized = item.Replace('\\', '/');
                if (!normalized.StartsWith(prefix, StringComparison.Ordinal)) {
                    throw new InvalidDataException($"World file is outside {directoryName}.");
                }
                WriteArchiveEntry(zipArchive, normalized[prefix.Length..], source);
            }
            if (embedExternalContent) {
                WorldInfo worldInfo = GetWorldInfo(directoryName);
                if (!BlocksTexturesManager.IsBuiltIn(worldInfo.WorldSettings.BlocksTextureName)) {
                    try {
                        using Stream source2 = Storage.OpenFile(
                            BlocksTexturesManager.GetFileName(worldInfo.WorldSettings.BlocksTextureName),
                            OpenFileMode.Read
                        );
                        string filenameInZip = Storage.CombinePaths(
                            "EmbeddedContent",
                            $"{Storage.GetFileNameWithoutExtension(worldInfo.WorldSettings.BlocksTextureName)}.scbtex"
                        );
                        WriteArchiveEntry(zipArchive, filenameInZip, source2);
                    }
                    catch (Exception ex) {
                        Log.Warning($"Failed to embed blocks texture \"{worldInfo.WorldSettings.BlocksTextureName}\". Reason: {ex.Message}");
                    }
                }
                foreach (PlayerInfo playerInfo in worldInfo.PlayerInfos) {
                    if (!CharacterSkinsManager.IsBuiltIn(playerInfo.CharacterSkinName)) {
                        try {
                            using Stream source3 = Storage.OpenFile(
                                CharacterSkinsManager.GetFileName(playerInfo.CharacterSkinName),
                                OpenFileMode.Read
                            );
                            string filenameInZip2 = Storage.CombinePaths(
                                "EmbeddedContent",
                                $"{Storage.GetFileNameWithoutExtension(playerInfo.CharacterSkinName)}.scskin"
                            );
                            WriteArchiveEntry(zipArchive, filenameInZip2, source3);
                        }
                        catch (Exception ex2) {
                            Log.Warning($"Failed to embed character skin \"{playerInfo.CharacterSkinName}\". Reason: {ex2.Message}");
                        }
                    }
                }
            }
        }

        static void WriteArchiveEntry(ZipArchive archive, string path, Stream source) {
            ZipArchiveEntry entry = archive.CreateEntry(path.Replace('\\', '/'));
            using Stream destination = entry.Open();
            source.CopyTo(destination);
        }

        public static void UnpackWorld(string directoryName, Stream sourceStream, bool importEmbeddedExternalContent) {
            using ZipArchive archive = new(sourceStream, ZipArchiveMode.Read, leaveOpen: true);
            UnpackWorld(directoryName, ReadWorldArchiveEntries(archive), importEmbeddedExternalContent);
        }

        static List<(ZipArchiveEntry Entry, string Path)> ReadWorldArchiveEntries(ZipArchive archive) {
            List<(ZipArchiveEntry Entry, string Path)> files = new(archive.Entries.Count);
            foreach (ZipArchiveEntry entry in archive.Entries) {
                string path = entry.FullName.Replace('\\', '/');
                bool isDirectory = path.EndsWith('/') && entry.Length == 0;
                string relativePath = isDirectory ? path[..^1] : path;
                if (relativePath.Contains(':') || relativePath.Contains('\0')
                    || relativePath.Split('/').Any(segment => segment.Length == 0 || segment.EndsWith('.') || segment.EndsWith(' '))) {
                    throw new InvalidDataException($"Invalid world archive entry \"{path}\".");
                }
                if (!isDirectory) {
                    files.Add((entry, relativePath));
                }
            }
            return files;
        }

        static void UnpackWorld(string directoryName, List<(ZipArchiveEntry Entry, string Path)> entries, bool importEmbeddedExternalContent) {
            if (!Storage.DirectoryExists(directoryName)) {
                throw new InvalidOperationException($"Cannot import world into \"{directoryName}\" because this directory does not exist.");
            }
            foreach ((ZipArchiveEntry entry, string path) in entries) {
                if (path.StartsWith("EmbeddedContent/", StringComparison.Ordinal)) {
                    try {
                        if (importEmbeddedExternalContent) {
                            using Stream source = entry.Open();
                            using MemoryStream content = new();
                            source.CopyTo(content);
                            content.Position = 0;
                            ExternalContentType type = ExternalContentManager.ExtensionToType(Storage.GetExtension(path));
                            ExternalContentManager.ImportExternalContentSync(content, type, Storage.GetFileNameWithoutExtension(path));
                        }
                    }
                    catch (Exception ex) {
                        Log.Warning($"Failed to import embedded content \"{path}\". Reason: {ex.Message}");
                    }
                }
                else {
                    string filePath = Storage.CombinePaths(directoryName, path);
                    Storage.CreateDirectory(Storage.GetDirectoryName(filePath));
                    using Stream source = entry.Open();
                    using Stream destination = Storage.OpenFile(filePath, OpenFileMode.Create);
                    source.CopyTo(destination);
                }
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

        public static string MakeSnapshotFilename(string directoryName, string snapshotName) =>
            Storage.CombinePaths(directoryName, $"{snapshotName}.snapshot");

        static void ValidateArchivedProject(List<(ZipArchiveEntry Entry, string Path)> entries) {
            ZipArchiveEntry entry = entries.SingleOrDefault(
                file => string.Equals(file.Path, "Project.xml", StringComparison.OrdinalIgnoreCase)).Entry;
            if (entry == null) {
                throw new InvalidDataException("The world archive does not contain Project.xml.");
            }

            using Stream projectStream = entry.Open();
            ValidateProjectFormat(XmlUtils.LoadXmlFromStream(projectStream, null, false));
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
