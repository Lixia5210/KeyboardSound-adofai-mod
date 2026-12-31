using System;
using System.Collections.Generic;
using UnityEngine;
using ModSettings = UnityModManagerNet.UnityModManager.ModSettings;

namespace KeyboardSound
{
    [Serializable]
    public sealed class KeyboardSoundSettings : ModSettings
    {
        public const float DefaultMasterVolume = 1.0f;
        public const float DefaultReleaseVolume = 0.6f;
        public const bool DefaultForceFromKps = true;

        public int SchemaVersion = 6;
        public bool SoundEnabled = true;
        public float MasterVolume = DefaultMasterVolume;
        /// <summary>Independent playback gain for key-up sounds, relative to master volume.</summary>
        public float ReleaseVolume = DefaultReleaseVolume;
        public bool OnlyInLevels = true;
        public bool UseSingleSample = false;
        /// <summary>Simulate key force with global key-rate loudness (volume only).</summary>
        public bool ForceFromKps = DefaultForceFromKps;
        /// <summary>UI language id: "zh-CN", "en" or "ko". Only UI text changes.</summary>
        public string Language = Localization.DefaultLanguage;
        public string PresetId = BuiltInPresets.DefaultId;
        public List<string> DisabledKeys = new List<string>();

        /// <summary>Repairs missing/out-of-range values after loading or before saving.</summary>
        public void Sanitize()
        {
            // Schema 3 and older files have no ReleaseVolume element. Migrate
            // them to the quieter default instead of letting a deserialized 0
            // silence key-up sounds. Schema 4 values (including an intentional 0)
            // are preserved.
            bool migrateReleaseVolume = SchemaVersion < 4;
            if (migrateReleaseVolume)
            {
                ReleaseVolume = DefaultReleaseVolume;
            }

            // Schema 4 and older files have no ForceFromKps element. Default the
            // new beta.9 feature to enabled for existing settings; once a file
            // is Schema 5, an intentional off value is preserved.
            if (SchemaVersion < 5)
            {
                ForceFromKps = DefaultForceFromKps;
            }

            // Schema 5 and older files have no Language element. Existing users
            // keep the Chinese UI they had; a new schema 6 value is preserved
            // as long as it maps to a supported language.
            if (SchemaVersion < 6)
            {
                Language = Localization.DefaultLanguage;
            }

            Language = Localization.Normalize(Language);

            if (float.IsNaN(MasterVolume) || float.IsInfinity(MasterVolume))
            {
                MasterVolume = DefaultMasterVolume;
            }

            if (MasterVolume < 0f)
            {
                MasterVolume = 0f;
            }
            else if (MasterVolume > 1f)
            {
                MasterVolume = 1f;
            }

            if (float.IsNaN(ReleaseVolume) || float.IsInfinity(ReleaseVolume))
            {
                ReleaseVolume = DefaultReleaseVolume;
            }

            if (ReleaseVolume < 0f)
            {
                ReleaseVolume = 0f;
            }
            else if (ReleaseVolume > 1f)
            {
                ReleaseVolume = 1f;
            }

            if (string.IsNullOrWhiteSpace(PresetId))
            {
                PresetId = BuiltInPresets.DefaultId;
            }

            var clean = new List<string>();
            var seen = new HashSet<KeyCode>();
            if (DisabledKeys != null)
            {
                foreach (string entry in DisabledKeys)
                {
                    KeyCode key;
                    if (KeyCatalog.TryParseConfigKey(entry, out key) && seen.Add(key))
                    {
                        clean.Add(key.ToString());
                    }
                }
            }

            DisabledKeys = clean;
            SchemaVersion = 6;
        }
    }
}
