using Engine.Platform;

namespace Engine;

/// <summary>
/// 初始化不依赖窗口的宿主日志能力。
/// </summary>
public static class HostLogging {
    static int s_initialized;

    /// <summary>
    /// 为当前进程注册控制台和适用的网络日志接收器。初始化入口幂等。
    /// </summary>
    public static void Initialize() {
        if (Interlocked.Exchange(ref s_initialized, 1) != 0) {
            return;
        }

        Log.AddLogSink(new ConsoleLogSink());
        if (!PlatformInfo.IsBrowser) {
            Log.AddLogSink(new NetworkLogSink());
        }
    }
}
