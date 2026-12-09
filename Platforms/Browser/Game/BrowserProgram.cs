using System.Runtime.Versioning;
using Engine.Audio.Codecs;
using Engine.Media;
using Engine.Browser;

[assembly: SupportedOSPlatform("browser")]

namespace Game;

static class BrowserProgram {
    static void Main() {
        AudioCodecs.RegisterBuiltIn();
        GltfModelFormatRegistration.Register();
        PlatformBootstrap.Initialize();
        BrowserContentArchive.Register();
        BrowserWebTransportClient.Register();
        GameModStorage.Configure("app:", "app:/doc", discoverDynamicMods: false);
        LanguageControl.LanguageChanged += BrowserInterop.SetDocumentLang;
        Program.SystemLanguage = BrowserInterop.GetLanguage();
        Program.FirstFramePrepared += BrowserInterop.FirstFramePrepared;
        Program.EntryPoint();
    }
}
