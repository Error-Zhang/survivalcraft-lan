using Engine.Graphics;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Engine;

public static partial class Window {
    public static IView m_view;

#if !IOS
    static int? m_swapInterval;
#endif

#if MOBILE
    public static Point2 ScreenSize => LogicalSize;
#endif

    static bool CanSetPlatformTitle {
        get {
#if MOBILE
            return false;
#else
            return IsWindowOpened();
#endif
        }
    }

#if MOBILE
    static void SetPlatformTitle(string title) { }
#endif

    static void VerifyWindowOpened() {
        if (!IsWindowOpened()) {
            throw new InvalidOperationException("Window is not opened.");
        }
    }

    static partial void VerifyWindowMayOpen() {
        if (IsWindowOpened()) {
            throw new InvalidOperationException("Window is already opened.");
        }
    }

    static void RunPlatformWindow(int width, int height, WindowMode mode, string title) {
#if MOBILE
        RunMobile();
#else
        RunDesktop(width, height, mode, title);
#endif
    }

    static partial void PreparePlatformView() {
#if ANDROID
        FindAndroidSurface();
#elif !MOBILE
        InitializeDesktopView();
#endif
    }

    static partial void ApplyPlatformInputScale(WindowMetrics metrics) => Scale = metrics.Scale.X;

    static bool TryBeginPlatformClose() {
#if ANDROID
        return TryBeginAndroidWindowCleanup();
#else
        return true;
#endif
    }

    static void ClosePlatformWindow(bool restart) {
        ClosedHandler();
#if ANDROID
        FinishAndroidActivity();
#endif
        m_view.Close();
        if (restart) {
            ToRestart?.Invoke();
        }
    }

    public static WindowMode WindowMode {
        get {
#if MOBILE
            return WindowMode.Fullscreen;
#else
            VerifyWindowOpened();
            return m_gameWindow.WindowState == WindowState.Fullscreen ? WindowMode.Fullscreen :
                m_gameWindow.WindowBorder != 0 ? WindowMode.Fixed : WindowMode.Resizable;
#endif
        }
        // ReSharper disable ValueParameterNotUsed
        set
        // ReSharper restore ValueParameterNotUsed
        {
#if !MOBILE
            if (!IsWindowOpened()) {
                return;
            }
            switch (value) {
                case WindowMode.Fixed:
                    m_gameWindow.WindowBorder = WindowBorder.Fixed;
                    if (m_gameWindow.WindowState != WindowState.Normal) {
                        m_gameWindow.WindowState = WindowState.Normal;
                    }
                    break;
                case WindowMode.Resizable:
                    m_gameWindow.WindowBorder = WindowBorder.Resizable;
                    if (m_gameWindow.WindowState != WindowState.Normal) {
                        m_gameWindow.WindowState = WindowState.Normal;
                    }
                    break;
                case WindowMode.Borderless:
                    m_gameWindow.WindowBorder = WindowBorder.Hidden;
                    if (m_gameWindow.WindowState != WindowState.Normal) {
                        m_gameWindow.WindowState = WindowState.Normal;
                    }
                    break;
                case WindowMode.Fullscreen:
                    m_gameWindow.WindowBorder = WindowBorder.Resizable;
                    m_gameWindow.WindowState = WindowState.Normal;
                    m_gameWindow.WindowState = WindowState.Fullscreen;
                    break;
            }
#endif
        }
    }

    public static Point2 Position {
        get {
            VerifyWindowOpened();
#if MOBILE
            return Point2.Zero;
#else
            return new Point2(m_gameWindow.Position.X, m_gameWindow.Position.Y);
#endif
        }
        // ReSharper disable ValueParameterNotUsed
        set
        // ReSharper restore ValueParameterNotUsed
        {
#if !MOBILE
            if (!IsWindowOpened()) {
                return;
            }
            m_gameWindow.Position = new Vector2D<int>(value.X, value.Y);
#endif
        }
    }

    public static string Title {
        get {
#if MOBILE
            return string.Empty;
#else
            VerifyWindowOpened();
            return m_gameWindow.Title;
#endif
        }
        // ReSharper disable ValueParameterNotUsed
        set
        // ReSharper restore ValueParameterNotUsed
        {
#if !MOBILE
            if (!IsWindowOpened()) {
                return;
            }
            m_titlePrefix = value;
            m_titleSuffix = string.Empty;
            SetPlatformTitle(value);
#endif
        }
    }

#if !MOBILE
    static void SetPlatformTitle(string title) => m_gameWindow.Title = title;
#endif

    public static int PresentationInterval {
#if IOS
        get => 1;
        set { }
#else
        get {
            VerifyWindowOpened();
            m_swapInterval ??= m_view.VSync ? 1 : 0;
            return m_swapInterval.Value;
        }
        set {
            if (!IsWindowOpened()) {
                return;
            }
            value = Math.Clamp(value, 0, 4);
            if (value != PresentationInterval) {
                GLWrapper.SetSwapInterval(value);
                m_swapInterval = value;
            }
        }
#endif
    }

    public static int ScreenRefreshRate {
        get {
            if (!IsWindowOpened()) {
                return 0;
            }
#if IOS
            return 60;
#elif ANDROID
            return GetAndroidRefreshRate();
#else
            return m_gameWindow.Monitor?.VideoMode.RefreshRate ?? 60;
#endif
        }
    }

    static void PrepareViewForRun(Func<IGraphicsContext> createContext) {
        m_view.ShouldSwapAutomatically = false;
        m_view.Load += () => LoadHandler(createContext);
    }

    static void DisposeViewAfterRun() {
        try {
            // 帧循环异常退出时，原生窗口可能没有发送关闭事件。
            ClosedHandler();
        }
        catch (Exception exception) {
            ReportWindowCleanupFailure("Error closing window", exception);
        }
        Dispatcher.Shutdown();
        try {
            DisposeWindowDisplay();
        }
        catch (Exception exception) {
            ReportWindowCleanupFailure("Error disposing graphics context", exception);
        }
#if !MOBILE
        try {
            m_inputContext?.Dispose();
        }
        catch (Exception exception) {
            ReportWindowCleanupFailure("Error disposing window input context", exception);
        }
        finally {
            m_inputContext = null;
        }
#endif
        try {
            m_view?.Dispose();
        }
        catch (Exception exception) {
            ReportWindowCleanupFailure("Error disposing view", exception);
        }
        finally {
            m_view = null;
#if !MOBILE
            m_gameWindow = null;
#endif
#if !IOS
            m_swapInterval = null;
#endif
        }
    }

    static void ReportWindowCleanupFailure(string message, Exception exception) {
        try {
            // 日志可能已关闭，使用标准错误，保留帧循环的原始异常。
            Console.Error.WriteLine($"{message}: {exception}");
        }
        catch {
            // 标准错误也可能已经关闭。
        }
    }
    static WindowMetrics GetPlatformMetrics() {
        VerifyWindowOpened();
        return new WindowMetrics(
            new Point2(m_view.Size.X, m_view.Size.Y),
            new Point2(m_view.FramebufferSize.X, m_view.FramebufferSize.Y)
        );
    }

    static void SetPlatformLogicalSize(Point2 size) {
#if !MOBILE
        if (IsWindowOpened()) {
            m_gameWindow.Size = new Vector2D<int>(size.X, size.Y);
        }
#endif
    }

    static nint GetPlatformHandle() {
        INativeWindow native = m_view.Native;
        if (native != null) {
            NativeWindowFlags kind = native.Kind;
            if (kind.HasFlag(NativeWindowFlags.Win32)) {
                return native.Win32?.Hwnd ?? nint.Zero;
            }
            if (kind.HasFlag(NativeWindowFlags.Android)) {
                return native.Android?.Window ?? nint.Zero;
            }
            if (kind.HasFlag(NativeWindowFlags.X11)) {
                return (nint)(native.X11?.Window.ToUInt64() ?? 0UL);
            }
            if (kind.HasFlag(NativeWindowFlags.Wayland)) {
                return native.Wayland?.Surface ?? nint.Zero;
            }
        }
        return 0;
    }

    static bool IsWindowOpened() => m_view != null;

    static void OnViewResize(Vector2D<int> _) => ResizeHandler();

    static void SubscribeToEvents() {
        m_view.FocusChanged += FocusedChangedHandler;
        m_view.Closing += ClosedHandler;
        m_view.Resize += OnViewResize;
        m_view.Render += RenderFrameHandler;
#if !MOBILE
        m_gameWindow.FileDrop += FileDropHandler;
#endif
    }

    static void UnsubscribeFromEvents() {
        m_view.FocusChanged -= FocusedChangedHandler;
        m_view.Closing -= ClosedHandler;
        m_view.Resize -= OnViewResize;
        m_view.Render -= RenderFrameHandler;
#if !MOBILE
        m_gameWindow.FileDrop -= FileDropHandler;
#endif
    }

#if MOBILE
    static bool m_mobileWindowingConfigured;

    public const string WindowingLibrary = "Silk.NET.Windowing.Sdl";
#endif

#if MOBILE
    static void RunMobile() {
        if (!m_mobileWindowingConfigured) {
            Silk.NET.Windowing.Window.ShouldLoadFirstPartyPlatforms(false);
            Silk.NET.Windowing.Window.TryAdd(WindowingLibrary);
            m_mobileWindowingConfigured = true;
        }
#if ANDROID
        CreateAndroidView();
        PrepareViewForRun(() => new SilkGraphicsContext(m_view));
#elif IOS
        // SDL 在 iOS 未实现 GL_SetSwapInterval，关闭 Silk 的上下文控制后由引擎交换缓冲区。
        GraphicsAPI api = new(ContextAPI.OpenGLES, ContextProfile.Core, ContextFlags.Default, new APIVersion(3, 0));
        ViewOptions options = ViewOptions.Default with { API = api, IsContextControlDisabled = true };
        // SDL 默认允许所有方向。显式应用横屏设置，使其与 Info.plist 一致。
        Silk.NET.SDL.SdlProvider.SDL.Value.SetHint(Silk.NET.SDL.Sdl.HintOrientations, "LandscapeLeft LandscapeRight");
        m_view = Silk.NET.Windowing.Window.GetView(options);
        PrepareViewForRun(() => new IosGraphicsContext(m_view));
#endif
        try {
            m_view.Run();
        }
        catch (Exception exception) {
            Log.Error(exception);
            throw;
        }
        finally {
            DisposeViewAfterRun();
        }
    }
#endif

}