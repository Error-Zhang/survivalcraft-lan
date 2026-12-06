using Engine.Browser;

namespace Engine.Input {
    public static partial class Mouse {
        static Point2 m_currentMousePosition;
        static Vector2 m_queuedMouseMovement;
        static float m_queuedMouseWheelMovement;
        static float m_queuedMouseWheelMovementX;
        static bool m_pointerCaptureRequested;

        internal static void SetBrowserMousePosition(Point2 position) => m_currentMousePosition = position;

        internal static void AddBrowserMouseMovement(Vector2 movement) => m_queuedMouseMovement += movement;

        internal static void AddBrowserMouseWheel(Vector2 wheel) {
            m_queuedMouseWheelMovementX += wheel.X;
            m_queuedMouseWheelMovement -= wheel.Y;
        }

        static partial void ReadPlatformMouse() {
            MouseMovement = Point2.Zero;
            if (Window.IsActive) {
                ProcessMouseMove(m_currentMousePosition);
                if (IsMouseVisible) {
                    if (m_pointerCaptureRequested) {
                        m_pointerCaptureRequested = false;
                        BrowserInterop.SetNeedPointerLock(false);
                    }
                    MouseMovement = Point2.Zero;
                    m_lastMousePosition = null;
                }
                else {
                    if (!m_pointerCaptureRequested) {
                        m_pointerCaptureRequested = true;
                        BrowserInterop.SetNeedPointerLock(true);
                    }
                    if (m_lastMousePosition.HasValue) {
                        MouseMovement = Point2.Round(m_queuedMouseMovement.X, m_queuedMouseMovement.Y);
                    }
                    m_lastMousePosition = m_currentMousePosition;
                }
            }
            else {
                m_lastMousePosition = null;
            }
            m_queuedMouseMovement = Vector2.Zero;
            MouseWheelMovement = (int)MathUtils.Round(m_queuedMouseWheelMovement) * 120;
            m_queuedMouseWheelMovement = 0f;
            MouseWheelMovementX = (int)MathUtils.Round(m_queuedMouseWheelMovementX) * 120;
            m_queuedMouseWheelMovementX = 0f;
        }
    }
}
