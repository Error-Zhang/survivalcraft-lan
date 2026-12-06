using System.Runtime.CompilerServices;

namespace Engine;

static class HostLogging {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Initialize() {
        Log.AddLogSink(new ConsoleLogSink());
#if !BROWSER
        Log.AddLogSink(new NetworkLogSink());
#endif
#if !MOBILE
        Log.StringErrorHandler = static message => {
            if (Window.IsCreated) {
                Dispatcher.TryDispatch(() => {
                    if (Window.IsCreated) {
                        Window.TitleSuffix = $" #{message}";
                    }
                });
            }
        };
#endif
    }
#pragma warning restore CA2255
}
