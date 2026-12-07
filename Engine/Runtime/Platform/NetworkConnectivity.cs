namespace Engine.Platform;

public static class NetworkConnectivity {
    static volatile Func<bool> s_probe;

    public static void SetProbe(Func<bool> probe) {
        ArgumentNullException.ThrowIfNull(probe);
        s_probe = probe;
    }

    public static bool IsAvailable() {
        try {
            // 缺少平台状态时允许发出请求，由实际请求判断是否可用。
            return s_probe?.Invoke() ?? true;
        }
        catch (Exception exception) {
            Log.Warning($"Could not check internet connection availability. {exception}");
            return true;
        }
    }
}
