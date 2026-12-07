using System.Runtime.CompilerServices;

namespace Engine.Platform {
    internal sealed class BrowserStorage : StorageBackend {
#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => SetBackend(new BrowserStorage());
#pragma warning restore CA2255

        protected override void Initialize() => BrowserFileSystem.Initialize();

        protected override string GetAppDirectory(bool failIfApp) => "/";

        protected override StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
            StorageLocation location = base.ResolvePath(path, writeAccess, failIfApp);
            BrowserFileSystem.EnsurePathLinked(location.Path);
            return location;
        }
    }
}
