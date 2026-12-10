// Engine, Version=1.0.8083.41417, Culture=neutral, PublicKeyToken=null
// Engine.Input.MultiMouse

using Engine;
using Engine.Input;

public static class MultiMouse {
    sealed class MouseData {
        readonly bool[] m_buttonsDown = new bool[Enum.GetValues<MouseButton>().Length];
        readonly bool[] m_buttonsDownOnce = new bool[Enum.GetValues<MouseButton>().Length];
        readonly bool[] m_buttonsUpOnce = new bool[Enum.GetValues<MouseButton>().Length];

        public bool IsConnected { get; set; }

        public Point2 MousePosition { get; set; }

        public Point2 MouseMovement { get; set; }

        public int MouseWheelMovement { get; set; }

        public bool IsButtonDown(MouseButton button) => m_buttonsDown[GetButtonIndex(button)];

        public bool IsButtonDownOnce(MouseButton button) => m_buttonsDownOnce[GetButtonIndex(button)];

        public bool IsButtonUpOnce(MouseButton button) => m_buttonsUpOnce[GetButtonIndex(button)];

        public void SetButtonDown(MouseButton button, bool value) => m_buttonsDown[GetButtonIndex(button)] = value;

        public void SetButtonDownOnce(MouseButton button, bool value) => m_buttonsDownOnce[GetButtonIndex(button)] = value;

        public void SetButtonUpOnce(MouseButton button, bool value) => m_buttonsUpOnce[GetButtonIndex(button)] = value;

        public void ClearTransientState() {
            Array.Clear(m_buttonsDownOnce);
            Array.Clear(m_buttonsUpOnce);
            MouseMovement = Point2.Zero;
            MouseWheelMovement = 0;
        }

        public void Clear() {
            Array.Clear(m_buttonsDown);
            ClearTransientState();
        }

        int GetButtonIndex(MouseButton button) {
            int index = (int)button;
            ArgumentOutOfRangeException.ThrowIfNegative(index, nameof(button));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, m_buttonsDown.Length, nameof(button));
            return index;
        }
    }

    static readonly MouseData[] s_mouseData = [new(), new(), new(), new()];

    public static event Action<MultiMouseEvent> MouseMove;

    public static event Action<MultiMouseButtonEvent> MouseDown;

    public static event Action<MultiMouseButtonEvent> MouseUp;

    public static bool IsConnected(int mouseIndex) => GetMouseData(mouseIndex).IsConnected;

    public static Point2 MouseMovement(int mouseIndex) => GetMouseData(mouseIndex).MouseMovement;

    public static int MouseWheelMovement(int mouseIndex) => GetMouseData(mouseIndex).MouseWheelMovement;

    public static Point2 MousePosition(int mouseIndex) => GetMouseData(mouseIndex).MousePosition;

    public static bool IsMouseButtonDown(int mouseIndex, MouseButton mouseButton) => GetMouseData(mouseIndex).IsButtonDown(mouseButton);

    public static bool IsMouseButtonDownOnce(int mouseIndex, MouseButton mouseButton) => GetMouseData(mouseIndex).IsButtonDownOnce(mouseButton);

    public static bool IsMouseButtonUpOnce(int mouseIndex, MouseButton mouseButton) => GetMouseData(mouseIndex).IsButtonUpOnce(mouseButton);

    public static void Clear() {
        foreach (MouseData mouse in s_mouseData) {
            mouse.Clear();
        }
    }

    internal static void AfterFrame() {
        foreach (MouseData mouse in s_mouseData) {
            mouse.ClearTransientState();
        }
    }

    // ReSharper disable UnusedMember.Local
    static void ProcessMouseDown(int mouseIndex, MouseButton mouseButton, Point2 position) {
        if (Window.IsActive
            && !Keyboard.IsKeyboardVisible) {
            MouseData obj = GetMouseData(mouseIndex);
            obj.SetButtonDown(mouseButton, true);
            obj.SetButtonDownOnce(mouseButton, true);
            if (MouseDown != null) {
                MouseDown(new MultiMouseButtonEvent { MouseIndex = mouseIndex, Button = mouseButton, Position = position });
            }
        }
    }

    static void ProcessMouseUp(int mouseIndex, MouseButton mouseButton, Point2 position) {
        if (Window.IsActive
            && !Keyboard.IsKeyboardVisible) {
            MouseData obj = GetMouseData(mouseIndex);
            obj.SetButtonDown(mouseButton, false);
            obj.SetButtonUpOnce(mouseButton, true);
            if (MouseUp != null) {
                MouseUp(new MultiMouseButtonEvent { MouseIndex = mouseIndex, Button = mouseButton, Position = position });
            }
        }
    }

    static void ProcessMouseMove(int mouseIndex, Point2 move) {
        if (Window.IsActive
            && !Keyboard.IsKeyboardVisible) {
            MouseData mouseData = GetMouseData(mouseIndex);
            int x = (int)Math.Round(1f * MathUtils.PowSign(move.X, 1.25f));
            int y = (int)Math.Round(1f * MathUtils.PowSign(move.Y, 1.25f));
            Point2 position = mouseData.MousePosition + new Point2(x, y);
            position.X = Math.Clamp(position.X, 0, Window.Size.X - 1);
            position.Y = Math.Clamp(position.Y, 0, Window.Size.Y - 1);
            mouseData.MousePosition = position;
            if (MouseMove != null) {
                MouseMove(new MultiMouseEvent { MouseIndex = mouseIndex, Position = mouseData.MousePosition });
            }
        }
    }
    // ReSharper restore UnusedMember.Local

    internal static void IsConnected(int mouseIndex, bool value) {
        GetMouseData(mouseIndex).IsConnected = value;
    }

    internal static void MouseMovement(int mouseIndex, Point2 value) {
        GetMouseData(mouseIndex).MouseMovement = value;
    }

    internal static void MouseWheelMovement(int mouseIndex, int value) {
        GetMouseData(mouseIndex).MouseWheelMovement = value;
    }

    internal static void Initialize() { }

    internal static void Dispose() { }

    internal static void BeforeFrame() { }

    static MouseData GetMouseData(int mouseIndex) {
        ArgumentOutOfRangeException.ThrowIfNegative(mouseIndex, nameof(mouseIndex));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(mouseIndex, s_mouseData.Length, nameof(mouseIndex));
        return s_mouseData[mouseIndex];
    }
}
