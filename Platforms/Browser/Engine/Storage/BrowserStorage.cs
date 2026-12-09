
namespace Engine.Platform {
    internal sealed class BrowserStorage : StorageBackend {
        internal static void Register() => SetBackend(new BrowserStorage());

        protected override void Initialize() => BrowserFileSystem.Initialize();

        // OPFS 允许移动文件，但不支持目录重命名。
        protected override bool SupportsDirectoryMove => false;

        protected override string GetAppDirectory(bool failIfApp) => "/";

        protected override StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
            StorageLocation location = base.ResolvePath(path, writeAccess, failIfApp);
            BrowserFileSystem.EnsurePathLinked(location.Path);
            return location;
        }
    }
}
