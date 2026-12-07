namespace Engine.Input {
    public static partial class Touch {
        static List<TouchLocation> m_touchLocations = [];
        static volatile Action m_poll;

        public static ReadOnlyList<TouchLocation> TouchLocations => new(m_touchLocations);

        public static event Action<TouchLocation> TouchPressed;

        public static event Action<TouchLocation> TouchReleased;

        public static event Action<TouchLocation> TouchMoved;

        public static bool IsTouched;

        internal static void Initialize() { }

        internal static void Dispose() { }

        public static void Clear() => m_touchLocations.Clear();

        public static void SetPoll(Action poll) {
            ArgumentNullException.ThrowIfNull(poll);
            m_poll = poll;
        }

        internal static void BeforeFrame() => m_poll?.Invoke();

        internal static void AfterFrame() {
            for (int i = m_touchLocations.Count - 1; i >= 0; i--) {
                if (m_touchLocations[i].State == TouchLocationState.Released) {
                    m_touchLocations.RemoveAt(i);
                    continue;
                }
                if (m_touchLocations[i].ReleaseQueued) {
                    m_touchLocations[i] = new TouchLocation {
                        Id = m_touchLocations[i].Id, Position = m_touchLocations[i].Position, State = TouchLocationState.Released
                    };
                }
                else if (m_touchLocations[i].State == TouchLocationState.Pressed) {
                    m_touchLocations[i] = new TouchLocation {
                        Id = m_touchLocations[i].Id, Position = m_touchLocations[i].Position, State = TouchLocationState.Moved
                    };
                }
            }
        }

        static int FindTouchLocationIndex(int id) {
            for (int i = 0; i < m_touchLocations.Count; i++) {
                if (m_touchLocations[i].Id == id) {
                    return i;
                }
            }
            return -1;
        }

        public static void ProcessTouchPressed(int id, Vector2 position) => ProcessTouchMoved(id, position);

        public static void ProcessTouchMoved(int id, Vector2 position) {
            if (!Window.IsActive
                || Keyboard.IsKeyboardVisible) {
                return;
            }
            IsTouched = true;
            int num = FindTouchLocationIndex(id);
            if (num >= 0) {
                if (m_touchLocations[num].State == TouchLocationState.Moved) {
                    m_touchLocations[num] = new TouchLocation { Id = id, Position = position, State = TouchLocationState.Moved };
                }
                TouchMoved?.Invoke(m_touchLocations[num]);
            }
            else {
                m_touchLocations.Add(new TouchLocation { Id = id, Position = position, State = TouchLocationState.Pressed });
                TouchPressed?.Invoke(m_touchLocations[^1]);
            }
        }

        public static void ProcessTouchReleased(int id, Vector2 position) {
            if (!Window.IsActive
                || Keyboard.IsKeyboardVisible) {
                return;
            }
            int num = FindTouchLocationIndex(id);
            if (num >= 0) {
                if (m_touchLocations[num].State == TouchLocationState.Pressed) {
                    m_touchLocations[num] = new TouchLocation {
                        Id = id, Position = position, State = TouchLocationState.Pressed, ReleaseQueued = true
                    };
                }
                else {
                    m_touchLocations[num] = new TouchLocation { Id = id, Position = position, State = TouchLocationState.Released };
                }
                TouchReleased?.Invoke(m_touchLocations[num]);
            }
        }
    }
}
