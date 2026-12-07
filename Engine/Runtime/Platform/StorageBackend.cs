using System.Reflection;

namespace Engine.Platform {
    public readonly record struct StorageLocation(string Path, bool IsAsset = false);

    public class StorageBackend {
        static readonly Lock s_selectionLock = new();
        static readonly Assembly s_entryAssembly = Assembly.GetEntryAssembly() ?? typeof(StorageBackend).Assembly;
        static readonly string s_defaultDataDirectoryName = s_entryAssembly.GetName().Name;
        static StorageBackend s_configuredBackend;
        static bool s_backendSelected;

        readonly Lock m_dataDirectoryLock = new();
        readonly string m_dataDirectoryName = s_defaultDataDirectoryName;
        string m_dataDirectoryPath;
        bool m_dataDirectoryCreated;

        public StorageBackend() { }

        // 宿主可以为应用的数据目录指定独立于可执行程序集的名称。
        public StorageBackend(string dataDirectoryName) {
            ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectoryName);
            if (dataDirectoryName is "." or ".." || dataDirectoryName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
                throw new ArgumentException("数据目录名称必须是单个目录名。", nameof(dataDirectoryName));
            }
            m_dataDirectoryName = dataDirectoryName;
        }

        internal static StorageBackend Current => Selection.Backend;

        // 首次文件访问后固定后端，避免读写过程切换到不同的存储位置。
        public static void SetBackend(StorageBackend backend) {
            ArgumentNullException.ThrowIfNull(backend);
            lock (s_selectionLock) {
                if (s_backendSelected) {
                    throw new InvalidOperationException("存储开始使用后无法更换平台后端。");
                }
                s_configuredBackend = backend;
            }
        }

        static class Selection {
            internal static readonly StorageBackend Backend;

            static Selection() {
                lock (s_selectionLock) {
                    Backend = s_configuredBackend ?? new StorageBackend();
                    s_backendSelected = true;
                }
            }
        }

        protected internal virtual bool UsesAppAssets => false;

        protected internal virtual bool SupportsDirectoryMove => true;

        protected internal virtual void Initialize() { }

        protected internal virtual string GetAppDirectory(bool failIfApp) {
            if (failIfApp) {
                throw new InvalidOperationException("不允许访问应用目录。");
            }
#pragma warning disable IL3000
            string location = s_entryAssembly.Location;
#pragma warning restore IL3000
            return !string.IsNullOrEmpty(location) ? Path.GetDirectoryName(location) : AppContext.BaseDirectory;
        }

        protected internal virtual string GetDataDirectory(bool writeAccess) {
            string path = Volatile.Read(ref m_dataDirectoryPath);
            if (path == null) {
                lock (m_dataDirectoryLock) {
                    path = m_dataDirectoryPath ??= Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), m_dataDirectoryName);
                }
            }
            if (writeAccess && !Volatile.Read(ref m_dataDirectoryCreated)) {
                lock (m_dataDirectoryLock) {
                    if (!m_dataDirectoryCreated) {
                        Directory.CreateDirectory(path);
                        Volatile.Write(ref m_dataDirectoryCreated, true);
                    }
                }
            }
            return path;
        }

        protected internal virtual StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
            path = NormalizeSeparators(path);
            if (path.StartsWith("app:", StringComparison.Ordinal)) {
                path = Path.Combine(GetAppDirectory(failIfApp), PathSuffix(path, 4));
            }
            else if (path.StartsWith("data:", StringComparison.Ordinal)) {
                path = Path.Combine(GetDataDirectory(writeAccess), PathSuffix(path, 5));
            }
            else if (path.StartsWith("system:", StringComparison.Ordinal)) {
                path = path[7..];
            }
            return new StorageLocation(path);
        }

        protected internal virtual long GetFreeSpace() {
            try {
                string root = Path.GetPathRoot(Path.GetFullPath(ResolvePath("data:", false, false).Path));
                return string.IsNullOrEmpty(root) ? long.MaxValue : new DriveInfo(root).AvailableFreeSpace;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                return long.MaxValue;
            }
        }

        protected internal virtual bool IncludeDirectory(string name) => true;

        protected internal virtual Stream OpenAsset(string path) => throw new PlatformNotSupportedException();

        protected internal virtual bool AssetFileExists(string path) => false;

        protected internal virtual bool AssetDirectoryExists(string path) => false;

        protected internal virtual long GetAssetSize(string path) => throw new PlatformNotSupportedException();

        protected internal virtual DateTime GetAssetLastWriteTime() => DateTime.MinValue;

        protected internal virtual IEnumerable<string> ListAssetNames(string path, bool files) => [];

        protected static string NormalizeSeparators(string path) {
            ArgumentNullException.ThrowIfNull(path);
            return Path.DirectorySeparatorChar == '/' ? path.Replace('\\', '/') : path.Replace('/', '\\');
        }

        protected static string PathSuffix(string path, int prefixLength) => path[prefixLength..].TrimStart(Path.DirectorySeparatorChar);
    }
}
