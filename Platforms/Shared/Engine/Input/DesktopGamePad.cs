using System.Runtime.CompilerServices;
using Silk.NET.Input;

namespace Engine.Input {
    sealed class DesktopGamePad : IGamePadBackend {
        IReadOnlyList<IGamepad> m_gamepads;
        IReadOnlyList<IJoystick> m_joysticks;

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => GamePad.SetBackend(new DesktopGamePad());
#pragma warning restore CA2255

        public void Initialize() {
            m_gamepads = SilkWindowHost.Instance.InputContext?.Gamepads;
            m_joysticks = SilkWindowHost.Instance.InputContext?.Joysticks;
        }

        public void Dispose() {
            m_gamepads = null;
            m_joysticks = null;
        }

        IJoystick FindJoystickForGamepad(IGamepad gamepad) {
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

        static void UpdateDpadFromJoystick(GamePad.InputSink input, int slot, IJoystick joystick) {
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
                        input.SetButton(slot, GamePadButton.DPadLeft, true);
                        break;
                    case Position2D.Right:
                    case Position2D.UpRight:
                    case Position2D.DownRight:
                        input.SetButton(slot, GamePadButton.DPadRight, true);
                        break;
                }
                switch (hat.Position) {
                    case Position2D.Up:
                    case Position2D.UpLeft:
                    case Position2D.UpRight:
                        input.SetButton(slot, GamePadButton.DPadUp, true);
                        break;
                    case Position2D.Down:
                    case Position2D.DownLeft:
                    case Position2D.DownRight:
                        input.SetButton(slot, GamePadButton.DPadDown, true);
                        break;
                }
            }
        }

        public void Poll(GamePad.InputSink input) {
            if (m_gamepads == null) {
                return;
            }
            for (int padIndex = 0; padIndex < input.SlotCount; padIndex++) {
                IGamepad gamepad = padIndex < m_gamepads.Count ? m_gamepads[padIndex] : null;
                bool connected = gamepad?.IsConnected == true;
                input.SetConnectionState(padIndex, connected);
                if (!connected || !Window.IsActive) {
                    continue;
                }
                // 部分未配置映射的手柄仍能报告按钮、摇杆或方向帽。
                input.ClearButtons(padIndex);
                IReadOnlyList<Thumbstick> thumbsticks = gamepad.Thumbsticks;
                IReadOnlyList<Trigger> triggers = gamepad.Triggers;
                input.SetAnalogState(padIndex, ReadStick(thumbsticks, 0), ReadStick(thumbsticks, 1),
                    new Vector2(triggers.Count > 0 ? triggers[0].Position : 0f, triggers.Count > 1 ? triggers[1].Position : 0f));
                IReadOnlyList<Button> buttons = gamepad.Buttons;
                for (int i = 0; i < buttons.Count; i++) {
                    Button button = buttons[i];
                    GamePadButton translated = button.Name switch {
                        ButtonName.A => GamePadButton.A,
                        ButtonName.B => GamePadButton.B,
                        ButtonName.X => GamePadButton.X,
                        ButtonName.Y => GamePadButton.Y,
                        ButtonName.Back => GamePadButton.Back,
                        ButtonName.Start => GamePadButton.Start,
                        ButtonName.LeftStick => GamePadButton.LeftThumb,
                        ButtonName.RightStick => GamePadButton.RightThumb,
                        ButtonName.LeftBumper => GamePadButton.LeftShoulder,
                        ButtonName.RightBumper => GamePadButton.RightShoulder,
                        ButtonName.DPadLeft => GamePadButton.DPadLeft,
                        ButtonName.DPadRight => GamePadButton.DPadRight,
                        ButtonName.DPadUp => GamePadButton.DPadUp,
                        ButtonName.DPadDown => GamePadButton.DPadDown,
                        _ => GamePadButton.Null
                    };
                    if (translated != GamePadButton.Null) {
                        input.SetButton(padIndex, translated, button.Pressed);
                    }
                }
                // 部分后端通过摇杆方向帽报告方向键。
                UpdateDpadFromJoystick(input, padIndex, FindJoystickForGamepad(gamepad));
            }
        }

        static Vector2 ReadStick(IReadOnlyList<Thumbstick> sticks, int index) =>
            index < sticks.Count ? new Vector2(sticks[index].X, -sticks[index].Y) : Vector2.Zero;
    }
}
