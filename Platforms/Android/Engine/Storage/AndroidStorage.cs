#pragma warning disable CA1416
using System.Buffers;
using Android.Content.Res;
using Android.OS;

namespace Engine.Platform {
    internal sealed class AndroidStorage : StorageBackend {
#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => SetBackend(new AndroidStorage());
#pragma warning restore CA2255

        protected internal override bool UsesAppAssets => true;

        static AssetManager Assets => EngineActivity.m_activity?.ApplicationContext?.Assets;

        protected internal override string GetDataDirectory(bool writeAccess) =>
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);

        protected internal override StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
            path = NormalizeSeparators(path);
            if (path.StartsWith("app:", StringComparison.Ordinal)) {
                if (failIfApp) {
                    throw new InvalidOperationException($"不允许访问应用资源路径 {path}。");
                }
                return new StorageLocation(PathSuffix(path, 4), IsAsset: true);
            }
            if (path.StartsWith("data:", StringComparison.Ordinal)) {
                return new StorageLocation(Path.Combine(GetDataDirectory(writeAccess), PathSuffix(path, 5)));
            }
            if (path.StartsWith("android:", StringComparison.Ordinal)) {
                string root = Android.OS.Environment.ExternalStorageDirectory?.AbsolutePath
                    ?? throw new DirectoryNotFoundException("Android 外部存储不可用。");
                return new StorageLocation(Path.Combine(root, PathSuffix(path, 8)));
            }
            if (path.StartsWith("config:", StringComparison.Ordinal)) {
                return new StorageLocation(Path.Combine(EngineActivity.ConfigPath, PathSuffix(path, 7)));
            }
            throw new InvalidOperationException($"无法解析路径 {path}。");
        }

        protected internal override long GetFreeSpace() {
            try {
                using StatFs stat = new(Android.OS.Environment.DataDirectory?.Path);
                return stat.AvailableBlocksLong * stat.BlockSizeLong;
            }
            catch (Exception) {
                return long.MaxValue;
            }
        }

        protected internal override Stream OpenAsset(string path) => Assets?.Open(path) ?? throw new FileNotFoundException(path);

        protected internal override bool AssetFileExists(string path) =>
            Assets?.List(Storage.GetDirectoryName(path))?.Contains(FileSystemPath.GetFileName(path), StringComparer.Ordinal) ?? false;

        protected internal override bool AssetDirectoryExists(string path) => Assets?.List(path) != null;

        protected internal override long GetAssetSize(string path) {
            using Stream stream = OpenAsset(path);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
            try {
                long size = 0;
                int read;
                while ((read = stream.Read(buffer)) != 0) {
                    size += read;
                }
                return size;
            }
            finally {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        // APK 里的资源使用 APK 文件自身的修改时间。
        protected internal override DateTime GetAssetLastWriteTime() {
            string apkPath = EngineActivity.m_activity?.ApplicationContext?.ApplicationInfo?.SourceDir;
            return string.IsNullOrEmpty(apkPath) ? DateTime.MinValue : File.GetLastWriteTimeUtc(apkPath);
        }

        protected internal override bool IncludeDirectory(string name) => name != ".__override__";

        protected internal override IEnumerable<string> ListAssetNames(string path, bool files) {
            string[] names = Assets?.List(path) ?? [];
            foreach (string name in names) {
                if (IncludeDirectory(name) && IsReadableAsset(Storage.CombinePaths(path, name)) == files) {
                    yield return name;
                }
            }
        }

        bool IsReadableAsset(string path) {
            try {
                using Stream stream = OpenAsset(path);
                return true;
            }
            catch (Exception) {
                return false;
            }
        }
    }
}
