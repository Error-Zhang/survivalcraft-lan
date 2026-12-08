using System.Runtime.CompilerServices;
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
        // 在共享应用入口读取平台服务前，先执行浏览器宿主的注册。
        RuntimeHelpers.RunModuleConstructor(typeof(BrowserInterop).Module.ModuleHandle);
        BrowserWebTransportClient.Register();
        GameModStorage.Configure("app:", "app:/doc", discoverDynamicMods: false);
        LanguageControl.LanguageChanged += BrowserInterop.SetDocumentLang;
        Program.SystemLanguage = BrowserInterop.GetLanguage();
        Program.FirstFramePrepared += BrowserInterop.FirstFramePrepared;
        Program.EntryPoint();
    }
}
