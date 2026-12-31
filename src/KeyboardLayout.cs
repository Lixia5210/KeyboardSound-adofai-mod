using System.Collections.Generic;
using UnityEngine;

namespace KeyboardSound
{
    internal readonly struct KeyboardKeySpec
    {
        public readonly int Row;
        public readonly float X;
        public readonly float Width;
        public readonly int RowSpan;
        public readonly KeyCode Code;
        public readonly string Label;

        public KeyboardKeySpec(int row, float x, float width, KeyCode code, string label, int rowSpan = 1)
        {
            Row = row;
            X = x;
            Width = width;
            Code = code;
            Label = label;
            RowSpan = rowSpan;
        }
    }

    /// <summary>
    /// ANSI 104-key full-size layout in keyboard units. The main block is 15u,
    /// separated by 0.5u gaps from the 3u navigation cluster and 4u numpad, for
    /// 23u total width. Function row is row 0, main/navigation/numpad rows 1-5.
    /// </summary>
    internal static class KeyboardLayout
    {
        public const float UnitsWide = 23f;
        public const int KeyCount = 104;
        public static readonly KeyboardKeySpec[] Keys = BuildKeys();
        public static readonly KeyCode[] StandardKeys = BuildStandardKeys();

        private static KeyboardKeySpec[] BuildKeys()
        {
            var keys = new List<KeyboardKeySpec>(KeyCount);

            // Row 0: Esc, F1-F12 in three clusters, Print Screen / Scroll Lock / Pause.
            Add(keys, 0, 0f, 1f, KeyCode.Escape, "Esc");
            float[] functionStarts = { 2f, 6.5f, 11f };
            for (int group = 0; group < 3; group++)
            {
                for (int i = 0; i < 4; i++)
                {
                    int number = group * 4 + i + 1;
                    Add(keys, 0, functionStarts[group] + i, 1f, (KeyCode)((int)KeyCode.F1 + number - 1), "F" + number);
                }
            }

            Add(keys, 0, 15.5f, 1f, KeyCode.Print, "PrtSc");
            Add(keys, 0, 16.5f, 1f, KeyCode.ScrollLock, "ScrLk");
            Add(keys, 0, 17.5f, 1f, KeyCode.Pause, "Pause");

            // Row 1: number row, Backspace, Insert/Home/PageUp, NumLock / * -.
            Add(keys, 1, 0f, 1f, KeyCode.BackQuote, "`");
            for (int digit = 1; digit <= 9; digit++)
            {
                Add(keys, 1, digit, 1f, (KeyCode)((int)KeyCode.Alpha1 + digit - 1), digit.ToString());
            }

            Add(keys, 1, 10f, 1f, KeyCode.Alpha0, "0");
            Add(keys, 1, 11f, 1f, KeyCode.Minus, "-");
            Add(keys, 1, 12f, 1f, KeyCode.Equals, "=");
            Add(keys, 1, 13f, 2f, KeyCode.Backspace, "Bksp");
            Add(keys, 1, 15.5f, 1f, KeyCode.Insert, "Ins");
            Add(keys, 1, 16.5f, 1f, KeyCode.Home, "Home");
            Add(keys, 1, 17.5f, 1f, KeyCode.PageUp, "PgUp");
            Add(keys, 1, 19f, 1f, KeyCode.Numlock, "Num");
            Add(keys, 1, 20f, 1f, KeyCode.KeypadDivide, "/");
            Add(keys, 1, 21f, 1f, KeyCode.KeypadMultiply, "*");
            Add(keys, 1, 22f, 1f, KeyCode.KeypadMinus, "-");

            // Row 2: QWERTY row, Delete/End/PageDown, numpad 7 8 9 + (plus spans row 3).
            // Unity's KeyCode values for letters are alphabetical (A=97..Z=122),
            // not keyboard order, so the physical key order must be explicit.
            Add(keys, 2, 0f, 1.5f, KeyCode.Tab, "Tab");
            KeyCode[] qwertyRow =
            {
                KeyCode.Q, KeyCode.W, KeyCode.E, KeyCode.R, KeyCode.T,
                KeyCode.Y, KeyCode.U, KeyCode.I, KeyCode.O, KeyCode.P,
            };
            for (int i = 0; i < 10; i++)
            {
                Add(keys, 2, 1.5f + i, 1f, qwertyRow[i], qwertyRow[i].ToString());
            }

            Add(keys, 2, 11.5f, 1f, KeyCode.LeftBracket, "[");
            Add(keys, 2, 12.5f, 1f, KeyCode.RightBracket, "]");
            Add(keys, 2, 13.5f, 1.5f, KeyCode.Backslash, "\\");
            Add(keys, 2, 15.5f, 1f, KeyCode.Delete, "Del");
            Add(keys, 2, 16.5f, 1f, KeyCode.End, "End");
            Add(keys, 2, 17.5f, 1f, KeyCode.PageDown, "PgDn");
            Add(keys, 2, 19f, 1f, KeyCode.Keypad7, "7");
            Add(keys, 2, 20f, 1f, KeyCode.Keypad8, "8");
            Add(keys, 2, 21f, 1f, KeyCode.Keypad9, "9");
            Add(keys, 2, 22f, 1f, KeyCode.KeypadPlus, "+", 2);

            // Row 3: home row, Enter, numpad 4 5 6.
            Add(keys, 3, 0f, 1.75f, KeyCode.CapsLock, "Caps");
            KeyCode[] homeRow =
            {
                KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.F, KeyCode.G,
                KeyCode.H, KeyCode.J, KeyCode.K, KeyCode.L,
            };
            for (int i = 0; i < 9; i++)
            {
                Add(keys, 3, 1.75f + i, 1f, homeRow[i], homeRow[i].ToString());
            }

            Add(keys, 3, 10.75f, 1f, KeyCode.Semicolon, ";");
            Add(keys, 3, 11.75f, 1f, KeyCode.Quote, "'");
            Add(keys, 3, 12.75f, 2.25f, KeyCode.Return, "Enter");
            Add(keys, 3, 19f, 1f, KeyCode.Keypad4, "4");
            Add(keys, 3, 20f, 1f, KeyCode.Keypad5, "5");
            Add(keys, 3, 21f, 1f, KeyCode.Keypad6, "6");

            // Row 4: Shift row, Up arrow, numpad 1 2 3 Enter (Enter spans row 5).
            Add(keys, 4, 0f, 2.25f, KeyCode.LeftShift, "Shift");
            KeyCode[] bottomRow =
            {
                KeyCode.Z, KeyCode.X, KeyCode.C, KeyCode.V, KeyCode.B, KeyCode.N, KeyCode.M,
            };
            for (int i = 0; i < 7; i++)
            {
                Add(keys, 4, 2.25f + i, 1f, bottomRow[i], bottomRow[i].ToString());
            }

            Add(keys, 4, 9.25f, 1f, KeyCode.Comma, ",");
            Add(keys, 4, 10.25f, 1f, KeyCode.Period, ".");
            Add(keys, 4, 11.25f, 1f, KeyCode.Slash, "/");
            Add(keys, 4, 12.25f, 2.75f, KeyCode.RightShift, "Shift");
            Add(keys, 4, 16.5f, 1f, KeyCode.UpArrow, "↑");
            Add(keys, 4, 19f, 1f, KeyCode.Keypad1, "1");
            Add(keys, 4, 20f, 1f, KeyCode.Keypad2, "2");
            Add(keys, 4, 21f, 1f, KeyCode.Keypad3, "3");
            Add(keys, 4, 22f, 1f, KeyCode.KeypadEnter, "Enter", 2);

            // Row 5: modifiers + Space, arrows, numpad 0 (2u) and decimal point.
            Add(keys, 5, 0f, 1.25f, KeyCode.LeftControl, "Ctrl");
            Add(keys, 5, 1.25f, 1.25f, KeyCode.LeftWindows, "Win");
            Add(keys, 5, 2.5f, 1.25f, KeyCode.LeftAlt, "Alt");
            Add(keys, 5, 3.75f, 6.25f, KeyCode.Space, "Space");
            Add(keys, 5, 10f, 1.25f, KeyCode.RightAlt, "Alt");
            Add(keys, 5, 11.25f, 1.25f, KeyCode.RightWindows, "Win");
            Add(keys, 5, 12.5f, 1.25f, KeyCode.Menu, "Menu");
            Add(keys, 5, 13.75f, 1.25f, KeyCode.RightControl, "Ctrl");
            Add(keys, 5, 15.5f, 1f, KeyCode.LeftArrow, "←");
            Add(keys, 5, 16.5f, 1f, KeyCode.DownArrow, "↓");
            Add(keys, 5, 17.5f, 1f, KeyCode.RightArrow, "→");
            Add(keys, 5, 19f, 2f, KeyCode.Keypad0, "0");
            Add(keys, 5, 21f, 1f, KeyCode.KeypadPeriod, ".");

            return keys.ToArray();
        }

        private static KeyCode[] BuildStandardKeys()
        {
            var seen = new HashSet<KeyCode>();
            var result = new List<KeyCode>(KeyCount);
            for (int i = 0; i < Keys.Length; i++)
            {
                if (seen.Add(Keys[i].Code))
                {
                    result.Add(Keys[i].Code);
                }
            }

            return result.ToArray();
        }

        private static void Add(List<KeyboardKeySpec> keys, int row, float x, float width, KeyCode code, string label, int rowSpan = 1)
        {
            keys.Add(new KeyboardKeySpec(row, x, width, code, label, rowSpan));
        }
    }
}
