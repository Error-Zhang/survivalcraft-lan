using System.Runtime.CompilerServices;
using Engine;
using Engine.Platform;

namespace Game;

static class LinuxProgram {
    static void Main() {
        // 在共享应用入口读取平台服务前，先执行 Linux 宿主的注册。
        RuntimeHelpers.RunModuleConstructor(typeof(SilkWindowHost).Module.ModuleHandle);
        StorageBackend.SetBackend(new StorageBackend("Survivalcraft"));
        Program.EntryPoint();
    }
}
