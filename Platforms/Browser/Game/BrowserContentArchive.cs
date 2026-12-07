using System.Runtime.CompilerServices;
using Engine.Browser;

namespace Game;

static class BrowserContentArchive {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => BuiltInContent.SetArchiveSource(OpenArchive);
#pragma warning restore CA2255

    static Stream OpenArchive() {
        BrowserInterop.SetContentPtr(ContentFileBridge.Initialize());
        while (!ContentFileBridge.GetIsDownloaded()) {
            Thread.Sleep(100);
        }
        return ContentFileBridge.GetStream();
    }
}
