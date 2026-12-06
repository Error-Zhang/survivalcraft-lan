using System.Runtime.CompilerServices;

namespace Engine.Platform {
    internal sealed class BrowserStorage : StorageBackend {
#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => SetBackend(new BrowserStorage());
#pragma warning restore CA2255

        protected internal override void Initialize() => BrowserFileSystem.Initialize();

        protected internal override string GetAppDirectory(bool failIfApp) => "/";

        protected internal override StorageLocation ResolvePath(string path, bool writeAccess, bool failIfApp) {
            StorageLocation location = base.ResolvePath(path, writeAccess, failIfApp);
            BrowserFileSystem.EnsurePathLinked(location.Path);
            return location;
        }
    }
}
