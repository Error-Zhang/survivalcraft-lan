using Engine;
using Engine.Input;

namespace Game {
    public class TouchInputWidget : Widget {
        public int? m_touchId;

        public Vector2 m_touchLastPosition;

        public Vector2 m_touchOrigin;

        public Vector2 m_touchOriginLimited;

        public bool m_touchMoved;

        public double m_touchTime;

        public int m_touchFrameIndex;

        public TouchInput? m_touchInput;

        public float m_radius = 30f;

        public float Radius {
            get => m_radius;
            set => m_radius = MathUtils.Max(value, 1f);
        }

        public TouchInput? TouchInput {
            get {
                if (IsEnabledGlobal && IsVisibleGlobal) {
                    return m_touchInput;
                }
                return null;
            }
        }

        public override void Update() => ProcessTouchLocations(Input.TouchLocations, Time.FrameStartTime, Time.FrameIndex);

        internal void ProcessTouchLocations(ReadOnlyList<TouchLocation> touches, double time, int frame) {
            m_touchInput = null;
            if (m_touchId is int activeContact) {
                foreach (TouchLocation touch in touches) {
                    if (touch.Id != activeContact) {
                        continue;
                    }
                    UpdateActiveContact(touch, time, frame);
                    if (m_touchId.HasValue) {
                        return;
                    }
                    break;
                }
                // 焦点丢失或输入清空时可能没有对应的释放事件。
                m_touchId = null;
            }

            foreach (TouchLocation touch in touches) {
                if (touch.State == TouchLocationState.Pressed && HitTestGlobal(touch.Position) == this) {
                    m_touchId = touch.Id;
                    m_touchLastPosition = touch.Position;
                    m_touchOrigin = touch.Position;
                    m_touchOriginLimited = touch.Position;
                    m_touchTime = time;
                    m_touchFrameIndex = frame;
                    m_touchMoved = false;
                    return;
                }
            }
        }

        void UpdateActiveContact(TouchLocation touch, double time, int frame) {
            float duration = (float)(time - m_touchTime);
            Vector2 totalMove = touch.Position - m_touchOrigin;
            float threshold = SettingsManager.MinimumDragDistance * GlobalScale;
            if (touch.State == TouchLocationState.Released) {
                if (!m_touchMoved && duration <= SettingsManager.MinimumHoldDuration && totalMove.LengthSquared() < threshold * threshold) {
                    TouchInput tap = default;
                    tap.ContactId = touch.Id;
                    tap.InputType = TouchInputType.Tap;
                    tap.Position = touch.Position;
                    tap.Duration = duration;
                    tap.DurationFrames = frame - m_touchFrameIndex;
                    m_touchInput = tap;
                }
                m_touchId = null;
                return;
            }
            if (touch.State != TouchLocationState.Moved) {
                return;
            }

            m_touchMoved |= totalMove.LengthSquared() > threshold * threshold;
            Vector2 limitedMove = touch.Position - m_touchOriginLimited;
            TouchInput input = default;
            input.ContactId = touch.Id;
            input.InputType = m_touchMoved ? TouchInputType.Move : TouchInputType.Hold;
            input.Position = touch.Position;
            input.Duration = duration;
            input.DurationFrames = frame - m_touchFrameIndex;
            input.Move = touch.Position - m_touchLastPosition;
            input.TotalMove = totalMove;
            input.TotalMoveLimited = limitedMove;
            m_touchInput = input;
            m_touchOriginLimited = touch.Position - new Vector2(
                Math.Clamp(limitedMove.X, -m_radius, m_radius), Math.Clamp(limitedMove.Y, -m_radius, m_radius));
            m_touchLastPosition = touch.Position;
        }

        public override void UpdateCeases() {
            m_touchInput = null;
            m_touchId = null;
            m_touchMoved = false;
            base.UpdateCeases();
        }
    }
}
