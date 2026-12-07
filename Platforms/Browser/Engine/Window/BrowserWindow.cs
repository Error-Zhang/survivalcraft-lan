using System.Runtime.InteropServices;
using Engine.Browser;
using Engine.Graphics;

namespace Engine;

public static partial class Window {
    public static WindowMode WindowMode {
        get => InputBridge.IsFullscreen ? WindowMode.Fullscreen : WindowMode.Fixed;
        set {
            bool fullscreen = value == WindowMode.Fullscreen;
            if (InputBridge.IsFullscreen != fullscreen) {
                BrowserInterop.SetFullscreen(fullscreen);
            }
        }
    }

    static WindowMetrics GetPlatformMetrics() => InputBridge.CanvasMetrics;
    static void SetPlatformLogicalSize(Point2 size) { }
    static nint GetPlatformHandle() => 0;

    public static string Title {
        get => BrowserInterop.GetTitle();
        set {
            m_titlePrefix = value;
            m_titleSuffix = string.Empty;
            SetPlatformTitle(value);
        }
    }

    public static Point2 ScreenSize => Size;

    public static Point2 Position {
        get => Point2.Zero;
        set { }
    }

    public static int PresentationInterval {
        get => 1;
        set { }
    }

    public static int ScreenRefreshRate => 60;

    static bool CanSetPlatformTitle => true;

    static void VerifyWindowOpened() { }

    static bool TryBeginPlatformClose() => true;

    static void SetPlatformTitle(string title) => BrowserInterop.SetTitle(title);

    static void RunPlatformWindow(int width, int height, WindowMode mode, string title) {
        Title = title;
        try {
            LoadHandler(BrowserGraphicsContext.Create);
        }
        catch {
            DisposeWindowDisplay();
            Dispatcher.Shutdown();
            throw;
        }
    }

    static unsafe void SubscribeToEvents() =>
        Emscripten.RequestAnimationFrameLoop((delegate* unmanaged<double, nint, int>)&BrowserRenderFrameHandler, nint.Zero);

    static void UnsubscribeFromEvents() { }

    [UnmanagedCallersOnly]
    public static int BrowserRenderFrameHandler(double time, nint userData) {
        RenderFrameHandler(time);
        return m_closingRequested ? 0 : 1;
    }

    static partial void InitializePlatformInput() => BrowserInterop.Initialize(InputBridge.Initialize());

    static partial void ReadPlatformInput() => InputBridge.BeforeFrame();

    internal static void FileDropHandler(Stream stream, string fileName) => FileDropped?.Invoke([(stream, fileName)]);

    static void ClosePlatformWindow(bool restart) {
        try {
            ClosedHandler();
        }
        finally {
            DisposeWindowDisplay();
        }
        if (restart) {
            BrowserInterop.Reload();
        }
        else {
            BrowserInterop.Close();
        }
    }
}