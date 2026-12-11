using Engine.Audio;
using Engine.Input;
using Engine.Media;
using Engine.Platform;
using Engine.VR;

namespace Engine;

/// <summary>
/// Windows 引擎宿主的显式初始化入口。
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
        WindowsSystemFonts.Register();
        WindowsFileDialogs.Register();
        WindowsFileAssociationBackend.Initialize();
        WindowsNetworkConnectivity.Register();
        StorageBackend.SetBackend(new StorageBackend("Survivalcraft"));
    }
}
