namespace Engine.Input {
    public static partial class Mouse {
        public static Point2? m_lastMousePosition;

        static bool[] m_mouseButtonsDownArray;

        static int[] m_mouseButtonsDownFrameArray;

        static bool[] m_mouseButtonsDelayedUpArray;

        static bool[] m_mouseButtonsDownOnceArray;

        static bool[] m_mouseButtonsUpOnceArray;

        static volatile IMouseBackend m_configuredBackend;
        static IMouseBackend m_activeBackend;

        internal static InputSink PlatformInput { get; } = new();

        public static Point2 MouseMovement { get; private set; }

        // 鼠标滚轮纵向滚动。
        public static int MouseWheelMovement { get; private set; }

        // 鼠标滚轮横向滚动。
        public static int MouseWheelMovementX { get; private set; }

        public static Point2? MousePosition { get; private set; }

        public static bool IsMouseVisible { get; set; }

        public static event Action<MouseEvent> MouseMove;

        public static event Action<MouseButtonEvent> MouseDown;

        public static event Action<MouseButtonEvent> MouseUp;

        public static void SetMousePosition(int x, int y) => m_activeBackend?.SetMousePosition(x, y);

        // 下一次窗口初始化时使用此后端。
        public static void SetBackend(IMouseBackend backend) {
            ArgumentNullException.ThrowIfNull(backend);
            m_configuredBackend = backend;
        }

        internal static void Initialize() {
            IMouseBackend backend = m_configuredBackend;
            backend?.Initialize();
            m_activeBackend = backend;
        }

        internal static void Dispose() {
            IMouseBackend backend = m_activeBackend;
            m_activeBackend = null;
            backend?.Dispose();
        }

        internal static void BeforeFrame() => m_activeBackend?.Poll(PlatformInput);

        internal static void ReleaseCapture() => m_activeBackend?.ReleaseCapture(PlatformInput);

        public sealed class InputSink {
            internal InputSink() { }

            // 直接设置已转换为物理像素的位置。
            public void SetPhysicalPosition(Point2 position) => MousePosition = position;
            public void SetMovement(Point2 movement) => MouseMovement = movement;
            public void SetWheel(int horizontal, int vertical) {
                MouseWheelMovementX = horizontal;
                MouseWheelMovement = vertical;
            }
        }

        static Mouse() {
            m_mouseButtonsDownArray = new bool[Enum.GetValues<MouseButton>().Length];
            m_mouseButtonsDownFrameArray = new int[Enum.GetValues<MouseButton>().Length];
            m_mouseButtonsDelayedUpArray = new bool[Enum.GetValues<MouseButton>().Length];
            m_mouseButtonsDownOnceArray = new bool[Enum.GetValues<MouseButton>().Length];
            m_mouseButtonsUpOnceArray = new bool[Enum.GetValues<MouseButton>().Length];
            IsMouseVisible = true;
        }

        public static bool IsMouseButtonDown(MouseButton mouseButton) => m_mouseButtonsDownArray[(int)mouseButton];

        public static bool IsMouseButtonDownOnce(MouseButton mouseButton) => m_mouseButtonsDownOnceArray[(int)mouseButton];

        public static bool IsMouseButtonUpOnce(MouseButton mouseButton) => m_mouseButtonsUpOnceArray[(int)mouseButton];

        public static void Clear() {
            MouseMovement = Point2.Zero;
            MouseWheelMovement = 0;
            MouseWheelMovementX = 0;
            m_lastMousePosition = null;
            for (int i = 0; i < m_mouseButtonsDownArray.Length; i++) {
                m_mouseButtonsDownArray[i] = false;
                m_mouseButtonsDownFrameArray[i] = 0;
                m_mouseButtonsDelayedUpArray[i] = false;
                m_mouseButtonsDownOnceArray[i] = false;
                m_mouseButtonsUpOnceArray[i] = false;
            }
        }

        internal static void AfterFrame() {
            for (int i = 0; i < m_mouseButtonsDownArray.Length; i++) {
                m_mouseButtonsDownOnceArray[i] = false;
                if (m_mouseButtonsDelayedUpArray[i]) {
                    m_mouseButtonsDelayedUpArray[i] = false;
                    m_mouseButtonsDownArray[i] = false;
                    m_mouseButtonsUpOnceArray[i] = true;
                }
                else {
                    m_mouseButtonsUpOnceArray[i] = false;
                }
            }
            if (!IsMouseVisible) {
                MousePosition = null;
            }
            m_activeBackend?.AfterFrame();
            MouseWheelMovement = 0;
            MouseWheelMovementX = 0;
        }

        public static void ProcessMouseDown(MouseButton mouseButton, Point2 position) {
            if (Window.IsActive
                && !Keyboard.IsKeyboardVisible) {
                if (!MousePosition.HasValue) {
                    ProcessMouseMove(position);
                }
                m_mouseButtonsDownArray[(int)mouseButton] = true;
                m_mouseButtonsDownFrameArray[(int)mouseButton] = Time.FrameIndex;
                m_mouseButtonsDownOnceArray[(int)mouseButton] = true;
                Point2 scaledPosition = Point2.Round(position.X * Window.Scale, position.Y * Window.Scale);
                MousePosition = scaledPosition;
                if (IsMouseVisible && MouseDown != null) {
                    MouseDown(new MouseButtonEvent { Button = mouseButton, Position = scaledPosition });
                }
            }
        }

        public static void ProcessMouseUp(MouseButton mouseButton, Point2 position) {
            if (Window.IsActive
                && !Keyboard.IsKeyboardVisible) {
                if (!MousePosition.HasValue) {
                    ProcessMouseMove(position);
                }
                if (m_mouseButtonsDownArray[(int)mouseButton]
                    && Time.FrameIndex == m_mouseButtonsDownFrameArray[(int)mouseButton]) {
                    m_mouseButtonsDelayedUpArray[(int)mouseButton] = true;
                }
                else {
                    m_mouseButtonsDownArray[(int)mouseButton] = false;
                    m_mouseButtonsUpOnceArray[(int)mouseButton] = true;
                }
                Point2 scaledPosition = Point2.Round(position.X * Window.Scale, position.Y * Window.Scale);
                MousePosition = scaledPosition;
                if (IsMouseVisible && MouseUp != null) {
                    MouseUp(new MouseButtonEvent { Button = mouseButton, Position = scaledPosition });
                }
            }
        }

        public static void ProcessMouseMove(Point2 position) {
            if (Window.IsActive
                && !Keyboard.IsKeyboardVisible
                && IsMouseVisible) {
                Point2 scaledPosition = Point2.Round(position.X * Window.Scale, position.Y * Window.Scale);
                MousePosition = scaledPosition;
                MouseMove?.Invoke(new MouseEvent { Position = scaledPosition });
            }
        }

        [Obsolete("Use ProcessMouseWheelXY instead.")]
        public static void ProcessMouseWheel(float value) {
            if (Window.IsActive
                && !Keyboard.IsKeyboardVisible) {
                MouseWheelMovement += (int)(120 * value);
            }
        }

        public static void ProcessMouseWheelXY(Vector2 value) {
            if (Window.IsActive
                && !Keyboard.IsKeyboardVisible) {
                MouseWheelMovement += (int)(120 * value.Y);
                MouseWheelMovementX += (int)(120 * value.X);
            }
        }

        public static void SetCursorType(CursorType cursorType) => m_activeBackend?.SetCursorType(cursorType);
    }
}
