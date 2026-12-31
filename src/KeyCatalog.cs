using System;
using System.Collections.Generic;
using UnityEngine;

namespace KeyboardSound
{
    /// <summary>
    /// Keyboard-only KeyCode helpers used by the configuration UI and settings.
    /// This catalog only controls which keys are allowed to make a sound; it is
    /// never used to decide whether a key is a valid gameplay input.
    /// </summary>
    internal static class KeyCatalog
    {
        public static readonly KeyCode[] Keys;
        private static readonly string[] Names;

        static KeyCatalog()
        {
            var keys = new List<KeyCode>();
            // Unity's KeyCode enum has aliases with the same numeric value
            // (LeftMeta/LeftCommand/LeftApple and RightMeta/RightCommand/
            // RightApple). Enum.GetValues returns each alias, so dedupe here;
            // otherwise the Option-A primary-sample map would consume multiple
            // sample slots for one physical key.
            var seen = new HashSet<KeyCode>();
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (IsKeyboardKey(key) && seen.Add(key))
                {
                    keys.Add(key);
                }
            }

            keys.Sort((a, b) => ((int)a).CompareTo((int)b));
            Keys = keys.ToArray();
            Names = new string[Keys.Length];
            for (int i = 0; i < Keys.Length; i++)
            {
                Names[i] = Describe(Keys[i]);
            }
        }

        public static bool IsKeyboardKey(KeyCode key)
        {
            // KeyCode keyboard values occupy 1..322. Mouse buttons start at 323,
            // and joystick buttons start at 330.
            return key > KeyCode.None && key < KeyCode.Mouse0;
        }

        public static bool TryParseConfigKey(string text, out KeyCode key)
        {
            key = KeyCode.None;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            KeyCode parsed;
            if (Enum.TryParse(text, true, out parsed) && IsKeyboardKey(parsed) && Enum.IsDefined(typeof(KeyCode), parsed))
            {
                key = parsed;
                return true;
            }

            return false;
        }

        public static string DisplayNameAt(int index)
        {
            return Names[index];
        }

        /// <summary>
        /// Chooses which recorded key shape should voice this physical key. This
        /// is only an audio-pool choice; gameplay input acceptance is untouched.
        /// </summary>
        public static KeySoundCategory GetSoundCategory(KeyCode key)
        {
            if (key == KeyCode.Space)
            {
                return KeySoundCategory.Space;
            }

            if (key == KeyCode.Return || key == KeyCode.KeypadEnter)
            {
                return KeySoundCategory.Enter;
            }

            if (key == KeyCode.Backspace)
            {
                return KeySoundCategory.Backspace;
            }

            if (key == KeyCode.LeftShift || key == KeyCode.RightShift ||
                key == KeyCode.LeftControl || key == KeyCode.RightControl ||
                key == KeyCode.LeftAlt || key == KeyCode.RightAlt ||
                key == KeyCode.LeftWindows || key == KeyCode.RightWindows ||
                key == KeyCode.LeftCommand || key == KeyCode.RightCommand ||
                key == KeyCode.LeftApple || key == KeyCode.RightApple ||
                key == KeyCode.LeftMeta || key == KeyCode.RightMeta ||
                key == KeyCode.AltGr || key == KeyCode.CapsLock ||
                key == KeyCode.Numlock || key == KeyCode.ScrollLock)
            {
                return KeySoundCategory.Modifier;
            }

            return KeySoundCategory.Letter;
        }

        public static string Describe(KeyCode key)
        {
            if (key >= KeyCode.A && key <= KeyCode.Z)
            {
                return key.ToString();
            }

            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9)
            {
                return ((int)key - (int)KeyCode.Alpha0).ToString();
            }

            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9)
            {
                return "Num " + ((int)key - (int)KeyCode.Keypad0);
            }

            switch (key)
            {
                case KeyCode.BackQuote: return "` ~";
                case KeyCode.Minus: return "- _";
                case KeyCode.Equals: return "= +";
                case KeyCode.LeftBracket: return "[ {";
                case KeyCode.RightBracket: return "] }";
                case KeyCode.Backslash: return "\\ |";
                case KeyCode.Semicolon: return "; :";
                case KeyCode.Quote: return "' \"";
                case KeyCode.Comma: return ", <";
                case KeyCode.Period: return ". >";
                case KeyCode.Slash: return "/ ?";
                case KeyCode.Return: return "Enter";
                case KeyCode.KeypadEnter: return "Num Enter";
                case KeyCode.KeypadPeriod: return "Num .";
                case KeyCode.KeypadDivide: return "Num /";
                case KeyCode.KeypadMultiply: return "Num *";
                case KeyCode.KeypadMinus: return "Num -";
                case KeyCode.KeypadPlus: return "Num +";
                case KeyCode.KeypadEquals: return "Num =";
                case KeyCode.Escape: return "Esc";
                case KeyCode.Backspace: return "Backspace";
                case KeyCode.Tab: return "Tab";
                case KeyCode.CapsLock: return "Caps Lock";
                case KeyCode.Numlock: return "Num Lock";
                case KeyCode.ScrollLock: return "Scroll Lock";
                case KeyCode.Print: return "Print Screen";
                case KeyCode.Pause: return "Pause";
                case KeyCode.Insert: return "Insert";
                case KeyCode.Delete: return "Delete";
                case KeyCode.Home: return "Home";
                case KeyCode.End: return "End";
                case KeyCode.PageUp: return "Page Up";
                case KeyCode.PageDown: return "Page Down";
                case KeyCode.UpArrow: return "↑ Up";
                case KeyCode.DownArrow: return "↓ Down";
                case KeyCode.LeftArrow: return "← Left";
                case KeyCode.RightArrow: return "→ Right";
                case KeyCode.LeftShift: return "Left Shift";
                case KeyCode.RightShift: return "Right Shift";
                case KeyCode.LeftControl: return "Left Ctrl";
                case KeyCode.RightControl: return "Right Ctrl";
                case KeyCode.LeftAlt: return "Left Alt";
                case KeyCode.RightAlt: return "Right Alt";
                case KeyCode.LeftCommand: return "Left Command";
                case KeyCode.RightCommand: return "Right Command";
                case KeyCode.LeftWindows: return "Left Windows";
                case KeyCode.RightWindows: return "Right Windows";
                case KeyCode.Menu: return "Menu";
                default: return key.ToString();
            }
        }
    }
}
