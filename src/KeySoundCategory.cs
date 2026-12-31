using System;

namespace KeyboardSound
{
    /// <summary>Sample pools recorded for different physical key shapes.</summary>
    public enum KeySoundCategory
    {
        Letter = 0,
        Space = 1,
        Enter = 2,
        Backspace = 3,
        Modifier = 4,
        General = 5,
    }

    internal static class KeySoundCategoryInfo
    {
        public const int Count = 6;

        /// <summary>
        /// Maps a WAV filename prefix (letter-, space-, enter-, backspace-,
        /// modifier-, general-) to a pool. Unprefixed files go to General.
        /// </summary>
        public static int PoolFromFileName(string fileName)
        {
            if (StartsWith(fileName, "letter-"))
            {
                return (int)KeySoundCategory.Letter;
            }

            if (StartsWith(fileName, "space-"))
            {
                return (int)KeySoundCategory.Space;
            }

            if (StartsWith(fileName, "enter-"))
            {
                return (int)KeySoundCategory.Enter;
            }

            if (StartsWith(fileName, "backspace-"))
            {
                return (int)KeySoundCategory.Backspace;
            }

            if (StartsWith(fileName, "modifier-"))
            {
                return (int)KeySoundCategory.Modifier;
            }

            return (int)KeySoundCategory.General;
        }

        public static string NameOf(int pool)
        {
            switch (pool)
            {
                case (int)KeySoundCategory.Letter: return "letter";
                case (int)KeySoundCategory.Space: return "space";
                case (int)KeySoundCategory.Enter: return "enter";
                case (int)KeySoundCategory.Backspace: return "backspace";
                case (int)KeySoundCategory.Modifier: return "modifier";
                default: return "general";
            }
        }

        private static bool StartsWith(string fileName, string prefix)
        {
            return fileName.Length >= prefix.Length &&
                   string.Compare(fileName, 0, prefix, 0, prefix.Length, StringComparison.OrdinalIgnoreCase) == 0;
        }
    }
}
