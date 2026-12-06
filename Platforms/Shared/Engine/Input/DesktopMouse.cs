using Silk.NET.Input;

namespace Engine.Input {
    public static partial class Mouse {
        static IMouse m_mouse;
        private static CursorMode m_desktopCaptureMode;
        private static bool m_desktopCaptureEnabled;

        static partial void InitializePlatformMouse() {
            if (Window.m_inputContext is not { Mice.Count: > 0 } input) {
                return;
            }
            m_mouse = input.Mice[0];
            m_desktopCaptureEnabled = System.Environment.GetEnvironmentVariable("SURVIVALCRAFT_DISABLE_MOUSE_CAPTURE") != "1";
            m_desktopCaptureMode = m_mouse.Cursor.IsSupported(CursorMode.Raw) ? CursorMode.Raw : CursorMode.Disabled;
            m_mouse.MouseDown += MouseDownHandler;
            m_mouse.MouseUp += MouseUpHandler;
            m_mouse.Scroll += MouseWheelHandler;
        }

        static partial void DisposePlatformMouse() {
            ReleaseDesktopCursor();
            if (m_mouse != null) {
                m_mouse.MouseDown -= MouseDownHandler;
                m_mouse.MouseUp -= MouseUpHandler;
                m_mouse.Scroll -= MouseWheelHandler;
                m_mouse = null;
            }
        }

        static partial void SetPlatformMousePosition(int x, int y) {
            if (m_mouse != null) {
                m_mouse.Position = new System.Numerics.Vector2(x, y);
            }
        }

        static partial void ReadPlatformMouse() {
            if (m_mouse == null) {
                InitializePlatformMouse();
            }
            MouseMovement = Point2.Zero;
            if (!Window.IsActive || m_mouse == null) {
                m_lastMousePosition = null;
                return;
            }

            System.Numerics.Vector2 rawPosition = m_mouse.Position;
            Point2 position = new((int)rawPosition.X, (int)rawPosition.Y);
            ProcessMouseMove(position);
            if (IsMouseVisible || !m_desktopCaptureEnabled || m_mouse.Cursor.CursorMode != m_desktopCaptureMode) {
                m_lastMousePosition = null;
                return;
            }

            // GLFW 在原始模式下会报告窗口外的虚拟坐标，重置坐标会在下一帧产生视角跳动。
            if (m_lastMousePosition is Point2 previousPosition) {
                MouseMovement = position - previousPosition;
            }
            m_lastMousePosition = position;
        }

        static partial void UpdatePlatformMouse() => UpdateDesktopCursorMode();

        internal static void UpdateDesktopCursorMode() {
            if (m_desktopCaptureEnabled && !IsMouseVisible && Window.CanCaptureDesktopCursor) {
                SetDesktopCursorMode(m_desktopCaptureMode);
            }
            else {
                SetDesktopCursorMode(CursorMode.Normal);
            }
        }

        internal static void ReleaseDesktopCursor() {
            try {
                SetDesktopCursorMode(CursorMode.Normal);
            }
            catch (Exception ex) {
                // 渲染循环退出后，原生窗口可能已经释放。
                Log.Warning($"Could not release desktop cursor: {ex}");
            }
            finally {
                m_lastMousePosition = null;
                MouseMovement = Point2.Zero;
            }
        }

        private static void SetDesktopCursorMode(CursorMode mode) {
            if (m_mouse != null && m_mouse.Cursor.CursorMode != mode) {
                m_mouse.Cursor.CursorMode = mode;
                m_lastMousePosition = null;
            }
        }

        static void MouseDownHandler(IMouse mouse, Silk.NET.Input.MouseButton button) {
            if (TranslateMouseButton(button) is MouseButton mouseButton) {
                System.Numerics.Vector2 position = mouse.Position;
                ProcessMouseDown(mouseButton, new Point2((int)position.X, (int)position.Y));
            }
        }

        static void MouseUpHandler(IMouse mouse, Silk.NET.Input.MouseButton button) {
            if (TranslateMouseButton(button) is MouseButton mouseButton) {
                System.Numerics.Vector2 position = mouse.Position;
                ProcessMouseUp(mouseButton, new Point2((int)position.X, (int)position.Y));
            }
        }

        static void MouseWheelHandler(IMouse mouse, ScrollWheel scrollWheel) => ProcessMouseWheelXY(new Vector2(scrollWheel.X, scrollWheel.Y));

        static MouseButton? TranslateMouseButton(Silk.NET.Input.MouseButton mouseButton) => mouseButton switch {
            Silk.NET.Input.MouseButton.Left => MouseButton.Left,
            Silk.NET.Input.MouseButton.Right => MouseButton.Right,
            Silk.NET.Input.MouseButton.Middle => MouseButton.Middle,
            Silk.NET.Input.MouseButton.Button4 => MouseButton.Ext1,
            Silk.NET.Input.MouseButton.Button5 => MouseButton.Ext2,
            _ => null
        };

        public static StandardCursor TranslateCursorType(CursorType cursorType) => cursorType switch {
            CursorType.Arrow => StandardCursor.Arrow,
            CursorType.IBeam => StandardCursor.IBeam,
            CursorType.Crosshair => StandardCursor.Crosshair,
            CursorType.Hand or CursorType.Grab or CursorType.Grabbing => StandardCursor.Hand,
            CursorType.HResize => StandardCursor.HResize,
            CursorType.VResize => StandardCursor.VResize,
            CursorType.NwseResize => StandardCursor.NwseResize,
            CursorType.NeswResize => StandardCursor.NeswResize,
            CursorType.ResizeAll => StandardCursor.ResizeAll,
            CursorType.NotAllowed => StandardCursor.NotAllowed,
            CursorType.Wait => StandardCursor.Wait,
            CursorType.WaitArrow => StandardCursor.WaitArrow,
            _ => StandardCursor.Default
        };

        static partial void SetPlatformCursorType(CursorType cursorType) {
            if (m_mouse != null) {
                m_mouse.Cursor.StandardCursor = TranslateCursorType(cursorType);
            }
        }
    }
}
