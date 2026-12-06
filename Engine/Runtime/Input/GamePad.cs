namespace Engine.Input {
    public static partial class GamePad {
        class State {
            // ReSharper disable MemberHidesStaticFromOuterClass
            public bool IsConnected;
            // ReSharper restore MemberHidesStaticFromOuterClass

            public Vector2[] Sticks = new Vector2[2];

            public float[] Triggers = new float[2];

            public float[] LastTriggers = new float[2];

            public bool[] Buttons = new bool[14];

            public bool[] LastButtons = new bool[14];

            public double[] ButtonsRepeat = new double[14];

            public object ModifierKeyOfCurrentCombo; //记录按下的组合键中的修饰键，避免弹起误触
        }

        public static double m_buttonFirstRepeatTime = 0.2;

        public static double m_buttonNextRepeatTime = 0.04;

        static readonly State[] m_states = [new(), new(), new(), new()];
        static volatile IGamePadBackend m_configuredBackend;
        static IGamePadBackend m_activeBackend;

        internal static InputSink PlatformInput { get; } = new();

        // 下一次窗口初始化时使用此后端。
        public static void SetBackend(IGamePadBackend backend) {
            ArgumentNullException.ThrowIfNull(backend);
            m_configuredBackend = backend;
        }

        internal static void Initialize() {
            IGamePadBackend backend = m_configuredBackend;
            backend?.Initialize();
            m_activeBackend = backend;
        }

        internal static void Dispose() {
            IGamePadBackend backend = m_activeBackend;
            m_activeBackend = null;
            try {
                backend?.Dispose();
            }
            finally {
                foreach (State state in m_states) {
                    state.IsConnected = false;
                    ClearState(state);
                }
            }
        }

        internal static void BeforeFrame() => m_activeBackend?.Poll(PlatformInput);

        internal static void SetConnectionState(int gamePadIndex, bool connected) {
            if ((uint)gamePadIndex >= (uint)m_states.Length) {
                return;
            }
            State state = m_states[gamePadIndex];
            if (state.IsConnected != connected) {
                ClearState(state);
                state.IsConnected = connected;
            }
        }

        public sealed class InputSink {
            internal InputSink() { }

            public int SlotCount => m_states.Length;

            public bool IsConnected(int index) => (uint)index < (uint)m_states.Length && m_states[index].IsConnected;

            public void SetConnectionState(int index, bool connected) => GamePad.SetConnectionState(index, connected);

            public void ClearButtons(int index) {
                if (IsConnected(index)) {
                    Array.Clear(m_states[index].Buttons);
                }
            }

            public void SetButton(int index, GamePadButton button, bool pressed) {
                if (IsConnected(index) && (uint)button < (uint)m_states[index].Buttons.Length) {
                    m_states[index].Buttons[(int)button] = pressed;
                }
            }

            public void SetTrigger(int index, GamePadTrigger trigger, float value) {
                if (IsConnected(index) && (uint)trigger < (uint)m_states[index].Triggers.Length) {
                    m_states[index].Triggers[(int)trigger] = value;
                }
            }

            public void SetAnalogState(int index, Vector2 leftStick, Vector2 rightStick, Vector2 triggers) {
                if (IsConnected(index)) {
                    State state = m_states[index];
                    state.Sticks[0] = leftStick;
                    state.Sticks[1] = rightStick;
                    state.Triggers[0] = triggers.X;
                    state.Triggers[1] = triggers.Y;
                }
            }
        }

        public static bool IsConnected(int gamePadIndex) => gamePadIndex < 0 || gamePadIndex >= m_states.Length
            ? throw new ArgumentOutOfRangeException(nameof(gamePadIndex))
            : m_states[gamePadIndex].IsConnected;

        public static Vector2 GetStickPosition(int gamePadIndex, GamePadStick stick, float deadZone = 0f) {
            if (deadZone < 0f
                || deadZone >= 1f) {
                throw new ArgumentOutOfRangeException(nameof(deadZone));
            }
            if (IsConnected(gamePadIndex)) {
                Vector2 result = m_states[gamePadIndex].Sticks[(int)stick];
                if (deadZone > 0f) {
                    float num = result.Length();
                    if (num > 0f) {
                        float num2 = ApplyDeadZone(num, deadZone);
                        result *= num2 / num;
                    }
                }
                return result;
            }
            return Vector2.Zero;
        }

        public static float GetTriggerPosition(int gamePadIndex, GamePadTrigger trigger, float deadZone = 0f) => deadZone < 0f || deadZone >= 1f ?
            throw new ArgumentOutOfRangeException(nameof(deadZone)) :
            IsConnected(gamePadIndex) ? ApplyDeadZone(m_states[gamePadIndex].Triggers[(int)trigger], deadZone) : 0f;

        public static bool IsTriggerDown(int gamePadIndex, GamePadTrigger trigger, float deadZone = 0f, float threshold = 0.5f) {
            if (deadZone < 0f
                || deadZone >= 1f) {
                throw new ArgumentOutOfRangeException(nameof(deadZone));
            }
            if (!IsConnected(gamePadIndex)) {
                return false;
            }
            float value = ApplyDeadZone(m_states[gamePadIndex].Triggers[(int)trigger], deadZone);
            return value >= threshold;
        }

        public static bool IsTriggerDownOnce(int gamePadIndex, GamePadTrigger trigger, float deadZone = 0f, float threshold = 0.5f) {
            if (deadZone < 0f
                || deadZone >= 1f) {
                throw new ArgumentOutOfRangeException(nameof(deadZone));
            }
            if (!IsConnected(gamePadIndex)) {
                return false;
            }
            if (m_states[gamePadIndex].ModifierKeyOfCurrentCombo is GamePadTrigger trigger1
                && trigger1 == trigger) {
                return false; //若修饰键按下期间已触发组合键，禁止当前修饰键触发自己的点按行为，避免误触
            }
            bool current = ApplyDeadZone(m_states[gamePadIndex].Triggers[(int)trigger], deadZone) >= threshold;
            bool last = ApplyDeadZone(m_states[gamePadIndex].LastTriggers[(int)trigger], deadZone) >= threshold;
            return !current && last; //扳机必定是修饰键，松开那一刻才算按下一次，避免影响组合键
        }

        public static bool IsButtonDown(int gamePadIndex, GamePadButton button) =>
            IsConnected(gamePadIndex) && m_states[gamePadIndex].Buttons[(int)button];

        public static bool IsButtonDownOnce(int gamePadIndex, GamePadButton button) {
            if (!IsConnected(gamePadIndex)) {
                return false;
            }
            if (m_states[gamePadIndex].ModifierKeyOfCurrentCombo is GamePadButton button1
                && button1 == button) {
                return false; //若修饰键按下期间已触发组合键，禁止当前修饰键触发自己的点按行为，避免误触
            }
            if (IsModifierKey(button)) { //如果是修饰键，松开那一刻才算按下一次，避免影响组合键
                return !m_states[gamePadIndex].Buttons[(int)button] && m_states[gamePadIndex].LastButtons[(int)button];
            }
            //正常按键依然是按下那一刻算按下一次
            return m_states[gamePadIndex].Buttons[(int)button] && !m_states[gamePadIndex].LastButtons[(int)button];
        }

        public static bool IsButtonDownRepeat(int gamePadIndex, GamePadButton button) {
            if (IsConnected(gamePadIndex)) {
                if (m_states[gamePadIndex].Buttons[(int)button]
                    && !m_states[gamePadIndex].LastButtons[(int)button]) {
                    return true;
                }
                double num = m_states[gamePadIndex].ButtonsRepeat[(int)button];
                return num != 0.0 && Time.FrameStartTime >= num;
            }
            return false;
        }

        public static bool IsAnyModifierKeyHolding(int gamePadIndex, float threshold = 0.5f) {
            if (!IsConnected(gamePadIndex)) {
                return false;
            }
            State state = m_states[gamePadIndex];
            return state.Triggers[0] >= threshold
                || state.Triggers[1] >= threshold
                || state.Buttons[(int)GamePadButton.LeftShoulder]
                || state.Buttons[(int)GamePadButton.RightShoulder];
        }

        public static void SetModifierKeyOfCurrentCombo(int gamePadIndex, object modifierKey) {
            if (!IsConnected(gamePadIndex)) {
                return;
            }
            if (IsModifierKey(modifierKey)) {
                m_states[gamePadIndex].ModifierKeyOfCurrentCombo = modifierKey;
            }
        }

        public static bool IsModifierKey(object obj) => obj is GamePadTrigger
            || (obj is GamePadButton button && (button == GamePadButton.LeftShoulder || button == GamePadButton.RightShoulder));

        public static void Clear() {
            foreach (State state in m_states) {
                ClearState(state);
            }
        }

        static void ClearState(State state) {
            Array.Clear(state.Sticks);
            Array.Clear(state.Triggers);
            Array.Clear(state.LastTriggers);
            Array.Clear(state.Buttons);
            Array.Clear(state.LastButtons);
            Array.Clear(state.ButtonsRepeat);
            state.ModifierKeyOfCurrentCombo = null;
        }

        internal static void AfterFrame() {
            for (int i = 0; i < m_states.Length; i++) {
                if (Keyboard.BackButtonQuitsApp
                    && IsButtonDownOnce(i, GamePadButton.Back)) {
                    Window.Close();
                }
                State state = m_states[i];
                for (int j = 0; j < state.Buttons.Length; j++) {
                    if (state.Buttons[j]) {
                        if (!state.LastButtons[j]) {
                            state.ButtonsRepeat[j] = Time.FrameStartTime + m_buttonFirstRepeatTime;
                        }
                        else if (Time.FrameStartTime >= state.ButtonsRepeat[j]) {
                            state.ButtonsRepeat[j] = Math.Max(Time.FrameStartTime, state.ButtonsRepeat[j] + m_buttonNextRepeatTime);
                        }
                    }
                    else {
                        state.ButtonsRepeat[j] = 0.0;
                    }
                    state.LastButtons[j] = state.Buttons[j];
                }
                for (int k = 0; k < state.Triggers.Length; k++) {
                    state.LastTriggers[k] = state.Triggers[k];
                }
                if (!IsAnyModifierKeyHolding(i, 0.08f)) { //所有修饰键都松开时，重置组合键触发标记
                    state.ModifierKeyOfCurrentCombo = null;
                }
            }
        }

        public static float ApplyDeadZone(float value, float deadZone) =>
            MathF.Sign(value) * MathF.Max(MathF.Abs(value) - deadZone, 0f) / (1f - deadZone);
    }
}
