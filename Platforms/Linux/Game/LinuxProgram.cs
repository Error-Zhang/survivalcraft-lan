using System.Runtime.CompilerServices;
using Engine;
using Engine.Audio.Codecs;
using Engine.Media;
using Engine.Platform;
using Survivalcraft.Desktop;

namespace Game;

static class LinuxProgram {
    static void Main(string[] args) {
        AudioCodecs.RegisterBuiltIn();
        GltfModelFormatRegistration.Register();
        if (args is ["--wait", string previousId]) {
            DesktopProcess.WaitForPreviousInstance(previousId);
        }
        // 在共享应用入口读取平台服务前，先执行 Linux 宿主的注册。
        RuntimeHelpers.RunModuleConstructor(typeof(SilkWindowHost).Module.ModuleHandle);
        StorageBackend.SetBackend(new StorageBackend("Survivalcraft"));
        GameScripts.Runtime = new JintScriptRuntime();
        Window.ToRestart += DesktopProcess.Restart;
        try {
            Program.EntryPoint();
        }
        finally {
            Window.ToRestart -= DesktopProcess.Restart;
        }
    }
}
