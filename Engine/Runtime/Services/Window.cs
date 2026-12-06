#if !BROWSER
using Silk.NET.Windowing;
#endif
using Engine.Audio;
using Engine.Graphics;
using Engine.Input;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Display = Engine.Graphics.Display;
using Environment = System.Environment;

namespace Engine {
    public static partial class Window {
        enum State {
            Uncreated,
            Inactive,
            Active
        }

        static State m_state;
#if !BROWSER
        public static IView m_view;
#endif

        static bool m_closing;
        static bool m_closingRequested;
        static bool m_restarting;
        static bool m_ownsGraphicsContext;
        static bool m_registeredUnhandledException;
#pragma warning disable CS0169
        static int? m_swapInterval;
#pragma warning restore CS0169
        public static string m_titlePrefix = string.Empty;

        public static string m_titleSuffix = string.Empty;

        public static float m_lastRenderDelta;

#if MOBILE
        public static Point2 ScreenSize => new(m_view.Size.X, m_view.Size.Y);
#elif BROWSER
        public static Point2 ScreenSize => Size;
#endif

#if !BROWSER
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
#endif

        public static Point2 Position {
            get {
                VerifyWindowOpened();
#if MOBILE || BROWSER
                return Point2.Zero;
#else
                return new Point2(m_gameWindow.Position.X, m_gameWindow.Position.Y);
#endif
            }
            // ReSharper disable ValueParameterNotUsed
            set
            // ReSharper restore ValueParameterNotUsed
            {
#if !MOBILE && !BROWSER
                if (!IsWindowOpened()) {
                    return;
                }
                m_gameWindow.Position = new Vector2D<int>(value.X, value.Y);
#endif
            }
        }

#if !BROWSER
        public static Point2 Size {
            get {
                VerifyWindowOpened();
                return new Point2(m_view.FramebufferSize.X, m_view.FramebufferSize.Y);
            }
            // ReSharper disable ValueParameterNotUsed
            set
            // ReSharper restore ValueParameterNotUsed
            {
#if !MOBILE
                if (!IsWindowOpened()) {
                    return;
                }
                m_gameWindow.Size = new Vector2D<int>(value.X, value.Y);
#endif
            }
        }
#endif

        public static float Scale { get; set; } = 1.0f;

        public static bool HasWideNotch { get; set; }

        /// <summary>
        /// 刘海/水滴/挖孔在屏幕边缘的宽度。X: 左边，Y: 顶部，Z: 右边，W: 底部
        /// </summary>
        public static Vector4 DisplayCutoutInsets { get; set; } = Vector4.Zero;

        public static string TitlePrefix {
            get {
                VerifyWindowOpened();
                return m_titlePrefix;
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
                SetPlatformTitle($"{m_titlePrefix}{m_titleSuffix}");
#endif
            }
        }

        public static string TitleSuffix {
            get {
                VerifyWindowOpened();
                return m_titleSuffix;
            }
            // ReSharper disable ValueParameterNotUsed
            set
            // ReSharper restore ValueParameterNotUsed
            {
#if !MOBILE
                if (!IsWindowOpened()) {
                    return;
                }
                m_titleSuffix = value;
                SetPlatformTitle($"{m_titlePrefix}{m_titleSuffix}");
#endif
            }
        }

#if !BROWSER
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
#endif

        public static int PresentationInterval {
            #if IOS || BROWSER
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
                if(!IsWindowOpened()) {
                    return 0;
                }
#if IOS || BROWSER
                return 60;
#elif ANDROID
                return GetAndroidRefreshRate();
#else
                return m_gameWindow.Monitor?.VideoMode.RefreshRate ?? 60;
#endif
            }
        }

        public static IntPtr Handle {
            get {
#if !BROWSER
                INativeWindow native = m_view.Native;
                if (native != null) {
                    NativeWindowFlags kind = native.Kind;
                    if (kind.HasFlag(NativeWindowFlags.Win32)) {
                        return native.Win32?.Hwnd ?? IntPtr.Zero;
                    }
                    if (kind.HasFlag(NativeWindowFlags.Android)) {
                        return native.Android?.Window ?? IntPtr.Zero;
                    }
                    if (kind.HasFlag(NativeWindowFlags.X11)) {
                        return (IntPtr)(native.X11?.Window.ToUInt64() ?? 0UL);
                    }
                    if (kind.HasFlag(NativeWindowFlags.Wayland)) {
                        return native.Wayland?.Surface ?? IntPtr.Zero;
                    }
                }
#endif
                return IntPtr.Zero;
            }
        }

        public static bool IsCreated => m_state != State.Uncreated;
        public static bool IsActive => m_state == State.Active;

        public static event Action Created;

        public static event Action Resized;

        public static event Action<Vector4, bool> DisplayCutoutInsetsChanged;

        public static event Action Activated;

        public static event Action Deactivated;

        public static event Action Closed;

        public static event Action ToRestart;

        public static event Action Frame;

        public static event Action<UnhandledExceptionInfo> UnhandledException;

        public static event Action<Uri> HandleUri;

        public static event Action LowMemory;

        public static event Action<List<(Stream stream, string fileName)>> FileDropped;

#if MOBILE
        static bool m_mobileWindowingConfigured;

        public const string WindowingLibrary = "Silk.NET.Windowing.Sdl";
#endif

        public static void Run(int width = 0, int height = 0, WindowMode windowMode = WindowMode.Resizable, string title = "") {
#if !BROWSER
            if (m_view != null) {
                throw new InvalidOperationException("Window is already opened.");
            }
#endif
            width = Math.Max(width, 0);
            height = Math.Max(height, 0);
            if (width > 0
                && height <= 0) {
                throw new ArgumentOutOfRangeException(nameof(height));
            }
            if (width <= 0
                && height > 0) {
                throw new ArgumentOutOfRangeException(nameof(width));
            }
            m_closing = false;
            m_closingRequested = false;
            m_restarting = false;
            if (!m_registeredUnhandledException) {
                AppDomain.CurrentDomain.UnhandledException += ReportUnhandledException;
                m_registeredUnhandledException = true;
            }
#if BROWSER
            RunBrowser(title);
#elif MOBILE
            RunMobile();
#else
            RunDesktop(width, height, windowMode, title);
#endif
        }

        static void ReportUnhandledException(object _, UnhandledExceptionEventArgs args) {
            Exception ex = args.ExceptionObject as Exception;
            ex ??= new Exception($"Unknown exception. Additional information: {args.ExceptionObject}");
            UnhandledExceptionInfo unhandledExceptionInfo = new(ex);
            UnhandledException?.Invoke(unhandledExceptionInfo);
            if (!unhandledExceptionInfo.IsHandled) {
                Log.Error("Application terminating due to unhandled exception {0}", unhandledExceptionInfo.Exception);
                Environment.Exit(1);
            }
        }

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

#if !BROWSER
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
                m_swapInterval = null;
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
#endif

        public static void Close() {
            VerifyWindowOpened();
            m_closing = true;
        }

        public static void Restart() {
            VerifyWindowOpened();
            m_closing = true;
            m_restarting = true;
        }

        static void LoadHandler(Func<IGraphicsContext> createContext) {
            InitializeAll(createContext);
            SubscribeToEvents();
            m_state = State.Inactive;
            Created?.Invoke();
            if (m_state == State.Inactive) {
                m_state = State.Active;
                ResizeHandler(default);
                Activated?.Invoke();
            }
        }

        internal static void FocusedChangedHandler(bool focused) {
            if (focused) {
                if (m_state == State.Inactive) {
                    m_state = State.Active;
                    Activated?.Invoke();
                }
                return;
            }
#if !MOBILE && !BROWSER
            Mouse.ReleaseDesktopCursor();
#endif
            if (m_state == State.Active) {
                m_state = State.Inactive;
                Deactivated?.Invoke();
            }
            Keyboard.Clear();
            Mouse.Clear();
            Touch.Clear();
        }

        static void ClosedHandler() {
            if (!IsCreated) {
                return;
            }
#if ANDROID
            if (!TryBeginAndroidWindowCleanup()) {
                return;
            }
#endif
            Dispatcher.BeginShutdown();
            try {
#if !MOBILE && !BROWSER
                try {
                    Mouse.ReleaseDesktopCursor();
                }
                finally {
                    NotifyWindowClosed();
                }
#else
                NotifyWindowClosed();
#endif
            }
            finally {
                try {
                    UnsubscribeFromEvents();
                }
                finally {
                    DisposeAll();
                }
            }
        }

        static void NotifyWindowClosed() {
            try {
                if (m_state == State.Active) {
                    m_state = State.Inactive;
                    Deactivated?.Invoke();
                }
            }
            finally {
                m_state = State.Uncreated;
                Closed?.Invoke();
            }
        }

        internal static void ResizeHandler(Vector2D<int> _) {
            if (m_state != State.Uncreated) {
                Display.Resize(Size);
#if !BROWSER
                Scale = m_view.Size.X > 0 ? (float)m_view.FramebufferSize.X / m_view.Size.X : 1f;
#endif
                Resized?.Invoke();
            }
        }

        public static void DisplayCutoutInsetsChangedHandler(Vector4 insets, bool hasWideNotch) {
            if (HasWideNotch == hasWideNotch && DisplayCutoutInsets == insets) {
                return;
            }
            HasWideNotch = hasWideNotch;
            DisplayCutoutInsets = insets;
            DisplayCutoutInsetsChanged?.Invoke(insets, hasWideNotch);
        }

        static void RenderFrameHandler(double lastRenderDelta) {
            m_lastRenderDelta = (float)lastRenderDelta;

            BeforeFrameAll();
            Frame?.Invoke();
            AfterFrameAll();

            if (!m_closing) {
                GLWrapper.Present();
            }
            else if(!m_closingRequested){
                m_closingRequested = true;
#if BROWSER
                try {
                    ClosedHandler();
                }
                finally {
                    DisposeWindowDisplay();
                }
#else
                ClosedHandler();
#endif
#if ANDROID
                FinishAndroidActivity();
#endif
#if BROWSER
                CloseBrowserWindow(m_restarting);
#else
                m_view.Close();
                if (m_restarting) {
                    ToRestart?.Invoke();
                }
#endif
            }
        }

        static void VerifyWindowOpened() {
#if !BROWSER
            if (m_view == null) {
                throw new InvalidOperationException("Window is not opened.");
            }
#endif
        }

#if !BROWSER
        static bool IsWindowOpened() => m_view != null;

        static void SubscribeToEvents() {
            m_view.FocusChanged += FocusedChangedHandler;
            m_view.Closing += ClosedHandler;
            m_view.Resize += ResizeHandler;
            m_view.Render += RenderFrameHandler;
#if !MOBILE
            m_gameWindow.FileDrop += FileDropHandler;
#endif
        }
#endif

        static void UnsubscribeFromEvents() {
#if !BROWSER
            m_view.FocusChanged -= FocusedChangedHandler;
            m_view.Closing -= ClosedHandler;
            m_view.Resize -= ResizeHandler;
            m_view.Render -= RenderFrameHandler;
#if !MOBILE
            m_gameWindow.FileDrop -= FileDropHandler;
#endif
#endif
        }

        static void InitializeAll(Func<IGraphicsContext> createContext) {
#if ANDROID
            FindAndroidSurface();
#elif !MOBILE && !BROWSER
            InitializeDesktopView();
#endif
            Dispatcher.Initialize();
            Display.Initialize(createContext, Size);
            m_ownsGraphicsContext = true;
            try {
#if BROWSER
                InitializeBrowserInput();
#endif
                Keyboard.Initialize();
                Mouse.Initialize();
                Touch.Initialize();
                GamePad.Initialize();
                Mixer.Initialize();
            }
            catch (Exception ex) {
                Log.Error($"Error occupies in InitializeAll: {ex}");
            }
        }

        static void DisposeAll() {
            Dispatcher.Shutdown();
            Keyboard.Dispose();
            Mouse.Dispose();
            Touch.Dispose();
            GamePad.Dispose();
            Mixer.Dispose();
            Log.Dispose();
        }

        static void DisposeWindowDisplay() {
            if (m_ownsGraphicsContext) {
                m_ownsGraphicsContext = false;
                Display.Dispose();
            }
        }

        static void BeforeFrameAll() {
            Time.BeforeFrame();
            Dispatcher.ExecuteActionsOnCurrentThread();
#if BROWSER
            ReadBrowserInput();
#endif
            Display.BeforeFrame();
            Keyboard.BeforeFrame();
            Mouse.BeforeFrame();
            Touch.BeforeFrame();
            GamePad.BeforeFrame();
            Mixer.BeforeFrame();
        }

        static void AfterFrameAll() {
            Time.AfterFrame();
            Display.AfterFrame();
            Keyboard.AfterFrame();
            Mouse.AfterFrame();
            Touch.AfterFrame();
            GamePad.AfterFrame();
            Mixer.AfterFrame();
        }

    }
}
