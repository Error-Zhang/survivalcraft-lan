using Silk.NET.Input;

namespace Engine.Input {
    public static partial class GamePad {
        static IReadOnlyList<IGamepad> m_gamepads;
        static IReadOnlyList<IJoystick> m_joysticks;

        static partial void InitializePlatformGamePads() {
            m_gamepads = Window.m_inputContext?.Gamepads;
            m_joysticks = Window.m_inputContext?.Joysticks;
        }

        static partial void DisposePlatformGamePads() {
            m_gamepads = null;
            m_joysticks = null;
        }

        static IJoystick FindJoystickForGamepad(IGamepad gamepad) {
            if (m_joysticks == null) {
                return null;
            }
            // GLFW 会在两个列表中报告同一手柄，优先用设备编号匹配，设备编号不一致时用名称。
            for (int i = 0; i < m_joysticks.Count; i++) {
                IJoystick joystick = m_joysticks[i];
                if (joystick != null
                    && joystick.Index == gamepad.Index
                    && joystick.IsConnected) {
                    return joystick;
                }
            }
            for (int i = 0; i < m_joysticks.Count; i++) {
                IJoystick joystick = m_joysticks[i];
                if (joystick != null
                    && joystick.Name == gamepad.Name
                    && joystick.IsConnected) {
                    return joystick;
                }
            }
            return null;
        }

        static void UpdateDpadFromJoystick(State state, IJoystick joystick) {
            if (joystick == null) {
                return;
            }
            IReadOnlyList<Hat> hats = joystick.Hats;
            for (int i = 0; i < hats.Count; i++) {
                Hat hat = hats[i];
                switch (hat.Position) {
                    case Position2D.Left:
                    case Position2D.UpLeft:
                    case Position2D.DownLeft:
                        state.Buttons[(int)GamePadButton.DPadLeft] = true;
                        break;
                    case Position2D.Right:
                    case Position2D.UpRight:
                    case Position2D.DownRight:
                        state.Buttons[(int)GamePadButton.DPadRight] = true;
                        break;
                }
                switch (hat.Position) {
                    case Position2D.Up:
                    case Position2D.UpLeft:
                    case Position2D.UpRight:
                        state.Buttons[(int)GamePadButton.DPadUp] = true;
                        break;
                    case Position2D.Down:
                    case Position2D.DownLeft:
                    case Position2D.DownRight:
                        state.Buttons[(int)GamePadButton.DPadDown] = true;
                        break;
                }
            }
        }

        static partial void ReadPlatformGamePads() {
            if (m_gamepads == null) {
                return;
            }
            for (int padIndex = 0; padIndex < m_states.Length; padIndex++) {
                IGamepad gamepad = padIndex < m_gamepads.Count ? m_gamepads[padIndex] : null;
                bool connected = gamepad?.IsConnected == true;
                SetConnectionState(padIndex, connected);
                if (!connected || !Window.IsActive) {
                    continue;
                }
                State state = m_states[padIndex];
                // 部分未配置映射的手柄仍能报告按钮、摇杆或方向帽。
                Array.Clear(state.Buttons);
                IReadOnlyList<Thumbstick> thumbsticks = gamepad.Thumbsticks;
                for (int i = 0; i < state.Sticks.Length; i++) {
                    state.Sticks[i] = i < thumbsticks.Count
                        ? new Vector2(thumbsticks[i].X, -thumbsticks[i].Y)
                        : Vector2.Zero;
                }
                IReadOnlyList<Trigger> triggers = gamepad.Triggers;
                for (int i = 0; i < state.Triggers.Length; i++) {
                    state.Triggers[i] = i < triggers.Count ? triggers[i].Position : 0f;
                }
                IReadOnlyList<Button> buttons = gamepad.Buttons;
                for (int i = 0; i < buttons.Count; i++) {
                    Button button = buttons[i];
                    switch (button.Name) {
                        case ButtonName.A: state.Buttons[0] = button.Pressed; break;
                        case ButtonName.B: state.Buttons[1] = button.Pressed; break;
                        case ButtonName.X: state.Buttons[2] = button.Pressed; break;
                        case ButtonName.Y: state.Buttons[3] = button.Pressed; break;
                        case ButtonName.Back: state.Buttons[4] = button.Pressed; break;
                        case ButtonName.Start: state.Buttons[5] = button.Pressed; break;
                        case ButtonName.LeftStick: state.Buttons[6] = button.Pressed; break;
                        case ButtonName.RightStick: state.Buttons[7] = button.Pressed; break;
                        case ButtonName.LeftBumper: state.Buttons[8] = button.Pressed; break;
                        case ButtonName.RightBumper: state.Buttons[9] = button.Pressed; break;
                        case ButtonName.DPadLeft: state.Buttons[10] = button.Pressed; break;
                        case ButtonName.DPadRight: state.Buttons[12] = button.Pressed; break;
                        case ButtonName.DPadUp: state.Buttons[11] = button.Pressed; break;
                        case ButtonName.DPadDown: state.Buttons[13] = button.Pressed; break;
                    }
                }
                // 部分后端通过摇杆方向帽报告方向键。
                UpdateDpadFromJoystick(state, FindJoystickForGamepad(gamepad));
            }
        }
    }
}
