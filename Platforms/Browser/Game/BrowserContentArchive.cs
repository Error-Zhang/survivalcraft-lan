using Engine.Browser;

namespace Game;

static class BrowserContentArchive {
    internal static void Register() => BuiltInContent.SetArchiveSource(OpenArchive);

    static Stream OpenArchive() {
        BrowserInterop.SetContentPtr(ContentFileBridge.Initialize());
        while (!ContentFileBridge.GetIsDownloaded()) {
            Thread.Sleep(100);
        }
        return ContentFileBridge.GetStream();
    }
}
