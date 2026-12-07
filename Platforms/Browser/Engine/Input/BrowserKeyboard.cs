using System.Runtime.CompilerServices;
using Engine.Browser;

namespace Engine.Input {
    public static partial class Keyboard {
        public static Key TranslateKey(string code) => code switch {
            "ShiftLeft" or "ShiftRight" => Key.Shift,
            "ControlLeft" or "ControlRight" => Key.Control,
            "F1" => Key.F1,
            "F2" => Key.F2,
            "F3" => Key.F3,
            "F4" => Key.F4,
            "F5" => Key.F5,
            "F6" => Key.F6,
            "F7" => Key.F7,
            "F8" => Key.F8,
            "F9" => Key.F9,
            "F10" => Key.F10,
            "F11" => Key.F11,
            "F12" => Key.F12,
            "ArrowLeft" => Key.LeftArrow,
            "ArrowRight" => Key.RightArrow,
            "ArrowUp" => Key.UpArrow,
            "ArrowDown" => Key.DownArrow,
            "Enter" or "NumpadEnter" => Key.Enter,
            "Escape" => Key.Escape,
            "Space" => Key.Space,
            "Tab" => Key.Tab,
            "Backspace" => Key.BackSpace,
            "Insert" => Key.Insert,
            "Delete" => Key.Delete,
            "PageUp" => Key.PageUp,
            "PageDown" => Key.PageDown,
            "Home" => Key.Home,
            "End" => Key.End,
            "CapsLock" => Key.CapsLock,
            "KeyA" => Key.A,
            "KeyB" => Key.B,
            "KeyC" => Key.C,
            "KeyD" => Key.D,
            "KeyE" => Key.E,
            "KeyF" => Key.F,
            "KeyG" => Key.G,
            "KeyH" => Key.H,
            "KeyI" => Key.I,
            "KeyJ" => Key.J,
            "KeyK" => Key.K,
            "KeyL" => Key.L,
            "KeyM" => Key.M,
            "KeyN" => Key.N,
            "KeyO" => Key.O,
            "KeyP" => Key.P,
            "KeyQ" => Key.Q,
            "KeyR" => Key.R,
            "KeyS" => Key.S,
            "KeyT" => Key.T,
            "KeyU" => Key.U,
            "KeyV" => Key.V,
            "KeyW" => Key.W,
            "KeyX" => Key.X,
            "KeyY" => Key.Y,
            "KeyZ" => Key.Z,
            "Numpad0" or "Digit0" => Key.Number0,
            "Numpad1" or "Digit1" => Key.Number1,
            "Numpad2" or "Digit2" => Key.Number2,
            "Numpad3" or "Digit3" => Key.Number3,
            "Numpad4" or "Digit4" => Key.Number4,
            "Numpad5" or "Digit5" => Key.Number5,
            "Numpad6" or "Digit6" => Key.Number6,
            "Numpad7" or "Digit7" => Key.Number7,
            "Numpad8" or "Digit8" => Key.Number8,
            "Numpad9" or "Digit9" => Key.Number9,
            "Backquote" => Key.Tilde,
            "Minus" or "NumpadSubtract" => Key.Minus,
            "Equal" or "NumpadAdd" => Key.Plus,
            "BracketLeft" => Key.LeftBracket,
            "BracketRight" => Key.RightBracket,
            "Semicolon" => Key.Semicolon,
            "Quote" => Key.Quote,
            "Comma" => Key.Comma,
            "Period" or "NumpadDecimal" => Key.Period,
            "Slash" or "NumpadDivide" => Key.Slash,
            "AltLeft" or "AltRight" => Key.Alt,
            "Backslash" => Key.BackSlash,
            _ => Key.Null
        };
    }

    internal sealed class BrowserSoftwareKeyboard : ISoftwareKeyboardBackend {
#pragma warning disable CA2255
        [ModuleInitializer]
        internal static void Register() => Keyboard.SetSoftwareKeyboardBackend(new BrowserSoftwareKeyboard());
#pragma warning restore CA2255

        public void Show(
            string title, string description, string defaultText, bool passwordMode, Action<string> enter, Action cancel
        ) {
            Task.Run(() => {
                string input = BrowserInterop.ShowKeyboard(title, defaultText);
                if (input == null) {
                    cancel();
                }
                else {
                    enter(input);
                }
            });
        }
    }
}
