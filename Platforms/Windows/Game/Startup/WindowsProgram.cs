using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Engine;
using Engine.Audio.Codecs;
using Engine.Media;
using Engine.Platform;
using Engine.VR;
using Game;
using Survivalcraft.Desktop;

namespace Survivalcraft.Windows;

internal static partial class WindowsProgram {
    [STAThread]
    static int Main(string[] args) {
        AudioCodecs.RegisterBuiltIn();
        GltfModelFormatRegistration.Register();
        RuntimeHelpers.RunModuleConstructor(typeof(SilkWindowHost).Module.ModuleHandle);
        StorageBackend.SetBackend(new StorageBackend("Survivalcraft"));
        if (args is ["--validate-resources", ..]) {
            return ValidateResources(args);
        }
        if (args is [string importPath] && !importPath.StartsWith('-')) {
            ImportExternalContent(importPath);
            return 0;
        }
        if (args is ["--wait", string previousId]) {
            DesktopProcess.WaitForPreviousInstance(previousId);
        }
        else {
            ReadOptions(args);
        }

        using WindowsDebugMultiplayer debugMultiplayer = new();
        Program.DebugMultiplayerHost = debugMultiplayer;
        if (Program.IsDebugMultiplayerHost) {
            Window.Created += debugMultiplayer.HideWindow;
            RunGame();
            return 0;
        }

        string executable = Assembly.GetEntryAssembly()?.Location;
        if (string.IsNullOrEmpty(executable)) {
            executable = Environment.ProcessPath ?? AppContext.BaseDirectory;
        }
        string identity = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(executable)));
        using Mutex instance = new(true, $"Global\\{identity}", out bool ownsInstance);
        if (!ownsInstance) {
            SilkWindowHost.MessageBox(nint.Zero, "游戏已经在运行。请在任务管理器中检查游戏进程。", "Survivalcraft", 0x10u);
            return 0;
        }

        try {
            RunGame();
        }
        finally {
            instance.ReleaseMutex();
        }
        return 0;
    }

    static void RunGame() {
        GameScripts.Runtime = new JintScriptRuntime();
        VrManager.SetBackend(new WindowsOpenXrVrBackend());
        GameLogSink.ReportLogFileFailure = ShowLogConsole;
        Window.ToRestart += DesktopProcess.Restart;
        try {
            Program.EntryPoint();
        }
        finally {
            Window.ToRestart -= DesktopProcess.Restart;
        }
    }

    static int ValidateResources(string[] args) {
        try {
            BuiltInResourceValidation.Validate(Path.Combine(AppContext.BaseDirectory, "Content.zip"), args.Skip(1));
            Console.WriteLine(args.Length == 1 ? "Built-in Content.zip validation passed." : "Block resource validation passed.");
            return 0;
        }
        catch (Exception exception) {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally {
            Dispatcher.Shutdown();
        }
    }

    static void ImportExternalContent(string path) {
        ExternalContentType type = ExternalContentManager.ExtensionToType(Path.GetExtension(path));
        if (!ExternalContentManager.IsEntryTypeDownloadSupported(type) || !File.Exists(path)) {
            return;
        }
        string fileName = Path.GetFileName(path);
        try {
            using FileStream stream = File.OpenRead(path);
            ExternalContentManager.ImportExternalContentSync(stream, type, fileName);
            SilkWindowHost.MessageBox(nint.Zero, $"导入 {fileName} 成功。", "Survivalcraft", 0x40u);
        }
        catch (Exception exception) {
            SilkWindowHost.MessageBox(nint.Zero, $"导入 {fileName} 失败。\n{exception}", "Survivalcraft", 0x10u);
        }
    }

    static void ReadOptions(string[] args) {
        int index = 0;
        while (index < args.Length) {
            string option = args[index++];
            if (!option.StartsWith('-')) {
                continue;
            }
            int valueStart = index;
            while (index < args.Length && !args[index].StartsWith('-')) {
                index++;
            }
            string key = option.TrimStart('-');
            if (key.Length > 0) {
                Program.StartupParameters.TryAdd(key, string.Join(' ', args, valueStart, index - valueStart));
            }
        }
    }

    static void ShowLogConsole(string message) {
        if (AllocConsole() != 0) {
            Window.Closed += CloseLogConsole;
        }
        Console.Error.WriteLine(message);
    }

    static void CloseLogConsole() {
        Window.Closed -= CloseLogConsole;
        FreeConsole();
    }

    [LibraryImport("kernel32.dll")]
    private static partial int AllocConsole();

    [LibraryImport("kernel32.dll")]
    private static partial int FreeConsole();
}
