using System;
using System.Collections.Generic;
using UnityEngine;
using ModEntry = UnityModManagerNet.UnityModManager.ModEntry;

namespace KeyboardSound
{
    /// <summary>UMM IMGUI configuration panel. All state lives in Plugin/settings.</summary>
    internal static class ConfigUI
    {
        private static GUIStyle _titleStyle;
        private static GUIStyle _sectionStyle;
        private static GUIStyle _textStyle;
        private static GUIStyle _hintStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _toggleStyle;
        private static GUIStyle _gridStyle;
        private static GUIStyle _boxStyle;
        private static GUIStyle _warningStyle;
        private static GUIStyle _keyStyle;
        private static Font _font;
        private static string _styleLanguage;
        private static string _pendingLanguage;
        private static Vector2 _presetScroll;
        private const float KeyboardUnit = 30f;

        public static void NotifyPresetChanged()
        {
            // Selection is derived from PresetLibrary.CurrentPresetId on every OnGUI.
            // This hook is intentionally kept for future scroll-reset behavior.
        }

        public static void Draw(ModEntry modEntry)
        {
            // Apply a language click at the start of the next OnGUI pass so a
            // whole pass (all labels, wrap heights and styles) uses one language.
            if (_pendingLanguage != null)
            {
                string language = _pendingLanguage;
                _pendingLanguage = null;
                Plugin.SetLanguage(language);
            }

            EnsureStyles();
            KeyboardSoundSettings settings = Plugin.Settings;
            if (settings == null)
            {
                GUILayout.Label(Localization.T("init.not_ready"), _warningStyle);
                return;
            }

            GUILayout.Label("KeyboardSound", _titleStyle);
            GUILayout.Label(Localization.T("intro"), _hintStyle);
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.T("language.label"), _textStyle, GUILayout.Width(112f), GUILayout.Height(24f));
            DrawLanguageToggle(" 简体中文", Localization.Chinese);
            DrawLanguageToggle(" English", Localization.English);
            DrawLanguageToggle(" 한국어", Localization.Korean);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            DrawMasterSection(settings);
            GUILayout.Space(6f);
            DrawPresetSection(settings);
            GUILayout.Space(6f);
            DrawPerKeySection();
            GUILayout.Space(6f);
            DrawDiagnosticsSection();
            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.T("save.button"), _buttonStyle,
                    GUILayout.MinWidth(104f), GUILayout.Height(28f), GUILayout.ExpandWidth(false)))
            {
                Plugin.SaveFromUi();
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(Localization.F("version.footer", Plugin.Version), _hintStyle);
            GUILayout.EndHorizontal();
            string updateStatus = Plugin.UpdateStatusText;
            if (!string.IsNullOrEmpty(updateStatus))
            {
                GUILayout.Label(updateStatus, _hintStyle);
            }
            GUILayout.Label(Plugin.LastMessage, _textStyle);
        }

        private static void DrawLanguageToggle(string label, string language)
        {
            bool selected = Localization.Current == language;
            bool clicked = GUILayout.Toggle(selected, label, _toggleStyle, GUILayout.Width(96f), GUILayout.Height(24f));
            if (clicked && !selected)
            {
                _pendingLanguage = language;
            }
        }

        private static void DrawMasterSection(KeyboardSoundSettings settings)
        {
            GUILayout.BeginVertical(_boxStyle);
            GUILayout.Label(Localization.T("section.master"), _sectionStyle);

            bool enabled = GUILayout.Toggle(settings.SoundEnabled, " " + Localization.T("master.enabled.toggle"), _toggleStyle);
            if (enabled != settings.SoundEnabled)
            {
                Plugin.SetSoundEnabled(enabled);
            }

            GUILayout.Label(
                Localization.T(settings.SoundEnabled ? "master.enabled.on" : "master.enabled.off"),
                settings.SoundEnabled ? _hintStyle : _warningStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.T("master.volume.label"), _textStyle, GUILayout.Width(112f), GUILayout.Height(22f));
            float volume = GUILayout.HorizontalSlider(settings.MasterVolume, 0f, 1f, GUILayout.Height(22f));
            GUILayout.Label(Mathf.RoundToInt(volume * 100f) + "%", _textStyle, GUILayout.Width(48f), GUILayout.Height(22f));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(volume - settings.MasterVolume) > 0.0005f)
            {
                Plugin.SetMasterVolume(volume);
            }

            GUILayout.Label(Localization.T("master.volume.hint"), _hintStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label(Localization.T("master.release.label"), _textStyle, GUILayout.Width(112f), GUILayout.Height(22f));
            float releaseVolume = GUILayout.HorizontalSlider(settings.ReleaseVolume, 0f, 1f, GUILayout.Height(22f));
            GUILayout.Label(Mathf.RoundToInt(releaseVolume * 100f) + "%", _textStyle, GUILayout.Width(48f), GUILayout.Height(22f));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(releaseVolume - settings.ReleaseVolume) > 0.0005f)
            {
                Plugin.SetReleaseVolume(releaseVolume);
            }

            GUILayout.Label(Localization.T("master.release.hint"), _hintStyle);

            bool onlyInLevels = GUILayout.Toggle(
                settings.OnlyInLevels,
                " " + Localization.T("master.only.toggle"),
                _toggleStyle);
            if (onlyInLevels != settings.OnlyInLevels)
            {
                Plugin.SetOnlyInLevels(onlyInLevels);
            }

            GUILayout.Label(Localization.T("master.only.hint"), _hintStyle);

            bool singleSample = GUILayout.Toggle(
                settings.UseSingleSample,
                " " + Localization.T("master.single.toggle"),
                _toggleStyle);
            if (singleSample != settings.UseSingleSample)
            {
                Plugin.SetUseSingleSample(singleSample);
            }

            GUILayout.Label(
                Localization.T(settings.UseSingleSample ? "master.single.on" : "master.single.off"),
                _hintStyle);

            bool forceFromKps = GUILayout.Toggle(
                settings.ForceFromKps,
                " " + Localization.T("master.force.toggle"),
                _toggleStyle);
            if (forceFromKps != settings.ForceFromKps)
            {
                Plugin.SetForceFromKps(forceFromKps);
            }

            GUILayout.Label(
                Localization.T(settings.ForceFromKps ? "master.force.on" : "master.force.off"),
                _hintStyle);
            GUILayout.EndVertical();
        }

        private static void DrawPresetSection(KeyboardSoundSettings settings)
        {
            GUILayout.BeginVertical(_boxStyle);
            GUILayout.Label(Localization.T("section.presets"), _sectionStyle);

            PresetLibrary library = Plugin.Library;
            if (library == null)
            {
                GUILayout.Label(Localization.T("preset.library_not_initialized"), _warningStyle);
                GUILayout.EndVertical();
                return;
            }

            IReadOnlyList<SoundPreset> presets = library.Presets;
            if (presets.Count == 0)
            {
                GUILayout.Label(Localization.T("preset.none"), _warningStyle);
                GUILayout.EndVertical();
                return;
            }

            int selectedIndex = 0;
            var labels = new string[presets.Count];
            for (int i = 0; i < presets.Count; i++)
            {
                string displayName = Localization.PresetName(presets[i].Id, presets[i].DisplayName);
                labels[i] = presets[i].IsBuiltIn
                    ? displayName
                    : Localization.T("preset.custom_prefix") + displayName;
                if (string.Equals(presets[i].Id, library.CurrentPresetId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = i;
                }
            }

            // Keep the chooser compact when users add many custom sounds.
            int rows = (presets.Count + 1) / 2;
            float chooserHeight = Mathf.Clamp(rows * 34f + 4f, 38f, 176f);
            if (presets.Count <= 6)
            {
                int clicked = GUILayout.SelectionGrid(selectedIndex, labels, 2, _gridStyle);
                if (clicked != selectedIndex)
                {
                    Plugin.SelectPreset(presets[clicked].Id);
                }
            }
            else
            {
                _presetScroll = GUILayout.BeginScrollView(_presetScroll, GUILayout.Height(chooserHeight));
                int clicked = GUILayout.SelectionGrid(selectedIndex, labels, 2, _gridStyle);
                GUILayout.EndScrollView();
                if (clicked != selectedIndex)
                {
                    Plugin.SelectPreset(presets[clicked].Id);
                }
            }

            if (selectedIndex >= 0 && selectedIndex < presets.Count)
            {
                SoundPreset selectedPreset = presets[selectedIndex];
                string description = Localization.PresetDescription(
                    selectedPreset.Id,
                    selectedPreset.IsBuiltIn,
                    selectedPreset.Description);
                int totalSamples = selectedPreset.SampleCount + selectedPreset.ReleaseSampleCount;
                string detail = selectedPreset.ReleaseSampleCount > 0
                    ? Localization.F(
                        "preset.detail.with_release",
                        description,
                        selectedPreset.SampleCount,
                        selectedPreset.ReleaseSampleCount,
                        totalSamples)
                    : Localization.F(
                        "preset.detail.without_release",
                        description,
                        selectedPreset.SampleCount,
                        totalSamples);
                GUILayout.Label(detail, _hintStyle);
            }

            bool canPreview = settings.SoundEnabled && library.HasBank;
            bool previousEnabled = GUI.enabled;
            GUI.enabled = canPreview;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.T("preset.preview"), _buttonStyle,
                    GUILayout.MinWidth(96f), GUILayout.Height(30f), GUILayout.ExpandWidth(false)))
            {
                Plugin.PreviewSelected(1);
            }

            if (GUILayout.Button(Localization.T("preset.preview8"), _buttonStyle,
                    GUILayout.MinWidth(110f), GUILayout.Height(30f), GUILayout.ExpandWidth(false)))
            {
                Plugin.PreviewSelected(8);
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Localization.T("preset.reload"), _buttonStyle,
                    GUILayout.MinWidth(160f), GUILayout.Height(30f), GUILayout.ExpandWidth(false)))
            {
                Plugin.ReloadPresets();
            }

            GUILayout.EndHorizontal();
            GUI.enabled = previousEnabled;

            if (!canPreview && settings.SoundEnabled)
            {
                GUILayout.Label(
                    Localization.T(Plugin.IsInitialBankPending ? "preset.waiting" : "preset.load_failed"),
                    _warningStyle);
            }

            GUILayout.Label(Localization.F("preset.custom_dir", library.CustomCount), _hintStyle);
            GUILayout.EndVertical();
        }

        private static void DrawPerKeySection()
        {
            GUILayout.BeginVertical(_boxStyle);
            GUILayout.Label(Localization.T("section.perkey"), _sectionStyle);

            int enabledCount = 0;
            for (int i = 0; i < KeyboardLayout.StandardKeys.Length; i++)
            {
                if (Plugin.IsKeyEnabled(KeyboardLayout.StandardKeys[i]))
                {
                    enabledCount++;
                }
            }

            GUILayout.Label(
                Localization.F("perkey.help", enabledCount, KeyboardLayout.KeyCount),
                _hintStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.T("perkey.all_on"), _buttonStyle,
                    GUILayout.MinWidth(92f), GUILayout.Height(26f), GUILayout.ExpandWidth(false)))
            {
                Plugin.SetAllKeysEnabled(true);
            }

            if (GUILayout.Button(Localization.T("perkey.all_off"), _buttonStyle,
                    GUILayout.MinWidth(92f), GUILayout.Height(26f), GUILayout.ExpandWidth(false)))
            {
                Plugin.SetAllKeysEnabled(false);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(Localization.T("perkey.legend"), _hintStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            DrawKeyboard();
            GUILayout.Label(Localization.T("perkey.extra"), _hintStyle);
            GUILayout.EndVertical();
        }

        private static void DrawKeyboard()
        {
            // Reserve a fixed height that does not depend on the width reported
            // during the Layout pass. UMM's scroll view can report an unresolved
            // width there; deriving the reserved height from it made the keyboard
            // overlap every section that followed. The drawing scale can still
            // shrink to fit narrower windows.
            float reserveKeyHeight = KeyboardUnit * 0.78f;
            float reserveGap = KeyboardUnit * 0.09f;
            float reserveRowStep = reserveKeyHeight + reserveGap;
            float reserveTopGap = KeyboardUnit * 0.22f;
            float reservedHeight = reserveTopGap + 5f * reserveRowStep + reserveKeyHeight + reserveGap;
            Rect area = GUILayoutUtility.GetRect(1f, reservedHeight, GUILayout.ExpandWidth(true));

            float unit = Mathf.Min(KeyboardUnit, area.width / KeyboardLayout.UnitsWide);
            float keyHeight = unit * 0.78f;
            float gap = unit * 0.09f;
            float rowStep = keyHeight + gap;
            float topGap = unit * 0.22f;
            float blockWidth = KeyboardLayout.UnitsWide * unit;
            float originX = area.x + Mathf.Max(0f, (area.width - blockWidth) * 0.5f);
            _keyStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(unit * 0.36f), 8, 12);

            for (int i = 0; i < KeyboardLayout.Keys.Length; i++)
            {
                KeyboardKeySpec key = KeyboardLayout.Keys[i];
                float rowY = key.Row == 0 ? 0f : topGap + key.Row * rowStep;
                float x = originX + key.X * unit + gap * 0.5f;
                float y = area.y + rowY + gap * 0.5f;
                float width = key.Width * unit - gap;
                float height = key.RowSpan * keyHeight + (key.RowSpan - 1) * gap;
                var rect = new Rect(x, y, width, height);

                bool enabled = Plugin.IsKeyEnabled(key.Code);
                Color previousColor = GUI.backgroundColor;
                GUI.backgroundColor = enabled
                    ? new Color(0.16f, 0.54f, 0.92f, 1f)
                    : new Color(0.25f, 0.25f, 0.27f, 1f);
                if (GUI.Button(rect, key.Label, _keyStyle))
                {
                    Plugin.SetKeyEnabled(key.Code, !enabled);
                }

                GUI.backgroundColor = previousColor;
            }

        }

        private static void DrawDiagnosticsSection()
        {
            GUILayout.BeginVertical(_boxStyle);
            GUILayout.Label(Localization.T("section.diagnostics"), _sectionStyle);
            GUILayout.Label(
                Localization.F(
                    "diag.voices",
                    Plugin.ActiveVoiceCount,
                    AudioBudget.LogicalVoiceCount,
                    Plugin.TriggerCalls,
                    Plugin.AverageTriggerMicroseconds.ToString("0.0"),
                    Plugin.MaxTriggerMicroseconds.ToString("0.0")),
                _hintStyle);
            GUILayout.Label(Localization.T("diag.io"), _hintStyle);
            GUILayout.Label(Plugin.KpsDiagnosticText, _hintStyle);

            if (Plugin.InputErrorLogged)
            {
                GUILayout.Label(Localization.T("diag.input_error"), _warningStyle);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Localization.T("diag.reset"), _buttonStyle,
                    GUILayout.MinWidth(128f), GUILayout.Height(26f), GUILayout.ExpandWidth(false)))
            {
                Plugin.ResetTriggerStats();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private static void EnsureStyles()
        {
            string language = Localization.Current;
            if (_titleStyle != null && _styleLanguage == language)
            {
                return;
            }

            _styleLanguage = language;
            string[] fontNames;
            if (language == Localization.Korean)
            {
                fontNames = new[] { "Malgun Gothic", "Microsoft YaHei UI", "Arial Unicode MS", "Arial" };
            }
            else if (language == Localization.English)
            {
                fontNames = new[] { "Segoe UI", "Arial", "Microsoft YaHei UI" };
            }
            else
            {
                fontNames = new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Malgun Gothic", "Arial Unicode MS", "Arial" };
            }

            try
            {
                _font = Font.CreateDynamicFontFromOSFont(fontNames, 14);
            }
            catch (Exception)
            {
                _font = null;
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = _font,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                richText = false,
                margin = new RectOffset(0, 0, 2, 4),
            };
            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                font = _font,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                richText = false,
                margin = new RectOffset(0, 0, 0, 4),
            };
            _textStyle = new GUIStyle(GUI.skin.label)
            {
                font = _font,
                fontSize = 13,
                fontStyle = FontStyle.Normal,
                wordWrap = true,
                richText = false,
            };
            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                font = _font,
                fontSize = 12,
                fontStyle = FontStyle.Normal,
                wordWrap = true,
                richText = false,
                margin = new RectOffset(0, 0, 1, 2),
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                font = _font,
                fontSize = 13,
                wordWrap = false,
                richText = false,
            };
            _toggleStyle = new GUIStyle(GUI.skin.toggle)
            {
                font = _font,
                fontSize = 13,
                wordWrap = false,
                richText = false,
            };
            _gridStyle = new GUIStyle(GUI.skin.button)
            {
                font = _font,
                fontSize = 13,
                fixedHeight = 30f,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(9, 9, 3, 3),
                richText = false,
            };
            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(0, 0, 0, 0),
            };
            _warningStyle = new GUIStyle(_textStyle);
            _warningStyle.normal.textColor = new Color(1f, 0.72f, 0.36f, 1f);
            _keyStyle = new GUIStyle(GUI.skin.button)
            {
                font = _font,
                fontSize = 10,
                fontStyle = FontStyle.Normal,
                wordWrap = false,
                richText = false,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(1, 1, 1, 1),
                margin = new RectOffset(0, 0, 0, 0),
            };
            _keyStyle.normal.textColor = Color.white;
            _keyStyle.hover.textColor = Color.white;
            _keyStyle.active.textColor = Color.white;
            _keyStyle.focused.textColor = Color.white;
        }
    }
}
