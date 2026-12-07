using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Android.App;
using Android.Views;
using Android.Widget;

namespace Engine.Input {
    public static partial class Keyboard {
        // 启用 VR 时原生输入对话框会挂起，改由应用调用取消回调。
        public static bool IsAndroidDialogAvailable {
            get => AndroidSoftwareKeyboard.Instance.CanShow;
            set => AndroidSoftwareKeyboard.Instance.CanShow = value;
        }

        public static void HandleKeyEvent(KeyEvent keyEvent) => AndroidKeyboard.Instance.Enqueue(keyEvent);
        public static Key TranslateKey(Keycode keyCode) => AndroidKeyboard.TranslateKey(keyCode);
    }

    internal sealed class AndroidKeyboard : IKeyboardBackend {
        readonly record struct KeyInfo(Key Key, bool Press, int? UnicodeChar);

        internal static AndroidKeyboard Instance { get; } = new();
        readonly ConcurrentQueue<KeyInfo> m_cachedKeyEvents = new();

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => Keyboard.SetBackend(Instance);
#pragma warning restore CA2255

        internal void Enqueue(KeyEvent keyEvent) =>
            m_cachedKeyEvents.Enqueue(new(TranslateKey(keyEvent.KeyCode), keyEvent.Action == KeyEventActions.Down, keyEvent.UnicodeChar));

        public void Poll() {
            while (m_cachedKeyEvents.TryDequeue(out KeyInfo keyInfo)) {
                if (keyInfo.Press) {
                    if (keyInfo.Key != Key.Null) {
                        Keyboard.ProcessKeyDown(keyInfo.Key);
                    }
                    if (keyInfo.UnicodeChar.HasValue) {
                        Keyboard.ProcessCharacterEntered((char)keyInfo.UnicodeChar.Value);
                    }
                }
                else if (keyInfo.Key != Key.Null) {
                    Keyboard.ProcessKeyUp(keyInfo.Key);
                }
            }
        }

        public void Dispose() { }

        internal static Key TranslateKey(Keycode keyCode) => keyCode switch {
            Keycode.Home => Key.Home,
            Keycode.Back => Key.Back,
            Keycode.Num0 or Keycode.Numpad0 => Key.Number0,
            Keycode.Num1 or Keycode.Numpad1 => Key.Number1,
            Keycode.Num2 or Keycode.Numpad2 => Key.Number2,
            Keycode.Num3 or Keycode.Numpad3 => Key.Number3,
            Keycode.Num4 or Keycode.Numpad4 => Key.Number4,
            Keycode.Num5 or Keycode.Numpad5 => Key.Number5,
            Keycode.Num6 or Keycode.Numpad6 => Key.Number6,
            Keycode.Num7 or Keycode.Numpad7 => Key.Number7,
            Keycode.Num8 or Keycode.Numpad8 => Key.Number8,
            Keycode.Num9 or Keycode.Numpad9 => Key.Number9,
            Keycode.A => Key.A,
            Keycode.B => Key.B,
            Keycode.C => Key.C,
            Keycode.D => Key.D,
            Keycode.E => Key.E,
            Keycode.F => Key.F,
            Keycode.G => Key.G,
            Keycode.H => Key.H,
            Keycode.I => Key.I,
            Keycode.J => Key.J,
            Keycode.K => Key.K,
            Keycode.L => Key.L,
            Keycode.M => Key.M,
            Keycode.N => Key.N,
            Keycode.O => Key.O,
            Keycode.P => Key.P,
            Keycode.Q => Key.Q,
            Keycode.R => Key.R,
            Keycode.S => Key.S,
            Keycode.T => Key.T,
            Keycode.U => Key.U,
            Keycode.V => Key.V,
            Keycode.W => Key.W,
            Keycode.X => Key.X,
            Keycode.Y => Key.Y,
            Keycode.Z => Key.Z,
            Keycode.Comma => Key.Comma,
            Keycode.Period or Keycode.NumpadDot => Key.Period,
            Keycode.ShiftLeft or Keycode.ShiftRight => Key.Shift,
            Keycode.Tab => Key.Tab,
            Keycode.Space => Key.Space,
            Keycode.Enter or Keycode.NumpadEnter => Key.Enter,
            Keycode.Del => Key.Delete,
            Keycode.Minus or Keycode.NumpadSubtract => Key.Minus,
            Keycode.LeftBracket => Key.LeftBracket,
            Keycode.RightBracket => Key.RightBracket,
            Keycode.Semicolon => Key.Semicolon,
            Keycode.Slash or Keycode.NumpadDivide => Key.Slash,
            Keycode.Backslash => Key.BackSlash,
            Keycode.Equals or Keycode.Plus => Key.Plus,
            Keycode.PageUp => Key.PageUp,
            Keycode.PageDown => Key.PageDown,
            Keycode.Escape => Key.Escape,
            Keycode.ForwardDel => Key.Delete,
            Keycode.CtrlLeft or Keycode.CtrlRight => Key.Control,
            Keycode.CapsLock => Key.CapsLock,
            Keycode.Insert => Key.Insert,
            Keycode.F1 => Key.F1,
            Keycode.F2 => Key.F2,
            Keycode.F3 => Key.F3,
            Keycode.F4 => Key.F4,
            Keycode.F5 => Key.F5,
            Keycode.F6 => Key.F6,
            Keycode.F7 => Key.F7,
            Keycode.F8 => Key.F8,
            Keycode.F9 => Key.F9,
            Keycode.F10 => Key.F10,
            Keycode.F11 => Key.F11,
            Keycode.F12 => Key.F12,
            Keycode.AltLeft or Keycode.AltRight => Key.Alt,
            _ => Key.Null
        };
    }

    internal sealed class AndroidSoftwareKeyboard : ISoftwareKeyboardBackend {
        internal static AndroidSoftwareKeyboard Instance { get; } = new();
        public bool CanShow { get; set; } = true;

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => Keyboard.SetSoftwareKeyboardBackend(Instance);
#pragma warning restore CA2255

        public void Show(
            string title, string description, string defaultText, bool passwordMode, Action<string> enter, Action cancel
        ) {
            EngineActivity.Current.RunOnUiThread(() => {
                using AlertDialog.Builder builder = new(EngineActivity.Current);
                builder.SetTitle(title);
                builder.SetMessage(description);
                EditText editText = new(EngineActivity.Current) { Text = defaultText };
                if (passwordMode) {
                    editText.InputType = Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextVariationPassword;
                }
                builder.SetView(editText);
                bool completed = false;
                builder.SetPositiveButton("Ok", (_, _) => {
                    completed = true;
                    enter(editText.Text);
                });
                builder.SetNegativeButton("Cancel", (_, _) => { });
                AlertDialog dialog = builder.Create();
                if (dialog == null) {
                    cancel();
                    return;
                }
                dialog.DismissEvent += (_, _) => {
                    if (!completed) {
                        cancel();
                    }
                    dialog.Dispose();
                };
                dialog.Window?.SetSoftInputMode(SoftInput.StateVisible);
                dialog.Window?.Attributes?.Gravity = GravityFlags.Center;
                dialog.Show();
                editText.RequestFocus();
            });
        }
    }
}
