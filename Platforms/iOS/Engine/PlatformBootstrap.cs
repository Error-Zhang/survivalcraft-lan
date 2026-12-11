using Engine.Platform;

namespace Engine;

/// <summary>
/// iOS 引擎宿主的显式初始化入口。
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
        BassFlacDecoder.Register();
        IosWebBrowser.Register();
        IosFileDialogs.Register();
        IOSStorage.Register();
    }
}
