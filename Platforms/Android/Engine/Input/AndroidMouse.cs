using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Android.App;
using Android.OS;
using Android.Views;
#pragma warning disable CA1416

namespace Engine.Input {
    public static partial class Mouse {
        internal static void HandleMotionEvent(MotionEvent motion) => AndroidMouse.Instance.EnqueueMotion(motion);
        public static PointerIconType TranslateCursorType(CursorType cursorType) => AndroidMouse.TranslateCursorType(cursorType);

        public class OnCapturedPointerListener : Java.Lang.Object, View.IOnCapturedPointerListener {
            public bool OnCapturedPointer(View view, MotionEvent e) {
                if (e == null) {
                    return true;
                }
                if ((e.Source & InputSourceType.MouseRelative) == InputSourceType.MouseRelative) {
                    HandleMotionEvent(e);
                }
                return true;
            }
        }
    }

    internal sealed class AndroidMouse : IMouseBackend {
        internal static AndroidMouse Instance { get; } = new();

        private struct MouseButtonInfo {
            public MouseButton Button;
            public bool Press;//true：按下，false: 抬起
            public Point2 Position;

            public MouseButtonInfo(MouseButton button, bool press, Point2 position) {
                Button = button;
                Press = press;
                Position = position;
            }
        }

        readonly ConcurrentQueue<MouseButtonInfo> m_cachedMouseButtonEvents = new();
        Vector2 m_queuedMouseMovement;
        float m_queuedMouseWheelMovement;
        float m_queuedMouseWheelMovementX;
        bool m_pointerCaptureRequested;
        readonly object m_androidMouseLock = new();
        Point2? m_queuedPosition;

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => Mouse.SetBackend(Instance);
#pragma warning restore CA2255

        public void Initialize() {
            if (Build.VERSION.SdkInt >= (BuildVersionCodes)26) {
                SilkWindowHost.Surface?.SetOnCapturedPointerListener(new Mouse.OnCapturedPointerListener());
            }
        }

        public void Poll(Mouse.InputSink input) {
            Vector2 movement;
            Vector2 wheel;
            Point2? position;
            lock (m_androidMouseLock) {
                movement = m_queuedMouseMovement;
                m_queuedMouseMovement = Vector2.Zero;
                wheel = new Vector2(m_queuedMouseWheelMovementX, m_queuedMouseWheelMovement);
                m_queuedMouseWheelMovement = 0f;
                m_queuedMouseWheelMovementX = 0f;
                position = m_queuedPosition;
                m_queuedPosition = null;
            }
            if (position.HasValue) {
                input.SetPhysicalPosition(position.Value);
            }
            if (Mouse.IsMouseVisible) {
                if (m_pointerCaptureRequested) {
                    m_pointerCaptureRequested = false;
                    if (Build.VERSION.SdkInt >= (BuildVersionCodes)26) {
                        SilkWindowHost.Surface?.ReleasePointerCapture();
                    }
                    Mouse.Clear();
                }
                input.SetMovement(Point2.Zero);
                Mouse.m_lastMousePosition = null;
            }
            else {
                if (!m_pointerCaptureRequested) {
                    m_pointerCaptureRequested = true;
                    if (Build.VERSION.SdkInt >= (BuildVersionCodes)26) {
                        SilkWindowHost.Surface?.RequestPointerCapture();
                    }
                }
                if (Mouse.m_lastMousePosition.HasValue) {
                    input.SetMovement(Point2.Round(movement.X, movement.Y));
                }
                //安卓端m_lastMousePosition只用来表示是不是鼠标不可见后的第一帧
                Mouse.m_lastMousePosition = Point2.Zero;
            }
            input.SetWheel((int)MathUtils.Round(wheel.X) * 120, (int)MathUtils.Round(wheel.Y) * 120);
            while (m_cachedMouseButtonEvents.TryDequeue(out MouseButtonInfo buttonInfo)) {
                if (buttonInfo.Press) {
                    Mouse.ProcessMouseDown(buttonInfo.Button, buttonInfo.Position);
                }
                else {
                    Mouse.ProcessMouseUp(buttonInfo.Button, buttonInfo.Position);
                }
            }
        }

        void EnqueueMouseButtonEvent(MouseButton button, bool press, Point2 position) => m_cachedMouseButtonEvents.Enqueue(new MouseButtonInfo(button, press, position));

        internal void EnqueueMotion(MotionEvent e) {
            switch (e.Action) {
                case MotionEventActions.Move: {
                    // Android 会批量投递历史样本。必须合并当前样本，否则会漏掉低报点率设备的大部分移动。
                    Vector2 movement = new(e.GetX(), e.GetY());
                    for (int i = e.HistorySize - 1; i >= 0; i--) {
                        movement += new Vector2(e.GetHistoricalX(i), e.GetHistoricalY(i));
                    }
                    lock (m_androidMouseLock) {
                        m_queuedMouseMovement += movement;
                        m_queuedPosition = Point2.Round(e.GetX(), e.GetY());
                    }
                    break;
                }
                case MotionEventActions.HoverMove:
                    lock (m_androidMouseLock) {
                        m_queuedPosition = Point2.Round(e.GetX(), e.GetY());
                    }
                    break;
                case MotionEventActions.ButtonPress:
                case MotionEventActions.ButtonRelease:
                    if (TranslateMouseButton(e.ActionButton) is MouseButton button) {
                        EnqueueMouseButtonEvent(button, e.Action == MotionEventActions.ButtonPress, Point2.Round(e.GetX(), e.GetY()));
                    }
                    break;
                case MotionEventActions.Scroll: {
                    Vector2 wheel = new(MathUtils.Sign(e.GetAxisValue(Axis.Hscroll)), MathUtils.Sign(e.GetAxisValue(Axis.Vscroll)));
                    for (int i = e.HistorySize - 1; i >= 0; i--) {
                        wheel += new Vector2(MathUtils.Sign(e.GetHistoricalAxisValue(Axis.Hscroll, i)), MathUtils.Sign(e.GetHistoricalAxisValue(Axis.Vscroll, i)));
                    }
                    lock (m_androidMouseLock) {
                        m_queuedMouseWheelMovementX += wheel.X;
                        m_queuedMouseWheelMovement += wheel.Y;
                    }
                    break;
                }
            }
        }

        static MouseButton? TranslateMouseButton(MotionEventButtonState state) => state switch {
            MotionEventButtonState.Primary => MouseButton.Left,
            MotionEventButtonState.Secondary => MouseButton.Right,
            MotionEventButtonState.Tertiary => MouseButton.Middle,
            MotionEventButtonState.Back => MouseButton.Ext1,
            MotionEventButtonState.Forward => MouseButton.Ext2,
            _ => null
        };

        internal static PointerIconType TranslateCursorType(CursorType cursorType) => cursorType switch {
            CursorType.Arrow => PointerIconType.Arrow,
            CursorType.IBeam => PointerIconType.Text,
            CursorType.Crosshair => PointerIconType.Crosshair,
            CursorType.Hand => PointerIconType.Hand,
            CursorType.HResize => PointerIconType.HorizontalDoubleArrow,
            CursorType.VResize => PointerIconType.VerticalDoubleArrow,
            CursorType.NwseResize => PointerIconType.TopLeftDiagonalDoubleArrow,
            CursorType.NeswResize => PointerIconType.TopRightDiagonalDoubleArrow,
            CursorType.ResizeAll => PointerIconType.AllScroll,
            CursorType.NotAllowed => PointerIconType.NoDrop,
            CursorType.Grab => PointerIconType.Grab,
            CursorType.Grabbing => PointerIconType.Grabbing,
            _ => PointerIconType.Default
        };

        public void SetCursorType(CursorType cursorType) {
            if (Build.VERSION.SdkInt >= (BuildVersionCodes)24) {
                SilkWindowHost.Surface?.PointerIcon = PointerIcon.GetSystemIcon(Application.Context, TranslateCursorType(cursorType));
            }
        }

        public void Dispose() { }
    }
}
