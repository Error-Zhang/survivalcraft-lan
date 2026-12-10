using System.IO.Enumeration;
using System.Text;
using Engine.Platform;

namespace Engine {
    public static class Storage {
        static StorageBackend Backend => StorageBackend.Current;

        // 内容管理器提供的资源流入口。
        public static Func<string, Stream> LoadContentStreamCallback { get; set; }

        public static void Initialize() {
            PlatformFileDialogs.Initialize();
            Backend.Initialize();
        }

        public static long FreeSpace => Backend.GetFreeSpace();

        public static bool SupportsDirectoryMove => Backend.SupportsDirectoryMove;

        public static bool FileExists(string path) {
            StorageLocation location = Backend.ResolvePath(path, false, false);
            return location.IsAsset ? Backend.AssetFileExists(location.Path) : File.Exists(location.Path);
        }

        public static bool DirectoryExists(string path) {
            StorageLocation location = Backend.ResolvePath(path, false, false);
            return location.IsAsset ? Backend.AssetDirectoryExists(location.Path) : Directory.Exists(location.Path);
        }

        public static long GetFileSize(string path) {
            StorageLocation location = Backend.ResolvePath(path, false, false);
            return location.IsAsset ? Backend.GetAssetSize(location.Path) : new FileInfo(location.Path).Length;
        }

        public static bool TryGetFileSize(string path, out long size) {
            if (!string.IsNullOrWhiteSpace(path)) {
                try {
                    size = GetFileSize(path);
                    return true;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) {
                }
            }
            size = 0;
            return false;
        }

        public static DateTime GetFileLastWriteTime(string path) {
            StorageLocation location = Backend.ResolvePath(path, false, false);
            return location.IsAsset ? Backend.GetAssetLastWriteTime() : File.GetLastWriteTimeUtc(location.Path);
        }

        public static Stream OpenFile(string path, OpenFileMode openFileMode) {
            FileMode mode = openFileMode switch {
                OpenFileMode.Read or OpenFileMode.ReadWrite => FileMode.Open,
                OpenFileMode.Create => FileMode.Create,
                OpenFileMode.CreateOrOpen => FileMode.OpenOrCreate,
                _ => throw new ArgumentOutOfRangeException(nameof(openFileMode))
            };
            bool writeAccess = openFileMode != OpenFileMode.Read;
            StorageLocation location = Backend.ResolvePath(path, writeAccess, false);
            if (location.IsAsset) {
                if (writeAccess) {
                    throw new UnauthorizedAccessException("应用自带资源为只读。");
                }
                return Backend.OpenAsset(location.Path);
            }
            FileAccess access = writeAccess ? FileAccess.ReadWrite : FileAccess.Read;
            return File.Open(location.Path, mode, access, FileShare.Read);
        }

        public static void DeleteFile(string path) {
            File.Delete(ProcessPath(path, true, Backend.UsesAppAssets));
        }

        /// <summary>
        /// 删除已存在的文件：路径为空或文件不存在时不做任何事；文件被占用等真实 IO 错误照常抛出。
        /// </summary>
        public static void DeleteFileIfExists(string path) {
            if (string.IsNullOrWhiteSpace(path) || !FileExists(path)) {
                return;
            }
            DeleteFile(path);
        }

        /// <summary>
        /// 尽力删除文件：任何失败（含真实 IO 错误）返回 false，不抛异常；
        /// 返回 true 表示文件已删除或本就不存在。
        /// </summary>
        public static bool TryDeleteFile(string path) {
            try {
                DeleteFileIfExists(path);
                return true;
            }
            catch {
                return false;
            }
        }

        public static void CopyFile(string sourcePath, string destinationPath) {
            using Stream stream = OpenFile(sourcePath, OpenFileMode.Read);
            using Stream destination = OpenFile(destinationPath, OpenFileMode.Create);
            stream.CopyTo(destination);
        }

        // 同目录直接替换，跨目录先完整拷贝到目标目录再替换。
        public static void MoveFile(string sourcePath, string destinationPath) {
            string source = Path.GetFullPath(ProcessPath(sourcePath, true, Backend.UsesAppAssets));
            string destination = Path.GetFullPath(ProcessPath(destinationPath, true, Backend.UsesAppAssets));
            StringComparison pathComparison = PlatformInfo.IsWindowsFamily
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (string.Equals(source, destination, pathComparison) && File.Exists(source)) {
                return;
            }

            string sourceDirectory = Path.GetDirectoryName(source);
            string destinationDirectory = Path.GetDirectoryName(destination);
            if (string.Equals(sourceDirectory, destinationDirectory, pathComparison)) {
                File.Move(source, destination, overwrite: true);
                return;
            }

            MoveBetweenDirectories(source, sourceDirectory, destination, destinationDirectory);
        }

        public static void MoveFileSafely(string sourcePath, string destinationPath) => MoveFile(sourcePath, destinationPath);

        static void MoveBetweenDirectories(string source, string sourceDirectory, string destination, string destinationDirectory) {
            Guid moveId = Guid.NewGuid();
            string original = Path.Combine(sourceDirectory, $".scdev-move-source-{moveId:N}.tmp");
            string pending = Path.Combine(destinationDirectory, $".scdev-move-target-{moveId:N}.tmp");

            // 固定本次要移动的源文件，避免最后误删其他调用方重新创建的同名文件。
            File.Move(source, original);
            try {
                File.Copy(original, pending);
                File.Move(pending, destination, overwrite: true);
            }
            catch {
                RestoreMoveSource(original, source);
                try {
                    File.Delete(pending);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    Log.Warning($"无法清理临时文件 \"{pending}\"。{exception.Message}");
                }
                throw;
            }

            try {
                File.Delete(original);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                // 目标已替换，保留仍可读取的源文件。
                Log.Warning($"无法删除已移动的源文件 \"{original}\"。{exception.Message}");
                RestoreMoveSource(original, source);
            }
        }

        static void RestoreMoveSource(string original, string source) {
            try {
                File.Move(original, source);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                Log.Warning($"无法还原源文件 \"{source}\"，原文件保留在 \"{original}\"。{exception.Message}");
            }
        }

        /// <summary>
        /// 将流追加到文件末尾。文件不存在时创建文件；不会自动创建父目录。
        /// </summary>
        public static void Append(string path, Stream source) {
            ArgumentNullException.ThrowIfNull(source);
            using Stream destination = OpenFile(path, OpenFileMode.CreateOrOpen);
            destination.Seek(0L, SeekOrigin.End);
            source.CopyTo(destination);
        }

        /// <summary>
        /// 将字节追加到文件末尾。文件不存在时创建文件；不会自动创建父目录。
        /// </summary>
        public static void Append(string path, byte[] bytes) {
            ArgumentNullException.ThrowIfNull(bytes);
            using MemoryStream source = new(bytes, writable: false);
            Append(path, source);
        }

        public static void CreateDirectory(string path) {
            Directory.CreateDirectory(ProcessPath(path, true, Backend.UsesAppAssets));
        }

        public static void DeleteDirectory(string path) {
            Directory.Delete(ProcessPath(path, true, Backend.UsesAppAssets));
        }

        public static void DeleteDirectory(string path, bool recursive) {
            Directory.Delete(ProcessPath(path, true, Backend.UsesAppAssets), recursive);
        }

        /// <summary>
        /// 删除已存在的目录：路径为空或目录不存在时不做任何事；目录被占用等真实 IO 错误照常抛出。
        /// </summary>
        public static void DeleteDirectoryIfExists(string path, bool recursive) {
            if (string.IsNullOrWhiteSpace(path) || !DirectoryExists(path)) {
                return;
            }
            DeleteDirectory(path, recursive);
        }

        /// <summary>
        /// 尽力删除目录：任何失败（含真实 IO 错误）返回 false，不抛异常；
        /// 返回 true 表示目录已删除或本就不存在。
        /// </summary>
        public static bool TryDeleteDirectory(string path, bool recursive) {
            try {
                DeleteDirectoryIfExists(path, recursive);
                return true;
            }
            catch {
                return false;
            }
        }

        public static IEnumerable<string> ListFileNames(string path) {
            StorageLocation location = Backend.ResolvePath(path, false, false);
            return location.IsAsset
                ? Backend.ListAssetNames(location.Path, files: true)
                : Directory.EnumerateFiles(location.Path).Select(Path.GetFileName);
        }

        public static IEnumerable<string> ListDirectoryNames(string path) {
            StorageLocation location = Backend.ResolvePath(path, false, false);
            return location.IsAsset
                ? Backend.ListAssetNames(location.Path, files: false)
                : Directory.EnumerateDirectories(location.Path).Select(Path.GetFileName).Where(Backend.IncludeDirectory);
        }

        public static IEnumerable<(long Size, DateTime LastWriteTimeUtc)> EnumerateFileTreeMetadata(string path) {
            StorageBackend backend = Backend;
            StorageLocation location = backend.ResolvePath(path, false, false);
            if (location.IsAsset) {
                return EnumerateAssetTreeMetadata(path);
            }

            EnumerationOptions options = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
            // 在文件枚举时直接读元数据，避免为每个结果解析路径和重复查询属性。
            return new FileSystemEnumerable<(long Size, DateTime LastWriteTimeUtc)>(location.Path,
                static (ref FileSystemEntry entry) => (entry.Length, entry.LastWriteTimeUtc.UtcDateTime), options) {
                ShouldIncludePredicate = static (ref FileSystemEntry entry) => !entry.IsDirectory,
                ShouldRecursePredicate = (ref FileSystemEntry entry) => backend.IncludeDirectory(entry.FileName.ToString())
            };
        }

        static IEnumerable<(long Size, DateTime LastWriteTimeUtc)> EnumerateAssetTreeMetadata(string path) {
            foreach (string subdirectory in ListDirectoryNames(path)) {
                foreach (var metadata in EnumerateAssetTreeMetadata(CombinePaths(path, subdirectory))) {
                    yield return metadata;
                }
            }
            foreach (string name in ListFileNames(path)) {
                string file = CombinePaths(path, name);
                TryGetFileSize(file, out long size);
                yield return (size, GetFileLastWriteTime(file));
            }
        }

        public static string ReadAllText(string path) => ReadAllText(path, Encoding.UTF8);

        public static string ReadAllText(string path, Encoding encoding) {
            using StreamReader streamReader = new(OpenFile(path, OpenFileMode.Read), encoding);
            return streamReader.ReadToEnd();
        }

        public static void WriteAllText(string path, string text) {
            WriteAllText(path, text, Encoding.UTF8);
        }

        public static void WriteAllText(string path, string text, Encoding encoding) {
            using StreamWriter streamWriter = new(OpenFile(path, OpenFileMode.Create), encoding);
            streamWriter.Write(text);
        }

        public static byte[] ReadAllBytes(string path) {
            using BinaryReader binaryReader = new(OpenFile(path, OpenFileMode.Read));
            return binaryReader.ReadBytes((int)binaryReader.BaseStream.Length);
        }

        public static void WriteAllBytes(string path, byte[] bytes) {
            using BinaryWriter binaryWriter = new(OpenFile(path, OpenFileMode.Create));
            binaryWriter.Write(bytes);
        }

        public static string GetSystemPath(string path) => ProcessPath(path, false, Backend.UsesAppAssets);

        public static string GetExtension(string path) {
            if (string.IsNullOrEmpty(path)) {
                return string.Empty;
            }
            int lastIndexOfPoint = path.LastIndexOf('.');
            int lastIndexOfSlash = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return lastIndexOfPoint >= 0 && (lastIndexOfSlash == -1 || lastIndexOfSlash < lastIndexOfPoint)
                ? path.Substring(lastIndexOfPoint)
                : string.Empty;
        }

        public static string GetFileName(string path) => FileSystemPath.GetFileName(path);

        public static string GetFileNameWithoutExtension(string path) {
            if (string.IsNullOrEmpty(path)) {
                return string.Empty;
            }
            string fileName = GetFileName(path);
            int num = fileName.LastIndexOf('.');
            return num >= 0 ? fileName.Substring(0, num) : fileName;
        }

        /// <summary>
        /// .NET BCL 语义的扩展名获取（System.IO.Path.GetExtension 同规则）：
        /// 点文件（名字本身即 ".xxx"，如 ".gitignore"）判无扩展名返回空串。
        /// GetExtension 是手写简化实现，会把点文件整体当扩展名，两者不可混用。
        /// 输入允许完整路径，内部先取文件名末段。
        /// </summary>
        public static string GetExtensionBCL(string path) {
            string fileName = GetFileName(path ?? string.Empty);
            string extension = GetExtension(fileName);
            return string.Equals(fileName, extension, StringComparison.Ordinal)
                ? string.Empty
                : extension;
        }

        /// <summary>
        /// .NET BCL 语义的取文件名去扩展名（System.IO.Path.GetFileNameWithoutExtension
        /// 同规则）：点文件保留全名。GetFileNameWithoutExtension 的手写简化实现会把
        /// 点文件名清成空串。与 GetExtensionBCL 配对使用。
        /// </summary>
        public static string GetFileNameWithoutExtensionBCL(string path) {
            string fileName = GetFileName(path ?? string.Empty);
            string extension = GetExtensionBCL(fileName);
            return string.IsNullOrEmpty(extension)
                ? fileName
                : fileName[..^extension.Length];
        }

        public static string GetDirectoryName(string path) {
            if (string.IsNullOrEmpty(path)) {
                return string.Empty;
            }
            int num = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return num >= 0 ? path.Substring(0, num).TrimEnd('/', '\\') : string.Empty;
        }

        static string TrimTrailingSeparators(string path) {
            int end = path.Length;
            while (end > 0 && (path[end - 1] == '/' || path[end - 1] == '\\')) {
                end--;
            }
            return path.Substring(0, end);
        }

        public static string CombinePaths(params string[] paths) {
            ArgumentNullException.ThrowIfNull(paths);
            StringBuilder stringBuilder = new();
            for (int i = 0; i < paths.Length; i++) {
                string path = paths[i] ?? throw new ArgumentException("paths");
                string trimmed = TrimTrailingSeparators(path);
                if (trimmed.Length == 0) {
                    // 段为空:跳过;段原非空(全为分隔符)且输出为空时视为根
                    if (path.Length > 0 && stringBuilder.Length == 0) {
                        stringBuilder.Append('/');
                    }
                    continue;
                }
                if (stringBuilder.Length > 0) {
                    if (stringBuilder[^1] != '/') {
                        stringBuilder.Append('/');
                    }
                    trimmed = trimmed.TrimStart('/', '\\');
                }
                stringBuilder.Append(trimmed);
            }
            return stringBuilder.ToString();
        }

        public static string ChangeExtension(string path, string extension) =>
            CombinePaths(GetDirectoryName(path), GetFileNameWithoutExtension(path)) + extension;

        public static string GetAppDirectory(bool failIfApp) => Backend.GetAppDirectory(failIfApp);

        public static string GetDataDirectory(bool writeAccess) => Backend.GetDataDirectory(writeAccess);

        public static string ProcessPath(string path, bool writeAccess, bool failIfApp) =>
            Backend.ResolvePath(path, writeAccess, failIfApp).Path;

        public static string ProcessPath(string path, bool writeAccess, bool failIfApp, out bool isApp) {
            StorageLocation location = Backend.ResolvePath(path, writeAccess, failIfApp);
            isApp = location.IsAsset;
            return location.Path;
        }

        public static void MoveDirectory(string path, string newPath) => Directory.Move(ProcessPath(path, true, false), ProcessPath(newPath, true, false));

        public static void DeleteDirectoryRecursive(string path) => Directory.Delete(ProcessPath(path, true, false));

        public static DirectoryInfo GetDirectoryInfo(string path) => new(ProcessPath(path, true, false));

        public static FileInfo GetFileInfo(string path) => new(ProcessPath(path, true, false));

        static readonly char[] s_invalidFileNameChars = [
            '\\',
            '/',
            ':',
            '*',
            '?',
            '"',
            '<',
            '>',
            '|',
            '\0'
        ];

        public static ReadOnlySpan<char> InvalidFileNameChars => s_invalidFileNameChars;

        public static string SanitizeFileName(string filename, string replacement = "-") {
            StringBuilder sanitized = new();
            foreach (char c in filename) {
                sanitized.Append(InvalidFileNameChars.Contains(c) ? replacement : c);
            }
            return sanitized.ToString();
        }

        private static readonly string[] s_windowsReservedSegmentNames = [
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        ];

        private const int MaxFileNameSegmentLength = 200;

        /// <summary>
        /// 段级文件名清洗：非法字符与引号/分隔符替换为 '_'、剥离结尾的空格与点
        /// （Win32 会静默剥离，先行处理保证记录名与磁盘名一致）、Windows 保留设备名
        /// 加 '_' 前缀、超长截断（不产出孤立代理项，截断后重剥尾点空格）。
        /// 与 <see cref="SanitizeFileName"/> 不同：后者逐字符替换为给定 replacement，
        /// 不处理保留名与长度。空输入返回 fallback。
        /// </summary>
        public static string SanitizeFileNameSegment(string name, string fallback = "resource") {
            string safeName = string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();
            foreach (char c in InvalidFileNameChars) {
                safeName = safeName.Replace(c, '_');
            }
            safeName = safeName.Replace('"', '_').Replace('\\', '_').Replace('/', '_');
            safeName = safeName.TrimEnd(' ', '.');
            if (string.IsNullOrWhiteSpace(safeName)) {
                safeName = fallback;
            }
            if (IsWindowsReservedFileName(safeName)) {
                safeName = "_" + safeName;
            }
            if (safeName.Length > MaxFileNameSegmentLength) {
                safeName = safeName[..MaxFileNameSegmentLength];
                if (safeName.Length > 0 && char.IsHighSurrogate(safeName[^1])) {
                    safeName = safeName[..^1];
                }
                safeName = safeName.TrimEnd(' ', '.');
                if (string.IsNullOrWhiteSpace(safeName)) {
                    safeName = fallback;
                }
            }
            return safeName;
        }

        /// <summary>
        /// Windows 保留设备名判定（CON/PRN/AUX/NUL/COM1-9/LPT1-9）：
        /// 按第一个点号前的茎名判断，与 Win32 行为一致。
        /// </summary>
        private static bool IsWindowsReservedFileName(string name) {
            string stem = (name ?? string.Empty).Split('.')[0];
            foreach (string reserved in s_windowsReservedSegmentNames) {
                if (string.Equals(stem, reserved, StringComparison.OrdinalIgnoreCase)) {
                    return true;
                }
            }
            return false;
        }

        /*
         * <Summary>
         *  使用外部应用打开文件
         * </Summary>
         * <Param name="path">文件路径</Param>
         * <Param name="chooserTitle">（仅安卓）应用选择器标题，留空时使用文件名</Param>
         * <Param name="mimeType">（仅安卓）MIME 类型，留空时自动根据文件后缀推断</Param>
         */
        public static void OpenFileWithExternalApplication(string path, string chooserTitle = null, string mimeType = null) {
            if (!FileExists(path)) {
                throw new FileNotFoundException($"Open {path} failed, because it is not exists.");
            }
            PlatformFileDialogs.OpenExternal(ProcessPath(path, false, false), chooserTitle, mimeType);
        }

        /*
         * <Summary>
         *  分享文件，当前版本仅支持安卓、浏览器，浏览器上的形式为下载
         * </Summary>
         * <Param name="path">文件路径</Param>
         * <Param name="chooserTitle">（浏览器无效）应用选择器标题，留空时使用文件名</Param>
         * <Param name="mimeType">MIME 类型，留空时自动根据文件后缀推断</Param>
         */
        public static async Task ShareFile(string path, string chooserTitle = null, string mimeType = null) {
            if (!FileExists(path)) {
                throw new FileNotFoundException($"Share {path} failed, because it is not exists.");
            }
            await PlatformFileDialogs.ShareFileAsync(path, chooserTitle, mimeType);
        }

        /*
         * <Summary>
         *   使用系统文件选择器选择并打开文件
         * </Summary>
         * <Param name="title">文件选择器的标题</Param>
         * <Param name="filters">（安卓无效）过滤器列表。键为名称，例如“图片”；值为通配符列表，例如["*.png", "*.jpg"]</Param>
         * <Param name="defaultPath">（安卓无效）默认路径。其中浏览器只支持"desktop"、"documents"、"downloads"、"music"、"pictures" 或 "videos"</Param>
         * <Param name="mode">（安卓、浏览器只读）文件打开模式</Param>
         */
        public static Task<(Stream, string)> ChooseFile(string title = null,
            KeyValuePair<string, string[]>[] filters = null,
            string defaultPath = null,
            OpenFileMode mode = OpenFileMode.Read) =>
            PlatformFileDialogs.ChooseFileAsync(title, filters, defaultPath, mode);

    }
}
