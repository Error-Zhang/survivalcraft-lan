using System.Collections.Concurrent;
using Android.Views;
#pragma warning disable CA1416

namespace Engine.Input {
    public static partial class GamePad {
        readonly record struct KeyInfo(int DeviceId, GamePadButton Button, bool Pressed);
        readonly record struct MotionInfo(int DeviceId, Vector2 Left, Vector2 Right, Vector2 Triggers, Vector2 Hat);

        static readonly Dictionary<int, int> m_deviceToIndex = [];
        static readonly List<int> m_removedDeviceIds = [];
        static readonly ConcurrentQueue<KeyInfo> m_keyEvents = new();
        static readonly ConcurrentQueue<MotionInfo> m_motionEvents = new();
        static readonly bool[,] m_dpadFromKeys = new bool[4, 4];
        static readonly bool[,] m_dpadFromHat = new bool[4, 4];

        public static void HandleKeyEvent(KeyEvent e) {
            if (TranslateKey(e.KeyCode) is GamePadButton button) {
                m_keyEvents.Enqueue(new(e.DeviceId, button, e.Action == KeyEventActions.Down));
            }
        }

        internal static void HandleMotionEvent(MotionEvent e) {
            m_motionEvents.Enqueue(new(
                e.DeviceId,
                new Vector2(e.GetAxisValue(Axis.X), -e.GetAxisValue(Axis.Y)),
                new Vector2(e.GetAxisValue(Axis.Z), -e.GetAxisValue(Axis.Rz)),
                new Vector2(
                    MathF.Max(e.GetAxisValue(Axis.Ltrigger), e.GetAxisValue(Axis.Brake)),
                    MathF.Max(e.GetAxisValue(Axis.Rtrigger), e.GetAxisValue(Axis.Gas))
                ),
                new Vector2(e.GetAxisValue(Axis.HatX), e.GetAxisValue(Axis.HatY))
            ));
        }

        static partial void ReadPlatformGamePads() {
            if (Time.PeriodicEvent(2.0, 0.0)) {
                m_removedDeviceIds.Clear();
                foreach (int deviceId in m_deviceToIndex.Keys) {
                    if (InputDevice.GetDevice(deviceId) == null) {
                        m_removedDeviceIds.Add(deviceId);
                    }
                }
                foreach (int deviceId in m_removedDeviceIds) {
                    int index = m_deviceToIndex[deviceId];
                    m_deviceToIndex.Remove(deviceId);
                    SetConnectionState(index, false);
                    for (int direction = 0; direction < 4; direction++) {
                        m_dpadFromKeys[index, direction] = false;
                        m_dpadFromHat[index, direction] = false;
                    }
                }
            }

            // 设备编号只在游戏线程映射一次，UI 回调只提交原始样本。
            while (m_keyEvents.TryDequeue(out KeyInfo input)) {
                int index = GetDeviceSlot(input.DeviceId);
                if (index >= 0) {
                    ApplyKey(index, input.Button, input.Pressed);
                }
            }
            while (m_motionEvents.TryDequeue(out MotionInfo motion)) {
                int index = GetDeviceSlot(motion.DeviceId);
                if (index >= 0) {
                    ApplyMotion(index, motion);
                }
            }
        }

        static partial void DisposePlatformGamePads() {
            m_deviceToIndex.Clear();
            m_removedDeviceIds.Clear();
            m_keyEvents.Clear();
            m_motionEvents.Clear();
            Array.Clear(m_dpadFromKeys);
            Array.Clear(m_dpadFromHat);
        }

        static int GetDeviceSlot(int deviceId) {
            if (m_deviceToIndex.TryGetValue(deviceId, out int index)) {
                return index;
            }
            if (InputDevice.GetDevice(deviceId) == null) {
                return -1;
            }
            for (int i = 0; i < m_states.Length; i++) {
                if (!m_states[i].IsConnected) {
                    m_deviceToIndex.Add(deviceId, i);
                    SetConnectionState(i, true);
                    return i;
                }
            }
            return -1;
        }

        static void ApplyKey(int index, GamePadButton button, bool pressed) {
            State state = m_states[index];
            if (button is >= GamePadButton.DPadLeft and <= GamePadButton.DPadDown) {
                int direction = (int)button - (int)GamePadButton.DPadLeft;
                m_dpadFromKeys[index, direction] = pressed;
                UpdateDpad(index, direction);
                return;
            }
            state.Buttons[(int)button] = pressed;
            if (button == GamePadButton.LeftShoulder) {
                state.Triggers[(int)GamePadTrigger.Left] = pressed ? 1f : 0f;
            }
            else if (button == GamePadButton.RightShoulder) {
                state.Triggers[(int)GamePadTrigger.Right] = pressed ? 1f : 0f;
            }
        }

        static void ApplyMotion(int index, MotionInfo motion) {
            State state = m_states[index];
            state.Sticks[0] = motion.Left;
            state.Sticks[1] = motion.Right;
            state.Triggers[0] = motion.Triggers.X;
            state.Triggers[1] = motion.Triggers.Y;
            m_dpadFromHat[index, 0] = motion.Hat.X < -0.5f;
            m_dpadFromHat[index, 1] = motion.Hat.Y < -0.5f;
            m_dpadFromHat[index, 2] = motion.Hat.X > 0.5f;
            m_dpadFromHat[index, 3] = motion.Hat.Y > 0.5f;
            for (int direction = 0; direction < 4; direction++) {
                UpdateDpad(index, direction);
            }
        }

        static void UpdateDpad(int index, int direction) {
            m_states[index].Buttons[(int)GamePadButton.DPadLeft + direction] =
                m_dpadFromKeys[index, direction] || m_dpadFromHat[index, direction];
        }

        static GamePadButton? TranslateKey(Keycode keyCode) => keyCode switch {
            Keycode.ButtonA => GamePadButton.A,
            Keycode.ButtonB => GamePadButton.B,
            Keycode.ButtonX => GamePadButton.X,
            Keycode.ButtonY => GamePadButton.Y,
            Keycode.Back => GamePadButton.Back,
            Keycode.ButtonL1 => GamePadButton.LeftShoulder,
            Keycode.ButtonR1 => GamePadButton.RightShoulder,
            Keycode.ButtonThumbl => GamePadButton.LeftThumb,
            Keycode.ButtonThumbr => GamePadButton.RightThumb,
            Keycode.DpadLeft => GamePadButton.DPadLeft,
            Keycode.DpadRight => GamePadButton.DPadRight,
            Keycode.DpadUp => GamePadButton.DPadUp,
            Keycode.DpadDown => GamePadButton.DPadDown,
            Keycode.ButtonSelect => GamePadButton.Back,
            Keycode.ButtonStart => GamePadButton.Start,
            _ => null
        };
    }
}
