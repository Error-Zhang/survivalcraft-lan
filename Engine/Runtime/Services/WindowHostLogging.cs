using Engine.Platform;

namespace Engine;

/// <summary>
/// 将引擎错误反馈接入窗口标题的运行时适配器。
/// </summary>
public static class WindowHostLogging {
    static int s_initialized;

    /// <summary>
    /// 注册窗口标题错误反馈。无窗口宿主不应调用此入口。
    /// </summary>
    public static void Initialize() {
        if (Interlocked.Exchange(ref s_initialized, 1) != 0 || PlatformInfo.IsMobile) {
            return;
        }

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
