using Foundation;

namespace Engine.Platform {
    internal partial class StorageBackend {
        static partial void SelectPlatform(ref StorageBackend backend) => backend = new IOSStorage();
    }

    internal sealed class IOSStorage : StorageBackend {
        internal override string GetDataDirectory(bool writeAccess) =>
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        internal override StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
            path = NormalizeSeparators(path);
            int prefixLength;
            if (path.StartsWith("app:", StringComparison.Ordinal)) {
                prefixLength = 4;
            }
            else if (path.StartsWith("data:", StringComparison.Ordinal)) {
                prefixLength = 5;
            }
            else {
                throw new InvalidOperationException($"无法解析路径 {path}。");
            }
            return new StorageLocation(Path.Combine(GetDataDirectory(writeAccess), PathSuffix(path, prefixLength)));
        }

        internal override long GetFreeSpace() {
            try {
                string[] paths = NSSearchPath.GetDirectories(NSSearchPathDirectory.DocumentDirectory, NSSearchPathDomain.User, true);
                return (long)NSFileManager.DefaultManager.GetFileSystemAttributes(paths[0]).FreeSize;
            }
            catch (Exception) {
                return long.MaxValue;
            }
        }
    }
}
