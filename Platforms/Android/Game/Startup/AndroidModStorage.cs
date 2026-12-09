using Engine;
using Game;

namespace SC4Android;

static class AndroidModStorage {
    internal static void Register() {
        // 系统可以直接打开导入 Activity，配置必须早于任意 Activity 启动。
        string externalPath = EngineActivity.BasePath;
        GameModStorage.Configure(externalPath, externalPath, bundledModsPath: "app:/Mods");
    }
}
