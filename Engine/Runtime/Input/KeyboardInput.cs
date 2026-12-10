namespace Engine.Input {
    public class KeyboardInput {
        static readonly Lock s_characterLock = new();
        static readonly List<char> s_characters = [];
        public static bool _DeletePressed;

        public static void AppendCharacter(char character) {
            lock (s_characterLock) {
                s_characters.Add(character);
            }
        }

        public static bool DeletePressed {
            get {
                bool D = _DeletePressed;
                if (D) {
                    _DeletePressed = false;
                }
                return D;
            }
            set => _DeletePressed = value;
        }

        public static string GetInput() {
            lock (s_characterLock) {
                if (s_characters.Count == 0) {
                    return string.Empty;
                }

                string input = new(s_characters.ToArray());
                s_characters.Clear();
                return input;
            }
        }
    }
}
