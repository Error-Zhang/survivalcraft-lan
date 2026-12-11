using Engine.Audio;
using Engine.Browser;
using Engine.Input;
using Engine.Media;
using Engine.Platform;

namespace Engine;

/// <summary>
/// 浏览器引擎宿主的显式初始化入口。
/// </summary>
public static class PlatformBootstrap {
    static int s_initialized;

    public static void Initialize() {
        if (Interlocked.Exchange(ref s_initialized, 1) != 0) {
            return;
        }

        HostLogging.Initialize();
        WindowHostLogging.Initialize();
        BrowserWindowHost.Register();
        BrowserOpenAlDevice.Register();
        BrowserWebBrowser.Register();
        BrowserMouse.Register();
        BrowserSoftwareKeyboard.Register();
        BrowserSystemFonts.Register();
        BrowserStorage.Register();
        BrowserFileDialogs.Register();
    }
}
