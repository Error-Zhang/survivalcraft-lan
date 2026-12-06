namespace Engine.Platform {
    internal partial class StorageBackend {
        static partial void SelectPlatform(ref StorageBackend backend) => backend = new BrowserStorage();
    }

    internal sealed class BrowserStorage : StorageBackend {
        internal override void Initialize() => BrowserFileSystem.Initialize();

        internal override string GetAppDirectory(bool failIfApp) => "/";

        internal override StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
            StorageLocation location = base.ResolvePath(path, writeAccess, failIfApp);
            BrowserFileSystem.EnsurePathLinked(location.Path);
            return location;
        }
    }
}
