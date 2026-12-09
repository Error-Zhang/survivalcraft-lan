using Engine.Platform;

namespace Engine;

public static class HostLogging {
    static int s_initialized;

    public static void Initialize() {
        if (Interlocked.Exchange(ref s_initialized, 1) != 0) {
            return;
        }

        Log.AddLogSink(new ConsoleLogSink());
        if (!PlatformInfo.IsBrowser) {
            Log.AddLogSink(new NetworkLogSink());
        }
        if (!PlatformInfo.IsMobile) {
            Log.StringErrorHandler = static message => {
                if (Window.IsCreated) {
                    Dispatcher.TryDispatch(() => {
                        if (Window.IsCreated) {
                            Window.TitleSuffix = $" #{message}";
                        }
                    });
                }
            };
        }
    }
}
