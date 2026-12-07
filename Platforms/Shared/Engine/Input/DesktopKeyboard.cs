using System.Runtime.CompilerServices;
using Silk.NET.Input;

namespace Engine.Input {
    public static partial class Keyboard {
        public static Key TranslateKey(Silk.NET.Input.Key key) => DesktopKeyboard.TranslateKey(key);
    }

    internal sealed class DesktopKeyboard : IKeyboardBackend {
        IKeyboard m_keyboard;

#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => Keyboard.SetBackend(new DesktopKeyboard());
#pragma warning restore CA2255

        public void Initialize() {
            if (SilkWindowHost.Instance.InputContext is not { Keyboards.Count: > 0 } input) {
                return;
            }
            m_keyboard = input.Keyboards[0];
            m_keyboard.KeyDown += KeyDownHandler;
            m_keyboard.KeyUp += KeyUpHandler;
            m_keyboard.KeyChar += KeyPressHandler;
        }

        public void Poll() {
            if (m_keyboard == null) {
                Initialize();
            }
        }

        public void Dispose() {
            if (m_keyboard != null) {
                m_keyboard.KeyDown -= KeyDownHandler;
                m_keyboard.KeyUp -= KeyUpHandler;
                m_keyboard.KeyChar -= KeyPressHandler;
                m_keyboard = null;
            }
        }

        static void KeyDownHandler(IKeyboard keyboard, Silk.NET.Input.Key key, int scancode) {
            if (scancode == 270
                || key == Silk.NET.Input.Key.Delete) {
                KeyboardInput.DeletePressed = true;
            }
            Key translatedKey = TranslateKey(key);
            if (translatedKey != Key.Null) {
                Keyboard.ProcessKeyDown(translatedKey);
            }
            else if (scancode == 270) {
                Keyboard.ProcessKeyDown(Key.Back);
            }
        }

        static void KeyUpHandler(IKeyboard keyboard, Silk.NET.Input.Key key, int scancode) {
            Key translatedKey = TranslateKey(key);
            if (translatedKey != Key.Null) {
                Keyboard.ProcessKeyUp(translatedKey);
            }
            else if (scancode == 270) {
                Keyboard.ProcessKeyUp(Key.Back);
            }
        }

        static void KeyPressHandler(IKeyboard keyboard, char c) {
            KeyboardInput.Chars.Add(c);
            Keyboard.ProcessCharacterEntered(c);
        }

        internal static Key TranslateKey(Silk.NET.Input.Key key) => key switch {
            Silk.NET.Input.Key.ShiftLeft or Silk.NET.Input.Key.ShiftRight => Key.Shift,
            Silk.NET.Input.Key.ControlLeft or Silk.NET.Input.Key.ControlRight => Key.Control,
            Silk.NET.Input.Key.F1 => Key.F1,
            Silk.NET.Input.Key.F2 => Key.F2,
            Silk.NET.Input.Key.F3 => Key.F3,
            Silk.NET.Input.Key.F4 => Key.F4,
            Silk.NET.Input.Key.F5 => Key.F5,
            Silk.NET.Input.Key.F6 => Key.F6,
            Silk.NET.Input.Key.F7 => Key.F7,
            Silk.NET.Input.Key.F8 => Key.F8,
            Silk.NET.Input.Key.F9 => Key.F9,
            Silk.NET.Input.Key.F10 => Key.F10,
            Silk.NET.Input.Key.F11 => Key.F11,
            Silk.NET.Input.Key.F12 => Key.F12,
            Silk.NET.Input.Key.Up => Key.UpArrow,
            Silk.NET.Input.Key.Down => Key.DownArrow,
            Silk.NET.Input.Key.Left => Key.LeftArrow,
            Silk.NET.Input.Key.Right => Key.RightArrow,
            Silk.NET.Input.Key.Enter or Silk.NET.Input.Key.KeypadEnter => Key.Enter,
            Silk.NET.Input.Key.Escape => Key.Escape,
            Silk.NET.Input.Key.Space => Key.Space,
            Silk.NET.Input.Key.Tab => Key.Tab,
            Silk.NET.Input.Key.Backspace => Key.BackSpace,
            Silk.NET.Input.Key.Insert => Key.Insert,
            Silk.NET.Input.Key.Delete => Key.Delete,
            Silk.NET.Input.Key.PageUp => Key.PageUp,
            Silk.NET.Input.Key.PageDown => Key.PageDown,
            Silk.NET.Input.Key.Home => Key.Home,
            Silk.NET.Input.Key.End => Key.End,
            Silk.NET.Input.Key.CapsLock => Key.CapsLock,
            Silk.NET.Input.Key.A => Key.A,
            Silk.NET.Input.Key.B => Key.B,
            Silk.NET.Input.Key.C => Key.C,
            Silk.NET.Input.Key.D => Key.D,
            Silk.NET.Input.Key.E => Key.E,
            Silk.NET.Input.Key.F => Key.F,
            Silk.NET.Input.Key.G => Key.G,
            Silk.NET.Input.Key.H => Key.H,
            Silk.NET.Input.Key.I => Key.I,
            Silk.NET.Input.Key.J => Key.J,
            Silk.NET.Input.Key.K => Key.K,
            Silk.NET.Input.Key.L => Key.L,
            Silk.NET.Input.Key.M => Key.M,
            Silk.NET.Input.Key.N => Key.N,
            Silk.NET.Input.Key.O => Key.O,
            Silk.NET.Input.Key.P => Key.P,
            Silk.NET.Input.Key.Q => Key.Q,
            Silk.NET.Input.Key.R => Key.R,
            Silk.NET.Input.Key.S => Key.S,
            Silk.NET.Input.Key.T => Key.T,
            Silk.NET.Input.Key.U => Key.U,
            Silk.NET.Input.Key.V => Key.V,
            Silk.NET.Input.Key.W => Key.W,
            Silk.NET.Input.Key.X => Key.X,
            Silk.NET.Input.Key.Y => Key.Y,
            Silk.NET.Input.Key.Z => Key.Z,
            Silk.NET.Input.Key.Number0 or Silk.NET.Input.Key.Keypad0 => Key.Number0,
            Silk.NET.Input.Key.Number1 or Silk.NET.Input.Key.Keypad1 => Key.Number1,
            Silk.NET.Input.Key.Number2 or Silk.NET.Input.Key.Keypad2 => Key.Number2,
            Silk.NET.Input.Key.Number3 or Silk.NET.Input.Key.Keypad3 => Key.Number3,
            Silk.NET.Input.Key.Number4 or Silk.NET.Input.Key.Keypad4 => Key.Number4,
            Silk.NET.Input.Key.Number5 or Silk.NET.Input.Key.Keypad5 => Key.Number5,
            Silk.NET.Input.Key.Number6 or Silk.NET.Input.Key.Keypad6 => Key.Number6,
            Silk.NET.Input.Key.Number7 or Silk.NET.Input.Key.Keypad7 => Key.Number7,
            Silk.NET.Input.Key.Number8 or Silk.NET.Input.Key.Keypad8 => Key.Number8,
            Silk.NET.Input.Key.Number9 or Silk.NET.Input.Key.Keypad9 => Key.Number9,
            Silk.NET.Input.Key.GraveAccent => Key.Tilde,
            Silk.NET.Input.Key.Minus or Silk.NET.Input.Key.KeypadSubtract => Key.Minus,
            Silk.NET.Input.Key.Equal or Silk.NET.Input.Key.KeypadAdd => Key.Plus,
            Silk.NET.Input.Key.LeftBracket => Key.LeftBracket,
            Silk.NET.Input.Key.RightBracket => Key.RightBracket,
            Silk.NET.Input.Key.Semicolon => Key.Semicolon,
            Silk.NET.Input.Key.Apostrophe => Key.Quote,
            Silk.NET.Input.Key.Comma => Key.Comma,
            Silk.NET.Input.Key.Period or Silk.NET.Input.Key.KeypadDecimal => Key.Period,
            Silk.NET.Input.Key.Slash or Silk.NET.Input.Key.KeypadDivide => Key.Slash,
            Silk.NET.Input.Key.BackSlash => Key.BackSlash,
            Silk.NET.Input.Key.AltLeft or Silk.NET.Input.Key.AltRight => Key.Alt,
            _ => Key.Null
        };
    }
}
