namespace Game;

public static class GameModStorage {
    internal sealed record Options(string ExternalPath, string DocPath, string BundledModsPath, bool DiscoverDynamicMods);

    static readonly Lock s_sync = new();
    static Options s_options = new("app:", "app:/doc", null, true);
    static bool s_inUse;

    // 宿主在首次使用 ModsManager 前设置数据路径与动态模组来源。
    public static void Configure(string externalPath, string docPath, string bundledModsPath = null, bool discoverDynamicMods = true) {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(docPath);
        Options options = new(externalPath, docPath, bundledModsPath, discoverDynamicMods);
        lock (s_sync) {
            if (s_inUse && s_options != options) {
                throw new InvalidOperationException("模组存储已开始使用。");
            }
            s_options = options;
        }
    }

    internal static Options TakeSnapshot() {
        lock (s_sync) {
            s_inUse = true;
            return s_options;
        }
    }
}
