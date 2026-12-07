using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Android.Views;
#pragma warning disable CA1416

namespace Engine.Input {
    public static partial class Touch {
        internal static void HandleTouchEvent(MotionEvent motion) => AndroidTouch.EnqueueMotion(motion);
    }

    internal static class AndroidTouch {
        enum TouchAction { Pressed, Moved, Released }

        readonly record struct TouchInfo(int PointerId, Vector2 Position, TouchAction Action);

        static readonly ConcurrentQueue<TouchInfo> m_cachedTouchEvents = new();

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => Touch.SetPoll(Poll);
#pragma warning restore CA2255

        internal static void EnqueueMotion(MotionEvent motion) {
            switch (motion.ActionMasked) {
                case MotionEventActions.Down:
                case MotionEventActions.PointerDown:
                    QueueTouch(motion, motion.ActionIndex, TouchAction.Pressed);
                    break;
                case MotionEventActions.Move:
                    for (int i = 0; i < motion.PointerCount; i++) {
                        QueueTouch(motion, i, TouchAction.Moved);
                    }
                    break;
                case MotionEventActions.Up:
                case MotionEventActions.PointerUp:
                    QueueTouch(motion, motion.ActionIndex, TouchAction.Released);
                    break;
                case MotionEventActions.Cancel:
                    for (int i = 0; i < motion.PointerCount; i++) {
                        QueueTouch(motion, i, TouchAction.Released);
                    }
                    break;
                case MotionEventActions.Outside:
                    if (motion.PointerCount > 0) {
                        QueueTouch(motion, motion.ActionIndex, TouchAction.Released);
                    }
                    break;
            }
        }

        static void QueueTouch(MotionEvent motion, int index, TouchAction action) => m_cachedTouchEvents.Enqueue(
            new TouchInfo(motion.GetPointerId(index), new Vector2(motion.GetX(index), motion.GetY(index)), action)
        );

        static void Poll() {
            while (m_cachedTouchEvents.TryDequeue(out TouchInfo touchInfo)) {
                switch (touchInfo.Action) {
                    case TouchAction.Pressed: Touch.ProcessTouchPressed(touchInfo.PointerId, touchInfo.Position); break;
                    case TouchAction.Moved: Touch.ProcessTouchMoved(touchInfo.PointerId, touchInfo.Position); break;
                    case TouchAction.Released: Touch.ProcessTouchReleased(touchInfo.PointerId, touchInfo.Position); break;
                }
            }
        }
    }
}
