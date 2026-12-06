namespace Engine.Input {
    public static partial class Keyboard {
        public static double m_keyFirstRepeatTime = 0.3;

        public static double m_keyNextRepeatTime = 0.04;

        static bool[] m_keysDownArray = new bool[Enum.GetValues<Key>().Length];

        static bool[] m_keysDownOnceArray = new bool[Enum.GetValues<Key>().Length];

        static double[] m_keysDownRepeatArray = new double[Enum.GetValues<Key>().Length];

        static Key? m_lastKey;

        static char? m_lastChar;

        public static Key? LastKey => m_lastKey;

        public static char? LastChar => m_lastChar;

        public static bool IsKeyboardVisible { get; private set; }

        public static bool BackButtonQuitsApp { get; set; }

        public static event Action<Key> KeyDown;

        public static event Action<Key> KeyUp;

        public static event Action<char> CharacterEntered;

        public static bool IsKeyDown(Key key) => m_keysDownArray[(int)key];

        public static bool IsKeyDownOnce(Key key) => m_keysDownOnceArray[(int)key];

        public static bool IsKeyDownRepeat(Key key) {
            double num = m_keysDownRepeatArray[(int)key];
            return num < 0.0 || (num != 0.0 && Time.FrameStartTime >= num);
        }

        public static void ShowKeyboard(string title,
            string description,
            string defaultText,
            bool passwordMode,
            Action<string> enter,
            Action cancel) {
            ArgumentNullException.ThrowIfNull(title);
            ArgumentNullException.ThrowIfNull(description);
            ArgumentNullException.ThrowIfNull(defaultText);
            bool canShow = true;
            CanShowPlatformKeyboard(ref canShow);
            if (!canShow) {
                cancel?.Invoke();
                return;
            }
            if (!IsKeyboardVisible) {
                Clear();
                Touch.Clear();
                Mouse.Clear();
                IsKeyboardVisible = true;
                try {
                    ShowKeyboardInternal(
                        title,
                        description,
                        defaultText,
                        passwordMode,
                        delegate(string text) {
                            Dispatcher.Dispatch(
                                delegate {
                                    IsKeyboardVisible = false;
                                    enter?.Invoke(text ?? string.Empty);
                                }
                            );
                        },
                        delegate {
                            Dispatcher.Dispatch(
                                delegate {
                                    IsKeyboardVisible = false;
                                    cancel?.Invoke();
                                }
                            );
                        }
                    );
                }
                catch {
                    IsKeyboardVisible = false;
                    throw;
                }
            }
        }

        public static void Clear() {
            m_lastKey = null;
            m_lastChar = null;
            for (int i = 0; i < m_keysDownArray.Length; i++) {
                m_keysDownArray[i] = false;
                m_keysDownOnceArray[i] = false;
                m_keysDownRepeatArray[i] = 0.0;
            }
        }

        internal static void BeforeFrame() => ReadPlatformKeyboard();

        internal static void AfterFrame() {
            if (BackButtonQuitsApp && (IsKeyDownOnce(Key.Back) || IsKeyDownOnce(Key.Escape))) {
                Window.Close();
            }
            m_lastKey = null;
            m_lastChar = null;
            for (int i = 0; i < m_keysDownOnceArray.Length; i++) {
                m_keysDownOnceArray[i] = false;
            }
            for (int j = 0; j < m_keysDownRepeatArray.Length; j++) {
                if (m_keysDownArray[j]) {
                    if (m_keysDownRepeatArray[j] < 0.0) {
                        m_keysDownRepeatArray[j] = Time.FrameStartTime + m_keyFirstRepeatTime;
                    }
                    else if (Time.FrameStartTime >= m_keysDownRepeatArray[j]) {
                        m_keysDownRepeatArray[j] = Math.Max(Time.FrameStartTime, m_keysDownRepeatArray[j] + m_keyNextRepeatTime);
                    }
                }
                else {
                    m_keysDownRepeatArray[j] = 0.0;
                }
            }
        }

        public static bool ProcessKeyDown(Key key) {
            if (!Window.IsActive || IsKeyboardVisible) {
                return false;
            }
            m_lastKey = key;
            if (!m_keysDownArray[(int)key]) {
                m_keysDownArray[(int)key] = true;
                m_keysDownOnceArray[(int)key] = true;
                m_keysDownRepeatArray[(int)key] = -1.0;
            }
            KeyDown?.Invoke(key);
            return true;
        }

        public static bool ProcessKeyUp(Key key) {
            if (!Window.IsActive || IsKeyboardVisible) {
                return false;
            }
            if (m_keysDownArray[(int)key]) {
                m_keysDownArray[(int)key] = false;
            }
            KeyUp?.Invoke(key);
            return true;
        }

        public static bool ProcessCharacterEntered(char ch) {
            if (!Window.IsActive || IsKeyboardVisible) {
                return false;
            }
            m_lastChar = ch;
            CharacterEntered?.Invoke(ch);
            return true;
        }

        internal static void Initialize() => InitializePlatformKeyboard();

        internal static void Dispose() => DisposePlatformKeyboard();

        static partial void InitializePlatformKeyboard();
        static partial void DisposePlatformKeyboard();
        static partial void ReadPlatformKeyboard();
        static partial void CanShowPlatformKeyboard(ref bool canShow);
        static partial void ShowPlatformKeyboard(
            string title, string description, string defaultText, bool passwordMode, Action<string> enter, Action cancel, ref bool handled
        );

        public static void ShowKeyboardInternal(string title,
            string description,
            string defaultText,
            bool passwordMode,
            Action<string> enter,
            Action cancel) {
            bool handled = false;
            ShowPlatformKeyboard(title, description, defaultText, passwordMode, enter, cancel, ref handled);
            if (!handled) {
                cancel();
            }
        }
    }
}
