using System.Runtime.CompilerServices;
using Engine.Platform;

namespace Engine;

static class HostLogging {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Initialize() {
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
#pragma warning restore CA2255
}
