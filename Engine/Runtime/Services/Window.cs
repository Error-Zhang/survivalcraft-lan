using System.Runtime.ExceptionServices;
using Engine.Audio;
using Engine.Graphics;
using Engine.Input;
using Display = Engine.Graphics.Display;
using Environment = System.Environment;

namespace Engine {
    public static class Window {
        enum State {
            Uncreated,
            Inactive,
            Active
        }

        static readonly Lock m_sessionLock = new();
        static volatile State m_state;
        static volatile IWindowHost m_host;
        static volatile HostCallbacks m_session;
        static bool m_registeredUnhandledException;
        static string m_titlePrefix = string.Empty;
        static string m_titleSuffix = string.Empty;

        public static float m_lastRenderDelta;

        static IWindowHost Host => m_host ?? throw new InvalidOperationException("No window host is registered.");

        public static void SetHost(IWindowHost host) {
            ArgumentNullException.ThrowIfNull(host);
            lock (m_sessionLock) {
                if (m_session != null) {
                    throw new InvalidOperationException("A window session is running.");
                }
                m_host = host;
            }
        }

        public static WindowMetrics Metrics => Host.Metrics;

        // 渲染和输入使用帧缓冲区的物理像素。
        public static Point2 Size => Metrics.FramebufferSize;

        public static Point2 LogicalSize {
            get => Metrics.LogicalSize;
            set => Host.SetLogicalSize(value);
        }

        public static Point2 ScreenSize => Host.ScreenSize;

        public static float ApproximateScreenDpi => Metrics.ApproximateDpi;

        public static float ApproximateScreenInches {
            get {
                Point2 size = ScreenSize;
                float width = Math.Max(size.X, 0);
                float height = Math.Max(size.Y, 0);
                return MathF.Sqrt(width * width + height * height) / ApproximateScreenDpi;
            }
        }

        public static Point2 Position {
            get => Host.Position;
            set => Host.Position = value;
        }

        public static WindowMode WindowMode {
            get => Host.Mode;
            set => Host.Mode = value;
        }

        public static int PresentationInterval {
            get => Host.PresentationInterval;
            set => Host.PresentationInterval = value;
        }

        public static bool IsWindowModeManagedByHost => m_host?.IsWindowModeManagedByHost ?? false;

        public static bool SupportsPresentationInterval(int interval) => m_host?.SupportsPresentationInterval(interval) ?? true;
        public static int ScreenRefreshRate => Host.ScreenRefreshRate;

        public static float Scale { get; set; } = 1.0f;

        public static bool HasWideNotch { get; set; }

        // 刘海等屏幕边缘区域的宽度，依次为左、上、右、下。
        public static Vector4 DisplayCutoutInsets { get; set; } = Vector4.Zero;

        public static string Title {
            get => Host.Title;
            set {
                if (Host.CanSetTitle) {
                    m_titlePrefix = value;
                    m_titleSuffix = string.Empty;
                    Host.Title = value;
                }
            }
        }

        public static string TitlePrefix {
            get {
                VerifyWindowOpened();
                return m_titlePrefix;
            }
            set {
                if (Host.CanSetTitle) {
                    m_titlePrefix = value;
                    Host.Title = $"{m_titlePrefix}{m_titleSuffix}";
                }
            }
        }

        public static string TitleSuffix {
            get {
                VerifyWindowOpened();
                return m_titleSuffix;
            }
            set {
                if (Host.CanSetTitle) {
                    m_titleSuffix = value;
                    Host.Title = $"{m_titlePrefix}{m_titleSuffix}";
                }
            }
        }

        public static nint Handle => Host.Handle;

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

        public static void Run(int width = 0, int height = 0, WindowMode windowMode = WindowMode.Resizable, string title = "") {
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
            IWindowHost host;
            HostCallbacks session;
            lock (m_sessionLock) {
                if (m_session != null) {
                    throw new InvalidOperationException("A window session is already running.");
                }
                host = Host;
                session = new(host);
                m_session = session;
                m_titlePrefix = title;
                m_titleSuffix = string.Empty;
                if (!m_registeredUnhandledException) {
                    AppDomain.CurrentDomain.UnhandledException += ReportUnhandledException;
                    m_registeredUnhandledException = true;
                }
            }
            try {
                host.Run(width, height, windowMode, title, session);
            }
            catch {
                session.Complete();
                throw;
            }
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

        public static void Close() => VerifyWindowOpened().RequestClose(false);

        public static void Restart() => VerifyWindowOpened().RequestClose(true);

        static HostCallbacks VerifyWindowOpened() =>
            m_session ?? throw new InvalidOperationException("Window is not opened.");

        public sealed class HostCallbacks {
            readonly IWindowHost m_host;
            volatile bool m_closing;
            bool m_closeRequested;
            bool m_restart;
            bool m_loadStarted;
            bool m_ownsDispatcher;
            bool m_ownsGraphicsContext;
            int m_closed;

            internal HostCallbacks(IWindowHost host) => m_host = host;

            bool IsCurrent => m_session == this;

            public bool CanCaptureCursor => IsCurrent && IsActive && !m_closing;

            internal void RequestClose(bool restart) {
                if (restart) {
                    m_restart = true;
                }
                m_closing = true;
            }

            // 宿主在图形上下文可用的线程上初始化并推进帧循环。
            public void Load(Func<IGraphicsContext> createContext, Action initializeInput = null, Action subscribeEvents = null) {
                ArgumentNullException.ThrowIfNull(createContext);
                if (!IsCurrent || m_loadStarted) {
                    throw new InvalidOperationException("The window session cannot load another window.");
                }
                m_loadStarted = true;
                Dispatcher.Initialize();
                m_ownsDispatcher = true;
                Display.Initialize(createContext, Size);
                m_ownsGraphicsContext = true;
                InitializeOptional("宿主输入", initializeInput);
                InitializeOptional("键盘", Keyboard.Initialize, Keyboard.Dispose);
                InitializeOptional("鼠标", Mouse.Initialize, Mouse.Dispose);
                InitializeOptional("触摸", Touch.Initialize, Touch.Dispose);
                InitializeOptional("手柄", GamePad.Initialize, GamePad.Dispose);
                InitializeOptional("音频", Mixer.Initialize, Mixer.Dispose);
                subscribeEvents?.Invoke();
                m_state = State.Inactive;
                Created?.Invoke();
                if (m_state == State.Inactive) {
                    m_state = State.Active;
                    Resize();
                    Activated?.Invoke();
                }
            }

            public void FocusChanged(bool focused) {
                if (!IsCurrent) {
                    return;
                }
                if (focused) {
                    if (m_state == State.Inactive) {
                        m_state = State.Active;
                        Activated?.Invoke();
                    }
                    return;
                }
                Mouse.ReleaseCapture();
                if (m_state == State.Active) {
                    m_state = State.Inactive;
                    Deactivated?.Invoke();
                }
                Keyboard.Clear();
                Mouse.Clear();
                Touch.Clear();
            }

            public void Suspend() {
                if (IsCurrent && m_state == State.Active) {
                    m_state = State.Inactive;
                    Keyboard.Clear();
                    Deactivated?.Invoke();
                }
            }

            public void Resume(Action beforeActivation) {
                if (IsCurrent && m_state == State.Inactive) {
                    m_state = State.Active;
                    beforeActivation?.Invoke();
                    Activated?.Invoke();
                }
            }

            public void Resize() {
                if (IsCurrent && IsCreated) {
                    WindowMetrics metrics = m_host.Metrics;
                    Display.Resize(metrics.FramebufferSize);
                    Scale = m_host.GetInputScale(metrics);
                    Resized?.Invoke();
                }
            }

            public void Close(Action unsubscribeEvents = null) {
                if (!IsCurrent || !m_loadStarted || Interlocked.Exchange(ref m_closed, 1) != 0) {
                    return;
                }
                List<Exception> errors = null;
                if (m_ownsDispatcher) {
                    RunCleanup(Dispatcher.BeginShutdown, ref errors);
                }
                if (IsCreated) {
                    RunCleanup(Mouse.ReleaseCapture, ref errors);
                    RunCleanup(NotifyWindowClosed, ref errors);
                }
                RunCleanup(unsubscribeEvents, ref errors);
                if (m_ownsDispatcher) {
                    m_ownsDispatcher = false;
                    RunCleanup(Dispatcher.Shutdown, ref errors);
                }
                RunCleanup(Keyboard.Dispose, ref errors);
                RunCleanup(Mouse.Dispose, ref errors);
                RunCleanup(Touch.Dispose, ref errors);
                RunCleanup(GamePad.Dispose, ref errors);
                RunCleanup(Mixer.Dispose, ref errors);
                RunCleanup(Log.Dispose, ref errors);
                ThrowCleanupErrors(errors);
            }

            // 必须在销毁原生视图之前，由持有图形上下文的线程调用。
            public void ReleaseResources() {
                if (!IsCurrent) {
                    return;
                }
                List<Exception> errors = null;
                RunCleanup(() => Close(), ref errors);
                if (m_ownsGraphicsContext) {
                    m_ownsGraphicsContext = false;
                    RunCleanup(Display.Dispose, ref errors);
                }
                ThrowCleanupErrors(errors);
            }

            static void InitializeOptional(string device, Action initialize, Action rollback = null) {
                try {
                    initialize?.Invoke();
                }
                catch (Exception exception) {
                    List<Exception> errors = [exception];
                    RunCleanup(rollback, ref errors);
                    foreach (Exception error in errors) {
                        Log.Error($"初始化{device}失败。{error}");
                    }
                }
            }

            static void RunCleanup(Action action, ref List<Exception> errors) {
                try {
                    action?.Invoke();
                }
                catch (Exception exception) {
                    (errors ??= []).Add(exception);
                }
            }

            static void ThrowCleanupErrors(List<Exception> errors) {
                if (errors is [Exception error]) {
                    ExceptionDispatchInfo.Throw(error);
                }
                if (errors is { Count: > 1 }) {
                    throw new AggregateException("窗口会话清理失败。", errors);
                }
            }

            // 同步宿主离开循环后结束会话，异步宿主在停止自己的循环时调用。
            public void Complete() {
                lock (m_sessionLock) {
                    if (IsCurrent) {
                        m_session = null;
                    }
                }
            }

            public void NotifyRestart() {
                if (IsCurrent) {
                    ToRestart?.Invoke();
                }
            }

            public void NotifyUri(Uri uri) {
                if (IsCurrent) {
                    HandleUri?.Invoke(uri);
                }
            }

            public void DropFiles(List<(Stream stream, string fileName)> files) {
                Action<List<(Stream stream, string fileName)>> handler = IsCurrent ? FileDropped : null;
                if (handler != null) {
                    handler(files);
                }
                else {
                    foreach (var (stream, _) in files) {
                        stream.Dispose();
                    }
                }
            }

            public bool HasFileDropHandler => FileDropped != null;

            // 返回是否继续调度帧。Browser 使用此结果控制 RAF 回调。
            public bool RenderFrame(double lastRenderDelta) {
                if (!IsCurrent || !IsCreated || m_closeRequested) {
                    return false;
                }
                m_lastRenderDelta = (float)lastRenderDelta;

                BeforeFrameAll(m_host);
                Frame?.Invoke();
                AfterFrameAll();

                if (!m_closing) {
                    GLWrapper.Present();
                    return true;
                }
                m_closeRequested = true;
                m_host.Close(m_restart);
                return false;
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

        public static void DisplayCutoutInsetsChangedHandler(Vector4 insets, bool hasWideNotch) {
            if (HasWideNotch == hasWideNotch && DisplayCutoutInsets == insets) {
                return;
            }
            HasWideNotch = hasWideNotch;
            DisplayCutoutInsets = insets;
            DisplayCutoutInsetsChanged?.Invoke(insets, hasWideNotch);
        }

        static void BeforeFrameAll(IWindowHost host) {
            Time.BeforeFrame();
            Dispatcher.ExecuteActionsOnCurrentThread();
            host.ReadInput();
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
