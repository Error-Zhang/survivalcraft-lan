using Engine.Platform;
using Engine.Input;
using Engine.Media;

namespace Engine;

/// <summary>
/// Android 引擎宿主的显式初始化入口。
/// </summary>
public static class PlatformBootstrap {
    static int s_initialized;

    public static void Initialize() {
        if (Interlocked.Exchange(ref s_initialized, 1) != 0) {
            return;
        }

        HostLogging.Initialize();
        WindowHostLogging.Initialize();
        SilkWindowHost.Register();
        SilkOpenAlDevice.Register();
        AndroidWebBrowser.Register();
        AndroidClipboard.Register();
        AndroidSystemFonts.Register();
        AndroidGamePad.Register();
        AndroidKeyboard.Register();
        AndroidSoftwareKeyboard.Register();
        AndroidMouse.Register();
        AndroidTouch.Register();
        AndroidNetworkConnectivity.Register();
        AndroidFileDialogs.Register();
        AndroidStorage.Register();
    }
}
