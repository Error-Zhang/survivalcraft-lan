using System.Buffers;
using System.IO.Compression;
using System.IO.Hashing;
using Engine;
using XmlUtilities;

namespace Game;

public static partial class WorldsManager {
    const string ArchiveStagingPrefix = ".scdev-world-archive-";
    const string ArchivePublishingMarker = ".scdev-world-publishing";
    static readonly Lock s_worldArchiveLock = new();

    public static string ImportWorld(Stream sourceStream) => ImportWorld(sourceStream, WorldsDirectoryName);

    internal static string ImportWorld(Stream sourceStream, string worldsDirectory, bool? supportsDirectoryMove = null) {
        if (MarketplaceManager.IsTrialMode) {
            throw new InvalidOperationException("Cannot import worlds in trial mode.");
        }
        using ZipArchive archive = new(sourceStream, ZipArchiveMode.Read, leaveOpen: true);
        List<(ZipArchiveEntry Entry, string Path)> entries = ReadWorldArchiveEntries(archive);
        string staged = Storage.CombinePaths(worldsDirectory, ArchiveStagingPrefix + Guid.NewGuid().ToString("N"));
        string destination;
        try {
            Storage.CreateDirectory(staged);
            PrepareWorldFromArchive(staged, entries, preserveSnapshots: false);
            lock (s_worldArchiveLock) {
                destination = GetUnusedWorldDirectoryName(worldsDirectory);
                if (supportsDirectoryMove ?? Storage.SupportsDirectoryMove) {
                    Storage.MoveDirectory(staged, destination);
                }
                else {
                    PublishNewWorldByCopy(staged, destination);
                }
            }
        }
        finally {
            CleanupArchiveStaging(staged);
        }
        ImportEmbeddedWorldContent(entries);
        return destination;
    }

    public static void ExportWorld(string directoryName, Stream targetStream) {
        GameManager.WaitForProjectSave(directoryName);
        lock (s_worldArchiveLock) {
            PackWorld(directoryName, targetStream, null, true);
        }
    }

    public static bool SnapshotExists(string directoryName, string snapshotName) =>
        Storage.FileExists(MakeSnapshotFilename(directoryName, snapshotName));

    public static void TakeWorldSnapshot(string directoryName, string snapshotName) {
        GameManager.WaitForProjectSave(directoryName);
        lock (s_worldArchiveLock) {
            WriteWorldSnapshot(directoryName, snapshotName);
        }
    }

    static void WriteWorldSnapshot(string directoryName, string snapshotName) {
        string snapshotPath = MakeSnapshotFilename(directoryName, snapshotName);
        string staged = MakeSnapshotFilename(directoryName, ArchiveStagingPrefix + Guid.NewGuid().ToString("N"));
        try {
            using (Stream targetStream = Storage.OpenFile(staged, OpenFileMode.Create)) {
                PackWorld(directoryName, targetStream, static path => !IsSnapshotPath(path), false);
            }
            Storage.MoveFile(staged, snapshotPath);
        }
        finally {
            if (!Storage.TryDeleteFile(staged)) {
                Log.Warning($"无法删除暂存快照 {staged}。");
            }
        }
    }

    public static void RestoreWorldFromSnapshot(string directoryName, string snapshotName) =>
        RestoreWorldFromSnapshot(directoryName, snapshotName, Storage.SupportsDirectoryMove);

    internal static void RestoreWorldFromSnapshot(string directoryName, string snapshotName, bool supportsDirectoryMove) {
        GameManager.WaitForProjectSave(directoryName);
        lock (s_worldArchiveLock) {
            string marker = Storage.CombinePaths(directoryName, ArchivePublishingMarker);
            if (Storage.FileExists(marker)) {
                throw new InvalidOperationException($"世界目录尚未发布，恢复位置记录在 {marker}。");
            }
            string snapshotPath = MakeSnapshotFilename(directoryName, snapshotName);
            if (!Storage.FileExists(snapshotPath)) {
                return;
            }
            string resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Storage.ProcessPath(directoryName, true, true)));
            directoryName = directoryName.TrimEnd('/', '\\');
            string parent = Storage.GetDirectoryName(directoryName);
            if (parent.Length == 0 && directoryName.Length > 0 && directoryName[0] is '/' or '\\') {
                parent = "/";
            }
            string transactionName = RestoreStagingPrefix + Guid.NewGuid().ToString("N");
            string transaction = Storage.CombinePaths(parent, transactionName);
            string resolvedTransaction = Path.GetFullPath(Storage.ProcessPath(transaction, true, true));
            if (!string.Equals(Path.GetDirectoryName(resolved), Path.GetDirectoryName(resolvedTransaction), StringComparison.Ordinal)) {
                throw new InvalidOperationException("快照恢复的暂存目录必须与世界目录同级。");
            }
            string prepared = Storage.CombinePaths(transaction, "prepared");
            string original = Storage.CombinePaths(transaction, "original");
            bool preserveBackup = false;
            try {
                Storage.CreateDirectory(prepared);
                WriteWorldRestoreRecord(transaction, Path.GetFileName(resolved), supportsDirectoryMove);
                using (Stream sourceStream = Storage.OpenFile(snapshotPath, OpenFileMode.Read))
                using (ZipArchive archive = new(sourceStream, ZipArchiveMode.Read, leaveOpen: true)) {
                    PrepareWorldFromArchive(prepared, ReadWorldArchiveEntries(archive), preserveSnapshots: true);
                }
                CopyWorldSnapshots(directoryName, prepared);
                if (supportsDirectoryMove) {
                    ReplaceWorldByMove(prepared, directoryName, original, ref preserveBackup);
                }
                else {
                    ReplaceWorldByCopy(prepared, directoryName, original, transactionName, ref preserveBackup);
                }
            }
            finally {
                if (!preserveBackup) {
                    CleanupArchiveStaging(transaction);
                }
            }
        }
    }

    public static void DeleteWorldSnapshot(string directoryName, string snapshotName) {
        lock (s_worldArchiveLock) {
            Storage.DeleteFileIfExists(MakeSnapshotFilename(directoryName, snapshotName));
        }
    }

    static void ReplaceWorldByMove(string prepared, string destination, string original, ref bool preserveBackup) {
        // 两次移动都在原世界的父目录下进行，公开原路径前先保留完整旧世界。
        Storage.MoveDirectory(destination, original);
        try {
            Storage.MoveDirectory(prepared, destination);
        }
        catch (Exception publishError) {
            try {
                Storage.MoveDirectory(original, destination);
            }
            catch (Exception rollbackError) {
                preserveBackup = true;
                throw CreateWorldRollbackError(destination, original, publishError, rollbackError);
            }
            throw;
        }
    }

    static void PublishNewWorldByCopy(string prepared, string destination) {
        Storage.CreateDirectory(destination);
        try {
            string marker = MarkWorldPublishing(destination, prepared);
            CopyWorldDirectory(prepared, destination);
            Storage.DeleteFile(marker);
        }
        catch {
            CleanupArchiveStaging(destination);
            throw;
        }
    }

    static void ReplaceWorldByCopy(string prepared, string destination, string original, string transactionName, ref bool preserveBackup) {
        // 不支持目录重命名的存储先复制完整旧世界，并隐藏正在逐文件替换的目录。
        CopyWorldDirectory(destination, original);
        string marker = MarkWorldPublishing(destination, transactionName);
        try {
            ReplaceMarkedWorldContents(prepared, destination, marker);
        }
        catch (Exception publishError) {
            try {
                ReplaceMarkedWorldContents(original, destination, marker);
            }
            catch (Exception rollbackError) {
                preserveBackup = true;
                throw CreateWorldRollbackError(destination, original, publishError, rollbackError);
            }
            throw;
        }
    }

    static string MarkWorldPublishing(string world, string recoveryPath) {
        string marker = Storage.CombinePaths(world, ArchivePublishingMarker);
        try {
            Storage.WriteAllText(marker, recoveryPath);
        }
        catch {
            if (!Storage.TryDeleteFile(marker)) {
                Log.Warning($"无法删除世界发布标记 {marker}。");
            }
            throw;
        }
        return marker;
    }

    static void ReplaceMarkedWorldContents(string source, string destination, string marker) {
        foreach (string name in Storage.ListDirectoryNames(destination).ToArray()) {
            Storage.DeleteDirectory(Storage.CombinePaths(destination, name), recursive: true);
        }
        foreach (string name in Storage.ListFileNames(destination).ToArray()) {
            string file = Storage.CombinePaths(destination, name);
            if (!string.Equals(file, marker, StringComparison.Ordinal)) {
                Storage.DeleteFile(file);
            }
        }
        CopyWorldDirectory(source, destination);
        Storage.DeleteFile(marker);
    }

    static void CopyWorldDirectory(string source, string destination) {
        Storage.CreateDirectory(destination);
        foreach (string name in Storage.ListDirectoryNames(source)) {
            CopyWorldDirectory(Storage.CombinePaths(source, name), Storage.CombinePaths(destination, name));
        }
        foreach (string name in Storage.ListFileNames(source)) {
            Storage.CopyFile(Storage.CombinePaths(source, name), Storage.CombinePaths(destination, name));
        }
    }

    static IOException CreateWorldRollbackError(string destination, string original, Exception publishError, Exception rollbackError) =>
        new($"无法恢复世界目录 {destination}，原世界保留在 {original}。", new AggregateException(publishError, rollbackError));

    static bool IsSnapshotPath(string path) => string.Equals(Storage.GetExtension(path), ".snapshot", StringComparison.OrdinalIgnoreCase);

    static void CopyWorldSnapshots(string directory, string prepared) {
        string prefix = directory.Replace('\\', '/') + "/";
        foreach (string path in EnumerateWorldFiles(directory)) {
            if (IsSnapshotPath(path)) {
                string destination = Storage.CombinePaths(prepared, path.Replace('\\', '/')[prefix.Length..]);
                Storage.CreateDirectory(Storage.GetDirectoryName(destination));
                Storage.CopyFile(path, destination);
            }
        }
    }

    static void CleanupArchiveStaging(string directory) {
        if (!Storage.TryDeleteDirectory(directory, recursive: true)) {
            Log.Warning($"无法清理世界压缩包暂存目录 {directory}。");
        }
    }

    static IEnumerable<string> EnumerateWorldFiles(string directory) {
        foreach (string name in Storage.ListDirectoryNames(directory)) {
            foreach (string file in EnumerateWorldFiles(Storage.CombinePaths(directory, name))) {
                yield return file;
            }
        }
        foreach (string name in Storage.ListFileNames(directory)) {
            yield return Storage.CombinePaths(directory, name);
        }
    }

    public static void PackWorld(string directoryName, Stream targetStream, Func<string, bool> filter, bool embedExternalContent) {
        if (Storage.FileExists(Storage.CombinePaths(directoryName, ArchivePublishingMarker))) {
            throw new InvalidOperationException($"世界目录 {directoryName} 尚未发布。");
        }
        List<string> files = EnumerateWorldFiles(directoryName).Where(file => filter == null || filter(file)).ToList();
        if (files.Count == 0) {
            throw new InvalidOperationException("Directory does not contain a world.");
        }

        using ZipArchive zipArchive = new(targetStream, ZipArchiveMode.Create, leaveOpen: true);
        string prefix = directoryName.Replace('\\', '/').TrimEnd('/') + "/";
        foreach (string item in files) {
            using Stream source = Storage.OpenFile(item, OpenFileMode.Read);
            string normalized = item.Replace('\\', '/');
            if (!normalized.StartsWith(prefix, StringComparison.Ordinal)) {
                throw new InvalidDataException($"World file is outside {directoryName}.");
            }
            WriteArchiveEntry(zipArchive, normalized[prefix.Length..], source);
        }
        if (embedExternalContent) {
            WorldInfo worldInfo = GetWorldInfo(directoryName);
            if (!BlocksTexturesManager.IsBuiltIn(worldInfo.WorldSettings.ContentSettings.BlocksTextureName)) {
                try {
                    using Stream source2 = Storage.OpenFile(
                        BlocksTexturesManager.GetFileName(worldInfo.WorldSettings.ContentSettings.BlocksTextureName),
                        OpenFileMode.Read
                    );
                    string filenameInZip = Storage.CombinePaths(
                        "EmbeddedContent",
                        $"{Storage.GetFileNameWithoutExtension(worldInfo.WorldSettings.ContentSettings.BlocksTextureName)}.scbtex"
                    );
                    WriteArchiveEntry(zipArchive, filenameInZip, source2);
                }
                catch (Exception ex) {
                    Log.Warning($"Failed to embed blocks texture \"{worldInfo.WorldSettings.ContentSettings.BlocksTextureName}\". Reason: {ex.Message}");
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
        List<(ZipArchiveEntry Entry, string Path)> entries = ReadWorldArchiveEntries(archive);
        UnpackWorldFiles(directoryName, entries, skipSnapshots: false);
        if (importEmbeddedExternalContent) {
            ImportEmbeddedWorldContent(entries);
        }
    }

    static List<(ZipArchiveEntry Entry, string Path)> ReadWorldArchiveEntries(ZipArchive archive) {
        List<(ZipArchiveEntry Entry, string Path)> files = new(archive.Entries.Count);
        foreach (ZipArchiveEntry entry in archive.Entries) {
            string path = entry.FullName.Replace('\\', '/');
            bool isDirectory = path.EndsWith('/') && entry.Length == 0;
            string relativePath = isDirectory ? path[..^1] : path;
            if (relativePath.Contains(':') || relativePath.Contains('\0')
                || string.Equals(relativePath, ArchivePublishingMarker, StringComparison.OrdinalIgnoreCase)
                || relativePath.Split('/').Any(segment => segment.Length == 0 || segment.EndsWith('.') || segment.EndsWith(' '))) {
                throw new InvalidDataException($"Invalid world archive entry \"{path}\".");
            }
            if (!isDirectory) {
                files.Add((entry, relativePath));
            }
        }
        return files;
    }

    static void UnpackWorldFiles(string directoryName, List<(ZipArchiveEntry Entry, string Path)> entries, bool skipSnapshots) {
        if (!Storage.DirectoryExists(directoryName)) {
            throw new InvalidOperationException($"Cannot import world into \"{directoryName}\" because this directory does not exist.");
        }
        Crc32 checksum = new();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
        try {
            foreach ((ZipArchiveEntry entry, string path) in entries) {
                if (IsEmbeddedWorldContent(path) || (skipSnapshots && IsSnapshotPath(path))) {
                    continue;
                }
                string filePath = Storage.CombinePaths(directoryName, path);
                Storage.CreateDirectory(Storage.GetDirectoryName(filePath));
                using Stream destination = Storage.OpenFile(filePath, OpenFileMode.Create);
                CopyCheckedArchiveEntry(entry, destination, buffer, checksum);
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    static void CopyCheckedArchiveEntry(ZipArchiveEntry entry, Stream destination, byte[] buffer, Crc32 checksum) {
        using Stream source = entry.Open();
        checksum.Reset();
        long length = 0;
        int read;
        while ((read = source.Read(buffer)) > 0) {
            ReadOnlySpan<byte> bytes = buffer.AsSpan(0, read);
            checksum.Append(bytes);
            destination.Write(bytes);
            length += read;
        }
        if (length != entry.Length || checksum.GetCurrentHashAsUInt32() != entry.Crc32) {
            throw new InvalidDataException($"世界压缩包文件 {entry.FullName} 的长度或校验和无效。");
        }
    }

    static bool IsEmbeddedWorldContent(string path) => path.StartsWith("EmbeddedContent/", StringComparison.Ordinal);

    static void ImportEmbeddedWorldContent(List<(ZipArchiveEntry Entry, string Path)> entries) {
        foreach ((ZipArchiveEntry entry, string path) in entries) {
            if (!IsEmbeddedWorldContent(path)) {
                continue;
            }
            try {
                using Stream source = entry.Open();
                using MemoryStream content = new();
                source.CopyTo(content);
                content.Position = 0;
                ExternalContentType type = ExternalContentManager.ExtensionToType(Storage.GetExtension(path));
                ExternalContentManager.ImportExternalContentSync(content, type, Storage.GetFileNameWithoutExtension(path));
            }
            catch (Exception ex) {
                Log.Warning($"Failed to import embedded content \"{path}\". Reason: {ex.Message}");
            }
        }
    }

    static void PrepareWorldFromArchive(string directory, List<(ZipArchiveEntry Entry, string Path)> entries, bool preserveSnapshots) {
        if (entries.Count(file => string.Equals(file.Path, "Project.xml", StringComparison.OrdinalIgnoreCase)) != 1) {
            throw new InvalidDataException("The world archive must contain exactly one Project.xml.");
        }
        UnpackWorldFiles(directory, entries, skipSnapshots: preserveSnapshots);
        using Stream projectStream = Storage.OpenFile(Storage.CombinePaths(directory, "Project.xml"), OpenFileMode.Read);
        ValidateProjectFormat(XmlUtils.LoadXmlFromStream(projectStream, null, false));
    }

    public static string MakeSnapshotFilename(string directoryName, string snapshotName) =>
        Storage.CombinePaths(directoryName, $"{snapshotName}.snapshot");
}
