using Engine;
using Engine.Input;

namespace Game {
    public partial class ComponentInput {
        public virtual void UpdateInputFromMouseAndKeyboard(WidgetInput input) {
            Vector3 viewPosition = m_componentPlayer.GameWidget.ActiveCamera.ViewPosition;
            Vector3 viewDirection = m_componentPlayer.GameWidget.ActiveCamera.ViewDirection;
            if (m_componentGui.ModalPanelWidget != null
                || HasOpenDialogs) {
                if (!input.IsMouseCursorVisible) {
                    input.IsMouseCursorVisible = true;
                    ViewWidget viewWidget = m_componentPlayer.ViewWidget;
                    SetMousePositionInNextFrame = viewWidget.WidgetToScreen(viewWidget.ActualSize / 2f);
                }
                else if (SetMousePositionInNextFrame.HasValue
                    && input.MousePosition.HasValue) {
                    if (!input.IsPadCursorVisible) {
                        input.MousePosition = SetMousePositionInNextFrame.Value;
                    }
                    SetMousePositionInNextFrame = null;
                }
            }
            else {
                input.IsMouseCursorVisible = false;
                Vector2 zero = Vector2.Zero;
                int num = 0;
                if (Window.IsActive
                    && Time.FrameDuration > 0f) {
                    Point2 mouseMovement = input.MouseMovement;
                    int mouseWheelMovement = input.MouseWheelMovement;
                    float num2 = MathF.Pow(1.4f, 10f * (SettingsManager.LookSensitivity - 0.5f));
                    zero.X = 0.02f * num2 * mouseMovement.X / Time.FrameDuration / 60f;
                    zero.Y = -0.02f * num2 * mouseMovement.Y / Time.FrameDuration / 60f;
                    num = mouseWheelMovement / 120;
                    if (mouseMovement != Point2.Zero) {
                        IsControlledByTouch = false;
                    }
                }
                Vector3 vector = default;
                vector += -Vector3.UnitX * (input.IsKeyOrMouseDown("MoveLeft") ? 1 : 0);
                vector += Vector3.UnitX * (input.IsKeyOrMouseDown("MoveRight") ? 1 : 0);
                vector += Vector3.UnitY * (input.IsKeyOrMouseDown("MoveUp") ? 1 : 0);
                vector += -Vector3.UnitY * (input.IsKeyOrMouseDown("MoveDown") ? 1 : 0);
                vector += -Vector3.UnitZ * (input.IsKeyOrMouseDown("MoveBack") ? 1 : 0);
                vector += Vector3.UnitZ * (input.IsKeyOrMouseDown("MoveFront") ? 1 : 0);
                m_playerInput.Look += new Vector2(Math.Clamp(zero.X, -15f, 15f), Math.Clamp(zero.Y, -15f, 15f));
                m_playerInput.Move += vector;
                m_playerInput.CrouchMove += vector;
                m_playerInput.Jump |= input.IsKeyOrMouseDownOnce("Jump");
                m_playerInput.ScrollInventory -= num;
                m_playerInput.Dig = input.IsKeyOrMouseDown("Dig") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Dig;
                m_playerInput.Hit = input.IsKeyOrMouseDownOnce("Hit") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Hit;
                m_playerInput.HeldAttackViewRay = new Ray3(viewPosition, viewDirection);
                m_playerInput.IsAttackHeld |= input.IsKeyOrMouseDown("Hit");
                m_playerInput.Aim = input.IsKeyOrMouseDown("Aim") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Aim;
                m_playerInput.Interact = input.IsKeyOrMouseDownOnce("Interact") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Interact;
                m_playerInput.ToggleCrouch |= input.IsKeyOrMouseDownOnce("ToggleCrouch");
                m_playerInput.ToggleMount |= input.IsKeyOrMouseDownOnce("ToggleMount");
                m_playerInput.ToggleCreativeFly |= input.IsKeyOrMouseDownOnce("ToggleFly");
                m_playerInput.PickBlockType = input.IsKeyOrMouseDownOnce("PickBlockType")
                    ? new Ray3(viewPosition, viewDirection)
                    : m_playerInput.PickBlockType;
            }
            if (!HasOpenDialogs && AllowHandleInput) {
                m_playerInput.ToggleInventory |= input.IsKeyOrMouseDownOnce("ToggleInventory");
                m_playerInput.ToggleClothing |= input.IsKeyOrMouseDownOnce("ToggleClothing");
                m_playerInput.TakeScreenshot |= input.IsKeyOrMouseDownOnce("TakeScreenshot");
                m_playerInput.SwitchCameraMode |= input.IsKeyOrMouseDownOnce("SwitchCameraMode");
                m_playerInput.TimeOfDay |= input.IsKeyOrMouseDownOnce("TimeOfDay");
                m_playerInput.Lighting |= input.IsKeyOrMouseDownOnce("Lightning");
                m_playerInput.Precipitation |= input.IsKeyOrMouseDownOnce("Precipitation");
                m_playerInput.Fog |= input.IsKeyOrMouseDownOnce("Fog");
                m_playerInput.Drop |= input.IsKeyOrMouseDownOnce("Drop");
                m_playerInput.EditItem |= input.IsKeyOrMouseDownOnce("EditItem");
                m_playerInput.KeyboardHelp |= input.IsKeyOrMouseDownOnce("KeyboardHelp");
                if (input.IsKeyDownOnce(Key.Number1)) {
                    m_playerInput.SelectInventorySlot = 0;
                }
                if (input.IsKeyDownOnce(Key.Number2)) {
                    m_playerInput.SelectInventorySlot = 1;
                }
                if (input.IsKeyDownOnce(Key.Number3)) {
                    m_playerInput.SelectInventorySlot = 2;
                }
                if (input.IsKeyDownOnce(Key.Number4)) {
                    m_playerInput.SelectInventorySlot = 3;
                }
                if (input.IsKeyDownOnce(Key.Number5)) {
                    m_playerInput.SelectInventorySlot = 4;
                }
                if (input.IsKeyDownOnce(Key.Number6)) {
                    m_playerInput.SelectInventorySlot = 5;
                }
                if (input.IsKeyDownOnce(Key.Number7)) {
                    m_playerInput.SelectInventorySlot = 6;
                }
                if (input.IsKeyDownOnce(Key.Number8)) {
                    m_playerInput.SelectInventorySlot = 7;
                }
                if (input.IsKeyDownOnce(Key.Number9)) {
                    m_playerInput.SelectInventorySlot = 8;
                }
                if (input.IsKeyDownOnce(Key.Number0)) {
                    m_playerInput.SelectInventorySlot = 9;
                }
            }
            ModsManager.HookAction(
                "UpdateInput",
                loader => {
                    loader.UpdateInput(this, input);
                    return false;
                }
            );
        }

        public virtual void UpdateInputFromGamepad(WidgetInput input) {
            Vector3 viewPosition = m_componentPlayer.GameWidget.ActiveCamera.ViewPosition;
            Vector3 viewDirection = m_componentPlayer.GameWidget.ActiveCamera.ViewDirection;
            if (m_componentGui.ModalPanelWidget != null
                || HasOpenDialogs) {
                if (!input.IsPadCursorVisible) {
                    ViewWidget viewWidget = m_componentPlayer.ViewWidget;
                    Vector2 padCursorPosition = viewWidget.WidgetToScreen(viewWidget.ActualSize / 2f);
                    input.IsPadCursorVisible = true;
                    input.PadCursorPosition = padCursorPosition;
                }
            }
            else {
                input.IsPadCursorVisible = false;
                Vector3 zero = Vector3.Zero;
                Vector2 padStickPosition = input.GetPadStickPosition(GamePadStick.Left, SettingsManager.GamepadDeadZone);
                Vector2 padStickPosition2 = input.GetPadStickPosition(GamePadStick.Right, SettingsManager.GamepadDeadZone);
                float num = MathF.Pow(1.4f, 10f * (SettingsManager.LookSensitivity - 0.5f));
                zero += new Vector3(2f * padStickPosition.X, 0f, 2f * padStickPosition.Y);
                zero += Vector3.UnitY * (input.IsGamepadDown("MoveUp") ? 1 : 0);
                zero += -Vector3.UnitY * (input.IsGamepadDown("MoveDown") ? 1 : 0);
                m_playerInput.Move += zero;
                m_playerInput.CrouchMove += zero;
                m_playerInput.Look += 0.75f * num * padStickPosition2 * MathF.Pow(padStickPosition2.LengthSquared(), 0.25f);
                m_playerInput.Jump |= input.IsGamepadDownOnce("Jump");
                m_playerInput.Dig = input.IsGamepadDown("Dig") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Dig;
                m_playerInput.Hit = input.IsGamepadDownOnce("Hit") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Hit;
                m_playerInput.HeldAttackViewRay = new Ray3(viewPosition, viewDirection);
                m_playerInput.IsAttackHeld |= input.IsGamepadDown("Hit");
                m_playerInput.Aim = input.IsGamepadDown("Aim") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Aim;
                m_playerInput.Interact = input.IsGamepadDownOnce("Interact") ? new Ray3(viewPosition, viewDirection) : m_playerInput.Interact;
                m_playerInput.ToggleMount |= input.IsGamepadDownOnce("ToggleMount");
                m_playerInput.ToggleCrouch |= input.IsGamepadDownOnce("ToggleCrouch");
                m_playerInput.PickBlockType = input.IsGamepadDownOnce("PickBlockType")
                    ? new Ray3(viewPosition, viewDirection)
                    : m_playerInput.PickBlockType;
                if (input.IsPadButtonDownRepeat(GamePadButton.DPadLeft)) {
                    m_playerInput.ScrollInventory--;
                }
                if (input.IsPadButtonDownRepeat(GamePadButton.DPadRight)) {
                    m_playerInput.ScrollInventory++;
                }
                if (padStickPosition != Vector2.Zero
                    || padStickPosition2 != Vector2.Zero) {
                    IsControlledByTouch = false;
                }
            }
            if (!HasOpenDialogs && AllowHandleInput) {
                m_playerInput.ToggleInventory |= input.IsGamepadDownOnce("ToggleInventory");
                m_playerInput.ToggleClothing |= input.IsGamepadDownOnce("ToggleClothing");
                m_playerInput.TakeScreenshot |= input.IsGamepadDownOnce("TakeScreenshot");
                m_playerInput.Drop |= input.IsGamepadDownOnce("Drop");
                m_playerInput.GamepadHelp |= input.IsGamepadDownOnce("GamepadHelp");
                if (m_componentGui.ModalPanelWidget == null) {//避免查看背包时使用十字键翻页时触发一些不该触发的功能
                    m_playerInput.SwitchCameraMode |= input.IsGamepadDownOnce("SwitchCameraMode");
                    m_playerInput.TimeOfDay |= input.IsGamepadDownOnce("TimeOfDay");
                    m_playerInput.Lighting |= input.IsGamepadDownOnce("Lightning");
                    m_playerInput.Precipitation |= input.IsGamepadDownOnce("Precipitation");
                    m_playerInput.Fog |= input.IsGamepadDownOnce("Fog");
                    m_playerInput.EditItem |= input.IsGamepadDownOnce("EditItem");
                }
            }
        }
    }
}
