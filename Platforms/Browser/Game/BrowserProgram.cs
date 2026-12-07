using System.Runtime.CompilerServices;
using Engine.Browser;

namespace Game;

static class BrowserProgram {
    static Task Main(string[] args) {
        // 在共享应用入口读取平台服务前，先执行浏览器宿主的注册。
        RuntimeHelpers.RunModuleConstructor(typeof(BrowserInterop).Module.ModuleHandle);
        return Program.Main(args);
    }
}
