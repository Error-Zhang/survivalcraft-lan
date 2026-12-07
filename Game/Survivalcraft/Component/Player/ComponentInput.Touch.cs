using Engine;
using Engine.Input;

namespace Game {
    public partial class ComponentInput {
        public virtual void UpdateInputFromWidgets(WidgetInput input) {
            float num = MathF.Pow(1.25f, 10f * (SettingsManager.MoveSensitivity - 0.5f));
            float num2 = MathF.Pow(1.25f, 10f * (SettingsManager.LookSensitivity - 0.5f));
            float num3 = Math.Clamp(m_subsystemTime.GameTimeDelta, 0f, 0.1f);
            ViewWidget viewWidget = m_componentPlayer.ViewWidget;
            if (m_componentGui.MoveWidget != null) {
                m_componentGui.MoveWidget.Radius = 30f / num * m_componentGui.MoveWidget.GlobalScale;
            }
            if (m_componentGui.ModalPanelWidget != null || !(m_subsystemTime.GameTimeFactor > 0f) || !(num3 > 0f)) {
                UpdateViewHold(null);
                return;
            }

            TouchInput? viewTouch = m_componentGui.ViewWidget?.TouchInput;
            bool digging = UpdateViewHold(viewTouch);
            if (viewTouch is TouchInput touch) {
                IsControlledByTouch = true;
                LookControlMode lookMode = SettingsManager.LookControlMode;
                if (touch.InputType == TouchInputType.Move && lookMode is LookControlMode.EntireScreen or LookControlMode.SplitTouch) {
                    Vector2 movement = Vector2.TransformNormal(touch.Move, m_componentGui.ViewWidget.InvertedGlobalTransform);
                    m_playerInput.Look += num2 / num3 * new Vector2(0.0006f, -0.0006f) * movement * MathF.Pow(movement.LengthSquared(), 0.125f);
                }
                if (touch.InputType == TouchInputType.Tap || digging) {
                    Camera camera = m_componentPlayer.GameWidget.ActiveCamera;
                    Vector3 cameraPosition = camera.ViewPosition;
                    Vector3 direction = lookMode == LookControlMode.SplitTouch ? camera.ViewDirection : ViewTouchDirection(camera, touch.Position);
                    Ray3 ray = new(cameraPosition, direction);
                    if (touch.InputType == TouchInputType.Tap) {
                        m_playerInput.Interact = ray;
                        m_playerInput.Hit = ray;
                    }
                    else {
                        Vector2 aimOffset = new(SettingsManager.LeftHandedLayout ? 96f : -96f, -96f);
                        aimOffset = Vector2.TransformNormal(aimOffset, input.Widget.GlobalTransform);
                        m_playerInput.Dig = ray;
                        m_playerInput.Aim = new Ray3(cameraPosition, ViewTouchDirection(camera, touch.Position + aimOffset));
                    }
                }
            }
            if (m_componentGui.MoveWidget != null
                && m_componentGui.MoveWidget.TouchInput.HasValue) {
                IsControlledByTouch = true;
                float radius = m_componentGui.MoveWidget.Radius;
                TouchInput value2 = m_componentGui.MoveWidget.TouchInput.Value;
                if (value2.InputType == TouchInputType.Tap) {
                    m_playerInput.Jump = true;
                }
                else if (value2.InputType == TouchInputType.Move
                    || value2.InputType == TouchInputType.Hold) {
                    Vector2 v3 = Vector2.TransformNormal(value2.Move, m_componentGui.ViewWidget.InvertedGlobalTransform);
                    Vector2 vector2 = num / num3 * new Vector2(0.003f, -0.003f) * v3 * MathF.Pow(v3.LengthSquared(), 0.175f);
                    m_playerInput.CrouchMove.X += vector2.X;
                    m_playerInput.CrouchMove.Z += vector2.Y;
                    Vector2 vector3 = Vector2.TransformNormal(value2.TotalMoveLimited, m_componentGui.ViewWidget.InvertedGlobalTransform);
                    m_playerInput.Move.X += ProcessInputValue(vector3.X * viewWidget.GlobalScale, 0.2f * radius, radius);
                    m_playerInput.Move.Z += ProcessInputValue((0f - vector3.Y) * viewWidget.GlobalScale, 0.2f * radius, radius);
                }
            }
            if (m_componentGui.MoveRoseWidget != null) {
                if (m_componentGui.MoveRoseWidget.Direction != Vector3.Zero
                    || m_componentGui.MoveRoseWidget.Jump) {
                    IsControlledByTouch = true;
                }
                m_playerInput.Move += m_componentGui.MoveRoseWidget.Direction;
                m_playerInput.CrouchMove += m_componentGui.MoveRoseWidget.Direction;
                m_playerInput.Jump |= m_componentGui.MoveRoseWidget.Jump;
            }
            if (m_componentGui.LookWidget != null
                && m_componentGui.LookWidget.TouchInput.HasValue) {
                IsControlledByTouch = true;
                TouchInput value3 = m_componentGui.LookWidget.TouchInput.Value;
                if (value3.InputType == TouchInputType.Tap) {
                    m_playerInput.Jump = true;
                }
                else if (value3.InputType == TouchInputType.Move) {
                    Vector2 v4 = Vector2.TransformNormal(value3.Move, m_componentGui.ViewWidget.InvertedGlobalTransform);
                    Vector2 vector4 = num2 / num3 * new Vector2(0.0006f, -0.0006f) * v4 * MathF.Pow(v4.LengthSquared(), 0.125f);
                    m_playerInput.Look += vector4;
                }
            }
        }

        bool m_viewHoldStarted;
        int? m_viewHoldContactId;

        internal bool UpdateViewHold(TouchInput? input) {
            if (input is TouchInput touch) {
                if (touch.InputType == TouchInputType.Hold && touch.DurationFrames > 1 && touch.Duration > 0.2f) {
                    m_viewHoldStarted = true;
                    m_viewHoldContactId = touch.ContactId;
                    return true;
                }
                if (touch.InputType == TouchInputType.Move && m_viewHoldStarted && m_viewHoldContactId == touch.ContactId) {
                    return true;
                }
            }
            m_viewHoldStarted = false;
            m_viewHoldContactId = null;
            return false;
        }

        static Vector3 ViewTouchDirection(Camera camera, Vector2 position) =>
            Vector3.Normalize(camera.ScreenToWorld(new Vector3(position, 1f), Matrix.Identity) - camera.ViewPosition);
    }
}
