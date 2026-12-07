using System.Runtime.CompilerServices;
using Engine.Browser;

namespace Engine.Input {
    public static partial class Mouse {
        internal static void SetBrowserMousePosition(Point2 position) => BrowserMouse.Instance.SetPosition(position);
        internal static void AddBrowserMouseMovement(Vector2 movement) => BrowserMouse.Instance.AddMovement(movement);
        internal static void AddBrowserMouseWheel(Vector2 wheel) => BrowserMouse.Instance.AddWheel(wheel);
    }

    internal sealed class BrowserMouse : IMouseBackend {
        internal static BrowserMouse Instance { get; } = new();
        Point2 m_currentMousePosition;
        Vector2 m_queuedMouseMovement;
        float m_queuedMouseWheelMovement;
        float m_queuedMouseWheelMovementX;
        bool m_pointerCaptureRequested;

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => Mouse.SetBackend(Instance);
#pragma warning restore CA2255

        internal void SetPosition(Point2 position) => m_currentMousePosition = position;

        internal void AddMovement(Vector2 movement) => m_queuedMouseMovement += movement;

        internal void AddWheel(Vector2 wheel) {
            m_queuedMouseWheelMovementX += wheel.X;
            m_queuedMouseWheelMovement -= wheel.Y;
        }

        public void Poll(Mouse.InputSink input) {
            input.SetMovement(Point2.Zero);
            if (Window.IsActive) {
                Mouse.ProcessMouseMove(m_currentMousePosition);
                if (Mouse.IsMouseVisible) {
                    if (m_pointerCaptureRequested) {
                        m_pointerCaptureRequested = false;
                        BrowserInterop.SetNeedPointerLock(false);
                    }
                    input.SetMovement(Point2.Zero);
                    Mouse.m_lastMousePosition = null;
                }
                else {
                    if (!m_pointerCaptureRequested) {
                        m_pointerCaptureRequested = true;
                        BrowserInterop.SetNeedPointerLock(true);
                    }
                    if (Mouse.m_lastMousePosition.HasValue) {
                        input.SetMovement(Point2.Round(m_queuedMouseMovement.X, m_queuedMouseMovement.Y));
                    }
                    Mouse.m_lastMousePosition = m_currentMousePosition;
                }
            }
            else {
                Mouse.m_lastMousePosition = null;
            }
            m_queuedMouseMovement = Vector2.Zero;
            input.SetWheel((int)MathUtils.Round(m_queuedMouseWheelMovementX) * 120, (int)MathUtils.Round(m_queuedMouseWheelMovement) * 120);
            m_queuedMouseWheelMovement = 0f;
            m_queuedMouseWheelMovementX = 0f;
        }

        public void Dispose() { }
    }
}
