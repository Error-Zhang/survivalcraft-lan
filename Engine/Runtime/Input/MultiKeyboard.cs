using Engine;
using Engine.Input;

public static class MultiKeyboard {
    sealed class KeyboardData {
        readonly bool[] m_keysDown = new bool[Enum.GetValues<Key>().Length];
        readonly bool[] m_keysDownOnce = new bool[Enum.GetValues<Key>().Length];
        readonly double[] m_keysDownRepeat = new double[Enum.GetValues<Key>().Length];

        public bool IsConnected { get; set; }

        public Key? LastKey { get; set; }

        public char? LastChar { get; set; }

        public bool IsKeyDown(Key key) => m_keysDown[GetKeyIndex(key)];

        public bool IsKeyDownOnce(Key key) => m_keysDownOnce[GetKeyIndex(key)];

        public double GetRepeatTime(Key key) => m_keysDownRepeat[GetKeyIndex(key)];

        public void SetKeyDown(Key key, bool value) => m_keysDown[GetKeyIndex(key)] = value;

        public void SetKeyDownOnce(Key key, bool value) => m_keysDownOnce[GetKeyIndex(key)] = value;

        public void SetRepeatTime(Key key, double value) => m_keysDownRepeat[GetKeyIndex(key)] = value;

        public void Clear() {
            LastKey = null;
            LastChar = null;
            Array.Clear(m_keysDown);
            Array.Clear(m_keysDownOnce);
            Array.Clear(m_keysDownRepeat);
        }

        public void ClearFrameEdges() {
            LastKey = null;
            LastChar = null;
            Array.Clear(m_keysDownOnce);
            for (int index = 0; index < m_keysDownRepeat.Length; index++) {
                if (m_keysDown[index]) {
                    if (m_keysDownRepeat[index] < 0.0) {
                        m_keysDownRepeat[index] = Time.FrameStartTime + KeyFirstRepeatTime;
                    }
                    else if (Time.FrameStartTime >= m_keysDownRepeat[index]) {
                        m_keysDownRepeat[index] = Math.Max(
                            Time.FrameStartTime,
                            m_keysDownRepeat[index] + KeyNextRepeatTime);
                    }
                }
                else {
                    m_keysDownRepeat[index] = 0.0;
                }
            }
        }

        int GetKeyIndex(Key key) {
            int index = (int)key;
            ArgumentOutOfRangeException.ThrowIfNegative(index, nameof(key));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, m_keysDown.Length, nameof(key));
            return index;
        }
    }

    static double KeyFirstRepeatTime = 0.3;

    static double KeyNextRepeatTime = 0.04;

    static readonly KeyboardData[] s_keyboardData = [new(), new(), new(), new()];

    // ReSharper disable UnusedAutoPropertyAccessor.Global
    public static bool BackButtonQuitsApp { get; set; }
    // ReSharper restore UnusedAutoPropertyAccessor.Global

    public static event Action<int, Key> KeyDown;

    public static event Action<int, Key> KeyUp;

    public static event Action<int, char> CharacterEntered;

    public static bool IsConnected(int keyboardIndex) => GetKeyboardData(keyboardIndex).IsConnected;

    public static bool IsKeyDown(int keyboardIndex, Key key) => GetKeyboardData(keyboardIndex).IsKeyDown(key);

    public static bool IsKeyDownOnce(int keyboardIndex, Key key) => GetKeyboardData(keyboardIndex).IsKeyDownOnce(key);

    public static bool IsKeyDownRepeat(int keyboardIndex, Key key) {
        double num = GetKeyboardData(keyboardIndex).GetRepeatTime(key);
        return num < 0.0 || (num != 0.0 && Time.FrameStartTime >= num);
    }

    public static Key? LastKey(int keyboardIndex) => GetKeyboardData(keyboardIndex).LastKey;

    public static char? LastChar(int keyboardIndex) => GetKeyboardData(keyboardIndex).LastChar;

    public static void Clear() {
        foreach (KeyboardData keyboard in s_keyboardData) {
            keyboard.Clear();
        }
    }

    internal static void BeforeFrame() { }

    internal static void AfterFrame() {
        for (int i = 0; i < s_keyboardData.Length; i++) {
            if (BackButtonQuitsApp && IsKeyDownOnce(i, Key.Back)) {
                Window.Close();
            }
            s_keyboardData[i].ClearFrameEdges();
        }
    }

    // ReSharper disable UnusedMember.Local
    static void SetIsConnected(int keyboardIndex, bool value) {
        GetKeyboardData(keyboardIndex).IsConnected = value;
    }

    static bool ProcessKeyDown(int keyboardIndex, Key key) {
        if (!Window.IsActive) {
            return false;
        }
        KeyboardData keyboard = GetKeyboardData(keyboardIndex);
        keyboard.LastKey = key;
        if (!keyboard.IsKeyDown(key)) {
            keyboard.SetKeyDown(key, true);
            keyboard.SetKeyDownOnce(key, true);
            keyboard.SetRepeatTime(key, -1.0);
        }
        KeyDown?.Invoke(keyboardIndex, key);
        return true;
    }

    static bool ProcessKeyUp(int keyboardIndex, Key key) {
        if (!Window.IsActive) {
            return false;
        }
        KeyboardData keyboard = GetKeyboardData(keyboardIndex);
        if (keyboard.IsKeyDown(key)) {
            keyboard.SetKeyDown(key, false);
        }
        KeyUp?.Invoke(keyboardIndex, key);
        return true;
    }

    static bool ProcessCharacterEntered(int keyboardIndex, char ch) {
        if (!Window.IsActive) {
            return false;
        }
        GetKeyboardData(keyboardIndex).LastChar = ch;
        CharacterEntered?.Invoke(keyboardIndex, ch);
        return true;
    }
    // ReSharper restore UnusedMember.Local

    internal static void Initialize() { }

    internal static void Dispose() { }

    static KeyboardData GetKeyboardData(int keyboardIndex) {
        ArgumentOutOfRangeException.ThrowIfNegative(keyboardIndex, nameof(keyboardIndex));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(keyboardIndex, s_keyboardData.Length, nameof(keyboardIndex));
        return s_keyboardData[keyboardIndex];
    }
}
