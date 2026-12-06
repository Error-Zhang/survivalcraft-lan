using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Android.Views;
#pragma warning disable CA1416

namespace Engine.Input {
    public static partial class GamePad {
        public static void HandleKeyEvent(KeyEvent e) => AndroidGamePad.Instance.HandleKeyEvent(e);

        internal static void HandleMotionEvent(MotionEvent e) => AndroidGamePad.Instance.HandleMotionEvent(e);
    }

    sealed class AndroidGamePad : IGamePadBackend {
        readonly record struct KeyInfo(int DeviceId, GamePadButton Button, bool Pressed);
        readonly record struct MotionInfo(int DeviceId, Vector2 Left, Vector2 Right, Vector2 Triggers, Vector2 Hat);

        readonly Dictionary<int, int> m_deviceToIndex = [];
        readonly List<int> m_removedDeviceIds = [];
        readonly ConcurrentQueue<KeyInfo> m_keyEvents = new();
        readonly ConcurrentQueue<MotionInfo> m_motionEvents = new();
        readonly bool[,] m_dpadFromKeys = new bool[GamePad.PlatformInput.SlotCount, 4];
        readonly bool[,] m_dpadFromHat = new bool[GamePad.PlatformInput.SlotCount, 4];

        internal static AndroidGamePad Instance { get; } = new();

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => GamePad.SetBackend(Instance);
#pragma warning restore CA2255

        internal void HandleKeyEvent(KeyEvent e) {
            if (TranslateKey(e.KeyCode) is GamePadButton button) {
                m_keyEvents.Enqueue(new(e.DeviceId, button, e.Action == KeyEventActions.Down));
            }
        }

        internal void HandleMotionEvent(MotionEvent e) {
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

        public void Poll(GamePad.InputSink input) {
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
                    input.SetConnectionState(index, false);
                    for (int direction = 0; direction < 4; direction++) {
                        m_dpadFromKeys[index, direction] = false;
                        m_dpadFromHat[index, direction] = false;
                    }
                }
            }

            // 设备编号只在游戏线程映射一次，UI 回调只提交原始样本。
            while (m_keyEvents.TryDequeue(out KeyInfo key)) {
                int index = GetDeviceSlot(input, key.DeviceId);
                if (index >= 0) {
                    ApplyKey(input, index, key.Button, key.Pressed);
                }
            }
            while (m_motionEvents.TryDequeue(out MotionInfo motion)) {
                int index = GetDeviceSlot(input, motion.DeviceId);
                if (index >= 0) {
                    ApplyMotion(input, index, motion);
                }
            }
        }

        public void Dispose() {
            m_deviceToIndex.Clear();
            m_removedDeviceIds.Clear();
            m_keyEvents.Clear();
            m_motionEvents.Clear();
            Array.Clear(m_dpadFromKeys);
            Array.Clear(m_dpadFromHat);
        }

        int GetDeviceSlot(GamePad.InputSink input, int deviceId) {
            if (m_deviceToIndex.TryGetValue(deviceId, out int index)) {
                return index;
            }
            if (InputDevice.GetDevice(deviceId) == null) {
                return -1;
            }
            for (int i = 0; i < input.SlotCount; i++) {
                if (!input.IsConnected(i)) {
                    m_deviceToIndex.Add(deviceId, i);
                    input.SetConnectionState(i, true);
                    return i;
                }
            }
            return -1;
        }

        void ApplyKey(GamePad.InputSink input, int index, GamePadButton button, bool pressed) {
            if (button is >= GamePadButton.DPadLeft and <= GamePadButton.DPadDown) {
                int direction = (int)button - (int)GamePadButton.DPadLeft;
                m_dpadFromKeys[index, direction] = pressed;
                UpdateDpad(input, index, direction);
                return;
            }
            input.SetButton(index, button, pressed);
            if (button == GamePadButton.LeftShoulder) {
                input.SetTrigger(index, GamePadTrigger.Left, pressed ? 1f : 0f);
            }
            else if (button == GamePadButton.RightShoulder) {
                input.SetTrigger(index, GamePadTrigger.Right, pressed ? 1f : 0f);
            }
        }

        void ApplyMotion(GamePad.InputSink input, int index, MotionInfo motion) {
            input.SetAnalogState(index, motion.Left, motion.Right, motion.Triggers);
            m_dpadFromHat[index, 0] = motion.Hat.X < -0.5f;
            m_dpadFromHat[index, 1] = motion.Hat.Y < -0.5f;
            m_dpadFromHat[index, 2] = motion.Hat.X > 0.5f;
            m_dpadFromHat[index, 3] = motion.Hat.Y > 0.5f;
            for (int direction = 0; direction < 4; direction++) {
                UpdateDpad(input, index, direction);
            }
        }

        void UpdateDpad(GamePad.InputSink input, int index, int direction) =>
            input.SetButton(index, GamePadButton.DPadLeft + direction, m_dpadFromKeys[index, direction] || m_dpadFromHat[index, direction]);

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
