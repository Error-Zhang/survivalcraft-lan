using System.Runtime.CompilerServices;

using Foundation;

namespace Engine.Platform {
    internal sealed class IOSStorage : StorageBackend {
#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => SetBackend(new IOSStorage());
#pragma warning restore CA2255

        protected internal override string GetDataDirectory(bool writeAccess) =>
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        protected internal override StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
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

        protected internal override long GetFreeSpace() {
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
