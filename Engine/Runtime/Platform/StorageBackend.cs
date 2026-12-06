using System.Reflection;

namespace Engine.Platform {
    internal readonly record struct StorageLocation(string Path, bool IsAsset = false);

    internal partial class StorageBackend {
        internal static StorageBackend Current { get; } = Select();
        static readonly Assembly s_entryAssembly = Assembly.GetEntryAssembly() ?? typeof(StorageBackend).Assembly;
        readonly Lock m_dataDirectoryLock = new();
        bool m_dataDirectoryCreated;

        static StorageBackend Select() {
            StorageBackend backend = null;
            SelectPlatform(ref backend);
            return backend ?? new StorageBackend();
        }

        static partial void SelectPlatform(ref StorageBackend backend);

        internal virtual bool UsesAppAssets => false;

        internal virtual void Initialize() { }

        internal virtual string GetAppDirectory(bool failIfApp) {
            if (failIfApp) {
                throw new InvalidOperationException("不允许访问应用目录。");
            }
#pragma warning disable IL3000
            string location = s_entryAssembly.Location;
#pragma warning restore IL3000
            return !string.IsNullOrEmpty(location) ? Path.GetDirectoryName(location) : AppContext.BaseDirectory;
        }

        internal virtual string GetDataDirectory(bool writeAccess) {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                s_entryAssembly.GetName().Name);
            if (writeAccess) {
                lock (m_dataDirectoryLock) {
                    if (!m_dataDirectoryCreated) {
                        Directory.CreateDirectory(path);
                        m_dataDirectoryCreated = true;
                    }
                }
            }
            return path;
        }

        internal virtual StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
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

        internal virtual long GetFreeSpace() {
            try {
                string root = Path.GetPathRoot(Path.GetFullPath(ResolvePath("data:", false, false).Path));
                return string.IsNullOrEmpty(root) ? long.MaxValue : new DriveInfo(root).AvailableFreeSpace;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                return long.MaxValue;
            }
        }

        internal virtual bool IncludeDirectory(string name) => true;

        internal virtual Stream OpenAsset(string path) => throw new PlatformNotSupportedException();

        internal virtual bool AssetFileExists(string path) => false;

        internal virtual bool AssetDirectoryExists(string path) => false;

        internal virtual long GetAssetSize(string path) => throw new PlatformNotSupportedException();

        internal virtual DateTime GetAssetLastWriteTime() => DateTime.MinValue;

        internal virtual IEnumerable<string> ListAssetNames(string path, bool files) => [];

        protected static string NormalizeSeparators(string path) {
            ArgumentNullException.ThrowIfNull(path);
            return Path.DirectorySeparatorChar == '/' ? path.Replace('\\', '/') : path.Replace('/', '\\');
        }

        protected static string PathSuffix(string path, int prefixLength) => path[prefixLength..].TrimStart(Path.DirectorySeparatorChar);
    }
}
