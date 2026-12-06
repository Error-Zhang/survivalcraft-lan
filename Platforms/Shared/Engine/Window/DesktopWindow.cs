using System.Diagnostics;
using System.Runtime.CompilerServices;
using Engine.Graphics;
using Silk.NET.Core;
using Silk.NET.GLFW;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Monitor = Silk.NET.Windowing.Monitor;

namespace Engine;

public static partial class Window {
    static bool m_desktopWindowingConfigured;
    static bool m_desktopInputConfigured;

#if !WINDOWS
    static GlfwCallbacks.ErrorCallback m_glfwErrorCallback;
#endif

    public static IWindow m_gameWindow;

    public static IInputContext m_inputContext;

    public const string WindowingLibrary = "Silk.NET.Windowing.Glfw";
    public const string InputLibrary = "Silk.NET.Input.Glfw";

    internal static bool CanCaptureDesktopCursor => IsActive && !m_closing && m_view is { IsClosing: false };

    public static Point2 ScreenSize {
        get {
            IMonitor monitor = m_gameWindow?.Monitor;
            if (monitor == null) {
                try {
                    monitor = Monitor.GetMainMonitor(null);
                }
                catch (PlatformNotSupportedException exception) {
#if WINDOWS
                    ReportWindowsGlfwUnavailable(exception);
#else
                    const string message = "GLFW Window Platform is not applicable. Please check: https://dotnet.github.io/Silk.NET/docs/hlu/troubleshooting.html";
                    if (OperatingSystem.IsLinux()) {
                        NotifyLinuxWindowError(message);
                        Log.Error($"{message}\n{exception}");
                    }
#endif
                    return Point2.Zero;
                }
                catch (Exception exception) {
                    Log.Error($"Get screen size failed.\n{exception}");
                    return Point2.Zero;
                }
            }
            Vector2D<int> size = monitor.Bounds.Size;
            return new Point2(size.X, size.Y);
        }
    }

    static void RunDesktop(int width, int height, WindowMode mode, string title) {
        if (!m_desktopWindowingConfigured) {
            Silk.NET.Windowing.Window.ShouldLoadFirstPartyPlatforms(false);
            Silk.NET.Windowing.Window.TryAdd(WindowingLibrary);
            m_desktopWindowingConfigured = true;
        }
#if WINDOWS
        RunWindowsDesktop(width, height, mode, title);
#else
        // Silk 在 GLFW 首次初始化时设定错误回调。保留其处理，同时把原始错误写入日志。
        m_glfwErrorCallback = (ErrorCode code, string description) => {
            Log.Error($"GLFW error {code}: {description}");
            Glfw.ErrorCallback(code, description);
        };
        GlfwProvider.GLFW.Value.SetErrorCallback(m_glfwErrorCallback);
        RunDesktopView(width, height, mode, title);
#endif
    }

    static void RunDesktopView(int width, int height, WindowMode mode, string title) {
        Point2 screenSize = ScreenSize;
        if (screenSize == Point2.Zero) {
            return;
        }
        width = width == 0 ? screenSize.X * 4 / 5 : width;
        height = height == 0 ? screenSize.Y * 4 / 5 : height;
        WindowOptions options = WindowOptions.Default with {
            Title = title,
            PreferredDepthBufferBits = 24,
            PreferredStencilBufferBits = 8,
            API = GetDesktopGraphicsApi(),
            Size = new Vector2D<int>(width, height)
        };
        try {
            m_gameWindow = Silk.NET.Windowing.Window.Create(options);
            m_view = m_gameWindow;
            m_titlePrefix = title;
            Position = new Point2(Math.Max((screenSize.X - m_gameWindow.Size.X) / 2, 0), Math.Max((screenSize.Y - m_gameWindow.Size.Y) / 2, 0));
            WindowMode = mode;
#if WINDOWS
            PrepareViewForRun(() => WindowsGraphicsContext.CreateWindow(m_view));
#else
            PrepareViewForRun(() => new SilkGraphicsContext(m_view));
#endif
            // 先释放图形和输入，再由外层清理销毁原生窗口。
            IView view = m_view;
            view.Initialize();
            view.Run(() => {
                view.DoEvents();
                if (!view.IsClosing) {
                    view.DoUpdate();
                }
                if (!view.IsClosing) {
                    view.DoRender();
                }
            });
            view.DoEvents();
        }
        catch (GlfwException exception) when (!CanFallbackToAngle(exception)) {
            if (exception.ErrorCode is ErrorCode.VersionUnavailable or ErrorCode.ApiUnavailable) {
#if WINDOWS
                ReportWindowsGraphicsUnavailable(exception);
#else
                const string message = "Your graphics card driver does not support the graphics API used by the current program. Please try updating your graphics card driver.\n你的显卡驱动不支持当前程序使用的图形API，请尝试更新显卡驱动。";
                Log.Error($"{message}\n{exception}");
                NotifyLinuxWindowError(message);
#endif
            }
            else {
                Log.Error($"Unhandled exception.\n{exception}");
            }
        }
        catch (Exception exception) when (exception is not GlfwException) {
            Log.Error(exception);
            throw;
        }
        finally {
            DisposeViewAfterRun();
        }
    }

    static GraphicsAPI GetDesktopGraphicsApi() {
#if WINDOWS
        if (WindowsGraphicsContext.UsingAngle) {
            return GraphicsAPI.None;
        }
#endif
#if DEBUG
        return new GraphicsAPI(ContextAPI.OpenGLES, ContextProfile.Compatability, ContextFlags.Debug, new APIVersion(3, 2));
#else
        return new GraphicsAPI(ContextAPI.OpenGLES, new APIVersion(3, 2));
#endif
    }

#if !WINDOWS
    static bool CanFallbackToAngle(GlfwException _) => false;

    static void NotifyLinuxWindowError(string message) {
        if (!OperatingSystem.IsLinux()) {
            return;
        }
        try {
            Process.Start("notify-send", $"-a \"Survivalcraft API\" -u critical \"Error\" \"{message}\"");
        }
        catch (System.ComponentModel.Win32Exception exception) {
            // 极简 Linux 环境可能没有 notify-send。
            Log.Warning($"Could not send window error notification: {exception.Message}");
        }
    }
#endif

    static void InitializeDesktopView() {
        using (Stream iconStream = typeof(Window).Assembly.GetManifestResourceStream("Engine.Resources.icon.png")) {
            if (iconStream != null) {
                using Image<Rgba32> image = SixLabors.ImageSharp.Image.Load<Rgba32>(Media.Image.DefaultImageSharpDecoderOptions, iconStream);
                byte[] pixelBytes = new byte[image.Width * image.Height * Unsafe.SizeOf<Rgba32>()];
                image.CopyPixelDataTo(pixelBytes);
                m_gameWindow.SetWindowIcon([new RawImage(image.Width, image.Height, pixelBytes)]);
            }
        }
        if (!m_desktopInputConfigured) {
            InputWindowExtensions.ShouldLoadFirstPartyPlatforms(false);
            InputWindowExtensions.TryAdd(InputLibrary);
            m_desktopInputConfigured = true;
        }
        m_inputContext = m_view.CreateInput();
    }

    static void FileDropHandler(string[] paths) {
        Action<List<(Stream stream, string fileName)>> handler = FileDropped;
        if (handler == null) {
            return;
        }
        List<(Stream stream, string fileName)> files = new(paths.Length);
        foreach (string path in paths) {
            try {
                string fileName = Storage.GetFileName(path);
                Stream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                files.Add((stream, fileName));
            }
            catch (Exception exception) {
                Log.Error($"{exception}");
            }
        }
        handler(files);
    }
}
