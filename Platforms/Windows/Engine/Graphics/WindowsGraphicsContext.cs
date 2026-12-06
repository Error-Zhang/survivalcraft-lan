using System.Runtime.InteropServices;
using Silk.NET.OpenGLES;
using Silk.NET.Windowing;

namespace Engine.Graphics;

public static partial class GLWrapper {
    private static partial GL CreatePlatformContext() {
        if (!UsingAngle) {
            return GL.GetApi(Window.m_view);
        }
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
            IntPtr windowHandle = Window.Handle;
            if (windowHandle == IntPtr.Zero) {
                throw new InvalidOperationException("Failed to get window handle");
            }
            InitializeEglWindow(windowHandle);
            GL api = GL.GetApi(Egl.GetProcAddress);
            SaveAngleMarker();
            return api;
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

    internal static partial void Present() {
        if (UsingAngle) {
            Egl.SwapBuffers(m_eglDisplay, m_eglSurface);
        }
        else {
            Window.m_view.SwapBuffers();
        }
    }

    internal static void SetWindowsSwapInterval(int interval) {
        if (UsingAngle) {
            Egl.SwapInterval(m_eglDisplay, interval);
        }
        else {
            Window.m_view.GLContext?.SwapInterval(interval);
        }
    }

    static string AngleMarkerPath => Path.Combine(AppContext.BaseDirectory, "UsingAngle");

    static string AngleMarkerHint() {
        return File.Exists(AngleMarkerPath)
            ? "\nIf the problem persists, delete the \"UsingAngle\" file in the game directory and restart the game.\n如果问题持续，可删除游戏目录下的 UsingAngle 文件后重新启动游戏。"
            : string.Empty;
    }

    static void ShowAngleFatalError(string message) {
        Window.MessageBox(IntPtr.Zero, message, null, 0x10u);
        Environment.Exit(1);
    }

    // 标记文件存在时直接启用 ANGLE，用户可删除它以恢复自动检测。
    public static void LoadAngleMarker() {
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

    // 无头渲染会绑定独立的 EGL 上下文，需在窗口帧循环之外调用。
    public static void InitializeHeadless(int width = 256, int height = 256) {
        IntPtr config = ChooseEglConfig(Egl.PbufferBit);
        int[] surfaceAttributes = [Egl.Width, width, Egl.Height, height, Egl.None];
        m_eglSurface = Egl.CreatePbufferSurface(m_eglDisplay, config, surfaceAttributes);
        if (m_eglSurface == IntPtr.Zero) {
            throw new InvalidOperationException("eglCreatePbufferSurface failed");
        }
        BindEglContext(config);
        GL = GL.GetApi(Egl.GetProcAddress);
        m_mainFramebuffer = 0;

        InitializeDebugOutput();
        ReadTextureAndUniformLimits();
        Display.DeviceDescription =
            $"OpenGL ES (Headless), Vendor={GL.GetStringS(StringName.Vendor) ?? string.Empty}, " +
            $"Renderer={GL.GetStringS(StringName.Renderer) ?? string.Empty}, " +
            $"Version={GL.GetStringS(StringName.Version) ?? string.Empty}";
        Log.Information($"Initialized headless display device: {Display.DeviceDescription}");
        ReadExtensionsAndTextureUnits();
    }
}
