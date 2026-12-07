using Engine;

namespace Game;

public static partial class WorldsManager {
    const string RestoreStagingPrefix = ".scdev-world-restore-";
    const string RestoreRecordFile = "world-restore";
    const int MaximumRestoreRecordBytes = 1024;

    readonly record struct InterruptedWorldRestore(string Transaction, string WorldName, bool MovesDirectory);

    static bool IsWorldArchiveStagingName(string name) => name.StartsWith(ArchiveStagingPrefix, StringComparison.OrdinalIgnoreCase)
        || name.StartsWith(RestoreStagingPrefix, StringComparison.OrdinalIgnoreCase);

    static bool IsRestoreStagingName(string name) => name.StartsWith(RestoreStagingPrefix, StringComparison.Ordinal)
        && Guid.TryParseExact(name.AsSpan(RestoreStagingPrefix.Length), "N", out _);

    static bool IsWorldDirectoryName(string name) => name.Length > 0 && !IsWorldArchiveStagingName(name)
        && !name.EndsWith('.') && !name.EndsWith(' ') && name.IndexOfAny(Storage.InvalidFileNameChars) < 0
        && !name.Any(char.IsControl);

    static void WriteWorldRestoreRecord(string transaction, string worldName, bool movesDirectory) {
        if (!IsWorldDirectoryName(worldName)) {
            throw new InvalidOperationException($"不能记录世界目录名 {worldName}。");
        }
        string operation = movesDirectory ? "move" : "copy";
        Storage.WriteAllText(Storage.CombinePaths(transaction, RestoreRecordFile), $"{operation}\n{worldName}");
    }

    internal static void RecoverInterruptedWorldRestores(string worldsDirectory, bool supportsDirectoryMove) {
        lock (s_worldArchiveLock) {
            try {
                List<InterruptedWorldRestore> candidates = [];
                foreach (string name in Storage.ListDirectoryNames(worldsDirectory)) {
                    if (IsRestoreStagingName(name) && TryReadInterruptedWorldRestore(worldsDirectory, name, out InterruptedWorldRestore restore)) {
                        candidates.Add(restore);
                    }
                }

                foreach (IGrouping<string, InterruptedWorldRestore> group in candidates.GroupBy(static restore => restore.WorldName,
                             StringComparer.OrdinalIgnoreCase)) {
                    bool uniqueCandidate = group.Count() == 1;
                    foreach (InterruptedWorldRestore restore in group) {
                        TryRecoverWorldRestore(worldsDirectory, restore, supportsDirectoryMove, uniqueCandidate);
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                Log.Warning($"无法扫描中断的世界恢复操作。{error.Message}");
            }
        }
    }

    static bool TryReadInterruptedWorldRestore(string worldsDirectory, string name, out InterruptedWorldRestore restore) {
        restore = default;
        string transaction = Storage.CombinePaths(worldsDirectory, name);
        string original = Storage.CombinePaths(transaction, "original");
        try {
            if (!IsOrdinaryArchivePath(transaction, directory: true) || !Storage.DirectoryExists(original)
                || !IsOrdinaryArchivePath(original, directory: true)) {
                return false;
            }
            string file = Storage.CombinePaths(transaction, RestoreRecordFile);
            string record = ReadSmallArchiveRecord(file);
            if (record == null) {
                return false;
            }
            int separator = record.IndexOf('\n');
            if (separator < 0 || record[..separator] is not ("move" or "copy")) {
                return false;
            }
            string worldName = record[(separator + 1)..];
            if (!IsWorldDirectoryName(worldName)) {
                return false;
            }
            string project = Storage.CombinePaths(original, "Project.xml");
            if (!Storage.FileExists(project) || !IsOrdinaryArchivePath(project, directory: false)
                || !IsCurrentProject(ReadProjectFile(project))) {
                return false;
            }
            restore = new InterruptedWorldRestore(name, worldName, record.AsSpan(0, separator).SequenceEqual("move"));
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
            Log.Warning($"无法检查中断的世界恢复记录 {transaction}。{error.Message}");
            return false;
        }
    }

    static void TryRecoverWorldRestore(string worldsDirectory, InterruptedWorldRestore restore, bool supportsDirectoryMove, bool uniqueCandidate) {
        string transaction = Storage.CombinePaths(worldsDirectory, restore.Transaction);
        string original = Storage.CombinePaths(transaction, "original");
        string world = Storage.CombinePaths(worldsDirectory, restore.WorldName);
        try {
            if (restore.MovesDirectory) {
                if (!supportsDirectoryMove || !uniqueCandidate || ArchivePathExists(world)) {
                    return;
                }
                // 目标名字没有被其他世界使用时，才能原样移回旧目录。
                Storage.MoveDirectory(original, world);
            }
            else {
                string marker = Storage.CombinePaths(world, ArchivePublishingMarker);
                if (!Storage.DirectoryExists(world) || !IsOrdinaryArchivePath(world, directory: true)
                    || !string.Equals(ReadSmallArchiveRecord(marker), restore.Transaction, StringComparison.Ordinal)
                    || ArchivePathExists(Storage.CombinePaths(original, ArchivePublishingMarker))
                    || !IsOrdinaryArchiveTree(original)) {
                    return;
                }
                // 发布标记和同级恢复记录同时匹配，才能按逐文件方式还原被隐藏的世界。
                ReplaceMarkedWorldContents(original, world, marker);
            }
            CleanupArchiveStaging(transaction);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
            Log.Warning($"无法恢复中断的世界 {world}，旧文件保留在 {original}。{error.Message}");
        }
    }

    static string ReadSmallArchiveRecord(string file) => Storage.FileExists(file) && IsOrdinaryArchivePath(file, directory: false)
        && Storage.TryGetFileSize(file, out long size) && size > 0 && size <= MaximumRestoreRecordBytes ? Storage.ReadAllText(file) : null;

    static bool ArchivePathExists(string path) {
        try {
            File.GetAttributes(Storage.ProcessPath(path, false, true));
            return true;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) {
            return false;
        }
    }

    static bool IsOrdinaryArchivePath(string path, bool directory) {
        FileAttributes attributes = File.GetAttributes(Storage.ProcessPath(path, false, true));
        return (attributes & FileAttributes.ReparsePoint) == 0 && attributes.HasFlag(FileAttributes.Directory) == directory;
    }

    static bool IsOrdinaryArchiveTree(string directory) {
        foreach (string file in Storage.ListFileNames(directory)) {
            if (!IsOrdinaryArchivePath(Storage.CombinePaths(directory, file), directory: false)) {
                return false;
            }
        }
        foreach (string name in Storage.ListDirectoryNames(directory)) {
            string child = Storage.CombinePaths(directory, name);
            if (!IsOrdinaryArchivePath(child, directory: true) || !IsOrdinaryArchiveTree(child)) {
                return false;
            }
        }
        return true;
    }
}
