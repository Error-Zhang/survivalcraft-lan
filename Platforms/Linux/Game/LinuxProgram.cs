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
        PlatformBootstrap.Initialize();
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
