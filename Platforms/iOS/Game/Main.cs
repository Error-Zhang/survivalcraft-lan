using Silk.NET.Windowing.Sdl.iOS;
using SurvivalCraft.IOS;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UIKit;
using Engine.Audio.Codecs;
using Engine.Media;
using Un4seen.Bass;
using Un4seen.Bass.AddOn.Flac;
// This is the main entry point of the application.
// If you want to use a different Application Delegate class from "AppDelegate"
// you can specify it here.
//UIApplication.Main(args, null, typeof(AppDelegate));




unsafe {

    static nint ImportResolver(string libraryName, Assembly assembly, DllImportSearchPath? searchPath) {
        nint libHandle = 0;
        if (libraryName.StartsWith("bass")) {
            NativeLibrary.TryLoad($"./Frameworks/{libraryName}.framework/{libraryName}", assembly, DllImportSearchPath.ApplicationDirectory, out libHandle);
        }
        return libHandle;
    }
    SilkMobile.RunApp(0, null, _ => {
        AudioCodecs.RegisterBuiltIn();
        GltfModelFormatRegistration.Register();
        NativeLibrary.SetDllImportResolver(typeof(BassNet).Assembly, ImportResolver);
        Bass.BASS_Init(-1, 44100, BASSInit.BASS_DEVICE_DEFAULT, IntPtr.Zero);


        int plugin = Bass.BASS_PluginLoad("bassflac");
        if(plugin == 0)
            throw new Exception("BASS_PluginLoad(bassflac) failed: " + Bass.BASS_ErrorGetCode());

        // 先注册 iOS 宿主，游戏入口随后初始化存储和窗口。
        RuntimeHelpers.RunModuleConstructor(typeof(Engine.SilkWindowHost).Module.ModuleHandle);
        Game.BuiltInContent.SetArchiveSource(static () => Game.BuiltInContent.OpenAppArchive(
            static () => typeof(TouchView).Assembly.GetManifestResourceStream("Game.Content.zip")));
        Engine.Window.Created += () => {
            var window = ObjCRuntime.Runtime.GetNSObject<UIWindow>(Engine.SilkWindowHost.UIKitWindowHandle);
            var uiView = window.RootViewController.View;
            uiView.Add(new TouchView(uiView));
        };
        Game.Program.EntryPoint();
    });
}
