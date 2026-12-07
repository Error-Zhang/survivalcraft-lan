using System.Runtime.CompilerServices;

namespace Engine;

static class HostLogging {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Initialize() {
        Log.AddLogSink(new ConsoleLogSink());
        if (!OperatingSystem.IsBrowser()) {
            Log.AddLogSink(new NetworkLogSink());
        }
        if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS()) {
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
