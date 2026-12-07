using System.Runtime.InteropServices;
using Silk.NET.Windowing;

namespace Engine.Graphics;

public static class WindowsGraphicsContext {
    public static bool UsingAngle { get; internal set; }

    internal static bool CreatedForWindow { get; private set; }

    internal static IGraphicsContext CreateWindow(IView view) {
        IGraphicsContext context = UsingAngle ? CreateAngleContext(view.Native?.Win32?.Hwnd ?? 0) : new SilkGraphicsContext(view);
        CreatedForWindow = true;
        return context;
    }

    static IGraphicsContext CreateAngleContext(nint windowHandle) {
        try {
            // 先按绝对路径加载配套库，避免加载其他运行时提供的同名库。
            if (!NativeLibrary.TryLoad(Path.Combine(AppContext.BaseDirectory, "libGLESv2.dll"), out _)
                || !NativeLibrary.TryLoad(Path.Combine(AppContext.BaseDirectory, "libEGL.dll"), out _)) {
                Log.Error("Failed to load ANGLE libraries (libEGL.dll / libGLESv2.dll) from the game directory");
                ShowAngleFatalError(
                    "Failed to load \"libEGL.dll\" / \"libGLESv2.dll\" from the game directory. The game directory may be incomplete, or your antivirus software may have removed the files."
                    + "\n从游戏目录加载 libEGL.dll / libGLESv2.dll 失败，游戏目录可能不完整，或文件已被杀毒软件删除。"
                    + AngleMarkerHint());
            }
            if (windowHandle == IntPtr.Zero) {
                throw new InvalidOperationException("Failed to get window handle");
            }
            EglGraphicsContext context = EglGraphicsContext.CreateWindow(windowHandle, manualPresentation: true, supportsDebugOutput: true);
            SaveAngleMarker();
            return context;
        }
        catch (Exception ex) {
            // 初始化的上层会记录异常后继续运行，ANGLE 失败时必须退出。
            Log.Error($"Failed to initialize ANGLE: {ex}");
            ShowAngleFatalError(
                "Failed to initialize the ANGLE-based compatible mode. Please try updating your graphics card driver."
                + "\nANGLE 兼容模式初始化失败，请尝试更新显卡驱动。"
                + AngleMarkerHint());
            throw;
        }
    }

    static string AngleMarkerPath => Path.Combine(AppContext.BaseDirectory, "UsingAngle");

    static string AngleMarkerHint() {
        return File.Exists(AngleMarkerPath)
            ? "\nIf the problem persists, delete the \"UsingAngle\" file in the game directory and restart the game.\n如果问题持续，可删除游戏目录下的 UsingAngle 文件后重新启动游戏。"
            : string.Empty;
    }

    static void ShowAngleFatalError(string message) {
        SilkWindowHost.MessageBox(IntPtr.Zero, message, null, 0x10u);
        Environment.Exit(1);
    }

    // 标记文件存在时直接启用 ANGLE，用户可删除它以恢复自动检测。
    internal static void BeginWindowAttempt() {
        CreatedForWindow = false;
        try {
            if (File.Exists(AngleMarkerPath)) {
                UsingAngle = true;
            }
        }
        catch (Exception ex) {
            Log.Error($"Failed to read ANGLE marker file: {ex}");
        }
    }

    static void SaveAngleMarker() {
        try {
            File.WriteAllText(AngleMarkerPath, string.Empty);
        }
        catch (Exception ex) {
            Log.Error($"Failed to write ANGLE marker file: {ex}");
        }
    }
}
