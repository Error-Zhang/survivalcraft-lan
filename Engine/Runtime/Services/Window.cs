using Engine.Audio;
using Engine.Graphics;
using Engine.Input;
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

        static bool m_closing;
        static bool m_closingRequested;
        static bool m_restarting;
        static bool m_ownsGraphicsContext;
        static bool m_registeredUnhandledException;
        public static string m_titlePrefix = string.Empty;

        public static string m_titleSuffix = string.Empty;

        public static float m_lastRenderDelta;

        public static WindowMetrics Metrics => GetPlatformMetrics();

        // 渲染和输入使用帧缓冲区的物理像素。
        public static Point2 Size => Metrics.FramebufferSize;

        public static Point2 LogicalSize {
            get => Metrics.LogicalSize;
            set => SetPlatformLogicalSize(value);
        }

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
                if (CanSetPlatformTitle) {
                    m_titlePrefix = value;
                    SetPlatformTitle($"{m_titlePrefix}{m_titleSuffix}");
                }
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
                if (CanSetPlatformTitle) {
                    m_titleSuffix = value;
                    SetPlatformTitle($"{m_titlePrefix}{m_titleSuffix}");
                }
            }
        }

        public static nint Handle => GetPlatformHandle();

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
            VerifyWindowMayOpen();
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
            RunPlatformWindow(width, height, windowMode, title);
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
                ResizeHandler();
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
            Mouse.ReleaseCapture();
            if (m_state == State.Active) {
                m_state = State.Inactive;
                Deactivated?.Invoke();
            }
            Keyboard.Clear();
            Mouse.Clear();
            Touch.Clear();
        }

        static void ClosedHandler() {
            if (!IsCreated || !TryBeginPlatformClose()) {
                return;
            }
            Dispatcher.BeginShutdown();
            try {
                try {
                    Mouse.ReleaseCapture();
                }
                finally {
                    NotifyWindowClosed();
                }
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

        internal static void ResizeHandler() {
            if (m_state != State.Uncreated) {
                WindowMetrics metrics = Metrics;
                Display.Resize(metrics.FramebufferSize);
                ApplyPlatformInputScale(metrics);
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
            else if (!m_closingRequested) {
                m_closingRequested = true;
                ClosePlatformWindow(m_restarting);
            }
        }

        static partial void VerifyWindowMayOpen();
        static partial void PreparePlatformView();
        static partial void InitializePlatformInput();
        static partial void ReadPlatformInput();
        static partial void ApplyPlatformInputScale(WindowMetrics metrics);

        static void InitializeAll(Func<IGraphicsContext> createContext) {
            PreparePlatformView();
            Dispatcher.Initialize();
            Display.Initialize(createContext, Size);
            m_ownsGraphicsContext = true;
            try {
                InitializePlatformInput();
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
            ReadPlatformInput();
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