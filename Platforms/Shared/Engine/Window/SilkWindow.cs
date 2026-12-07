using System.Runtime.CompilerServices;
using Engine.Graphics;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Engine;

public sealed partial class SilkWindowHost : IWindowHost {
    internal static SilkWindowHost Instance { get; } = new();

    private SilkWindowHost() { }

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => Window.SetHost(Instance);
#pragma warning restore CA2255

    IView m_view;
#if IOS
    public static nint UIKitWindowHandle => Instance.m_view.Native.UIKit.Value.Window;
    public static void RenderIosView() => Instance.m_view.DoRender();
#endif
    Window.HostCallbacks m_callbacks;

#if !IOS
    int? m_swapInterval;
    IGraphicsContext m_graphicsContext;
#endif

#if MOBILE
    public Point2 ScreenSize => Metrics.LogicalSize;

    public bool SupportsPresentationInterval(int interval) =>
#if IOS
        interval == 1;
#else
        interval <= 1;
#endif
#endif

    public bool CanSetTitle {
        get {
#if MOBILE
            return false;
#else
            return IsWindowOpened();
#endif
        }
    }

    void VerifyWindowOpened() {
        if (!IsWindowOpened()) {
            throw new InvalidOperationException("Window is not opened.");
        }
    }

    public void Run(int width, int height, WindowMode mode, string title, Window.HostCallbacks callbacks) {
        m_callbacks = callbacks;
        try {
#if MOBILE
            RunMobile();
#else
            RunDesktop(width, height, mode, title);
#endif
        }
        finally {
            m_callbacks = null;
            callbacks.Complete();
        }
    }

    public float GetInputScale(WindowMetrics metrics) => metrics.Scale.X;

    public void Close(bool restart) {
        OnViewClosing();
#if ANDROID
        FinishAndroidActivity();
#endif
        m_view.Close();
        if (restart) {
            m_callbacks.NotifyRestart();
        }
    }

    public WindowMode Mode {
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

    public Point2 Position {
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

    public string Title {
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
            m_gameWindow.Title = value;
#endif
        }
    }

    public int PresentationInterval {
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
                m_graphicsContext?.SetSwapInterval(value);
                m_swapInterval = value;
            }
        }
#endif
    }

    public int ScreenRefreshRate {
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

    void PrepareViewForRun(Func<IGraphicsContext> createContext) {
        m_view.ShouldSwapAutomatically = false;
        m_view.Load += () => {
#if ANDROID
            FindAndroidSurface();
#elif !MOBILE
            InitializeDesktopView();
            InitializeTextComposition();
#endif
#if IOS
            m_callbacks.Load(createContext, subscribeEvents: SubscribeToEvents);
#else
            m_callbacks.Load(() => m_graphicsContext = createContext(), subscribeEvents: SubscribeToEvents);
#endif
        };
    }

    partial void InitializeTextComposition();

    partial void DisposeTextComposition();

    void DisposeViewAfterRun() {
        try {
            // 帧循环异常退出时，原生窗口可能没有发送关闭事件。
            OnViewClosing();
        }
        catch (Exception exception) {
            ReportWindowCleanupFailure("Error closing window", exception);
        }
        try {
            m_callbacks.ReleaseResources();
        }
        catch (Exception exception) {
            ReportWindowCleanupFailure("Error disposing graphics context", exception);
        }
        DisposeTextComposition();
#if !MOBILE
        try {
            InputContext?.Dispose();
        }
        catch (Exception exception) {
            ReportWindowCleanupFailure("Error disposing window input context", exception);
        }
        finally {
            InputContext = null;
        }
#endif
#if ANDROID
        UnsubscribeAndroidEvents();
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
            m_graphicsContext = null;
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

    public WindowMetrics Metrics {
        get {
            VerifyWindowOpened();
            return new WindowMetrics(
                new Point2(m_view.Size.X, m_view.Size.Y), new Point2(m_view.FramebufferSize.X, m_view.FramebufferSize.Y)
            );
        }
    }

    public void SetLogicalSize(Point2 size) {
#if !MOBILE
        if (IsWindowOpened()) {
            m_gameWindow.Size = new Vector2D<int>(size.X, size.Y);
        }
#endif
    }

    public nint Handle {
        get {
            INativeWindow native = m_view?.Native;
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
    }

    bool IsWindowOpened() => m_view != null;
    bool m_eventsSubscribed;
    Action m_unsubscribeEvents;

    void OnViewResize(Vector2D<int> _) => m_callbacks.Resize();
    void OnViewFocusChanged(bool focused) => m_callbacks.FocusChanged(focused);
    void OnViewRender(double delta) => m_callbacks.RenderFrame(delta);

    void OnViewClosing() {
        try {
            m_callbacks.Close(m_unsubscribeEvents);
        }
        finally {
            UnsubscribeFromEvents();
        }
    }

    void SubscribeToEvents() {
        m_unsubscribeEvents = UnsubscribeFromEvents;
        m_eventsSubscribed = true;
        m_view.FocusChanged += OnViewFocusChanged;
        m_view.Closing += OnViewClosing;
        m_view.Resize += OnViewResize;
        m_view.Render += OnViewRender;
#if !MOBILE
        m_gameWindow.FileDrop += FileDropHandler;
#endif
    }

    void UnsubscribeFromEvents() {
        if (!m_eventsSubscribed) {
            return;
        }
        m_eventsSubscribed = false;
        m_unsubscribeEvents = null;
        m_view.FocusChanged -= OnViewFocusChanged;
        m_view.Closing -= OnViewClosing;
        m_view.Resize -= OnViewResize;
        m_view.Render -= OnViewRender;
#if !MOBILE
        m_gameWindow.FileDrop -= FileDropHandler;
#endif
    }

#if MOBILE
    static bool m_mobileWindowingConfigured;

    const string WindowingLibrary = "Silk.NET.Windowing.Sdl";
#endif

#if MOBILE
    void RunMobile() {
        if (!m_mobileWindowingConfigured) {
            Silk.NET.Windowing.Window.ShouldLoadFirstPartyPlatforms(false);
            Silk.NET.Windowing.Window.TryAdd(WindowingLibrary);
            m_mobileWindowingConfigured = true;
        }
        try {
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
