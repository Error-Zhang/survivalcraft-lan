using Engine.Audio;
using Engine.Input;
using Engine.Media;
using Engine.Platform;

namespace Engine;

/// <summary>
/// Linux 引擎宿主的显式初始化入口。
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
        DesktopClipboard.Register();
        DesktopWebBrowser.Register();
        DesktopGamePad.Register();
        DesktopKeyboard.Register();
        DesktopMouse.Register();
        LinuxSystemFonts.Register();
        LinuxFileDialogs.Register();
        LinuxNetworkConnectivity.Register();
        StorageBackend.SetBackend(new StorageBackend("Survivalcraft"));
    }
}
