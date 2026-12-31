using System.Collections.Generic;
using SkyHook;
using UnityEngine;

namespace KeyboardSound
{
    /// <summary>
    /// Reads the game's own public input layer. Only the press snapshots already
    /// accepted by the active RDInput keyboard objects are returned; the mod does
    /// not synthesize input, call hit APIs, or alter judgement state.
    /// </summary>
    internal static class GameKeySource
    {
        private const int ModeFull = 1;
        private const int ModeLeft = 2;
        private const int ModeRight = 4;
        private static readonly HashSet<KeyLabel> FullKeyLabels = new HashSet<KeyLabel>(RDInputType_AsyncKeyboard.AllAsyncKeys);
        private static readonly HashSet<KeyLabel> LeftKeyLabels = new HashSet<KeyLabel>(RDInputType_AsyncKeyboard.LeftKeys);
        private static readonly HashSet<KeyLabel> RightKeyLabels = new HashSet<KeyLabel>(RDInputType_AsyncKeyboard.RightKeys);

        /// <summary>
        /// Gate for "只在关卡游玩时生效": the real gameplay window, excluding
        /// editor/autoplay/freeroam. When the option is unchecked Plugin uses the
        /// foreground-wide keyboard path instead and never asks this gate.
        /// </summary>
        public static bool IsLevelGameplayGateOpen()
        {
            scrController controller = scrController.instance;
            if (controller == null)
            {
                return false;
            }

            // The same gameplay window in which judgement accepts hit input.
            if (!controller.gameworld || controller.paused || controller.state != States.PlayerControl)
            {
                return false;
            }

            // Autoplay is not a human key press and must not produce key noise.
            if (RDC.auto)
            {
                return false;
            }

            if (ADOBase.isLevelEditor || ADOBase.isFreeroamScene)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Mode for "仅在关卡游玩时生效" unchecked: while the game is focused,
        /// every physical keyboard key-down produces feedback regardless of
        /// menu/countdown/pause/editor state. Mouse and gamepad are excluded.
        /// </summary>
        public static void CollectForegroundKeyboard(HashSet<KeyCode> destination)
        {
            destination.Clear();
            if (!Application.isFocused)
            {
                return;
            }

            KeyCode[] keys = KeyCatalog.Keys;
            for (int i = 0; i < keys.Length; i++)
            {
                if (Input.GetKeyDown(keys[i]))
                {
                    destination.Add(keys[i]);
                }
            }
        }

        /// <summary>
        /// Mode for "仅在关卡游玩时生效" unchecked: every physical keyboard
        /// key-up produces a release sound while the game window is focused.
        /// </summary>
        public static void CollectForegroundReleasedKeyboard(HashSet<KeyCode> destination)
        {
            destination.Clear();
            if (!Application.isFocused)
            {
                return;
            }

            KeyCode[] keys = KeyCatalog.Keys;
            for (int i = 0; i < keys.Length; i++)
            {
                if (Input.GetKeyUp(keys[i]))
                {
                    destination.Add(keys[i]);
                }
            }
        }

        /// <summary>
        /// Fills <paramref name="destination"/> with keyboard keys that the game
        /// counts as valid new presses this frame. It mirrors the source choice in
        /// scrPlayer.CountValidKeysPressed: global RDInput inputs normally, or the
        /// union of playerInputs sets in co-op/Switch mode. Joysticks, mouse
        /// buttons, synthetic any-key strings and unaccepted special keys are not
        /// included. Game key-limiter and special-key filtering happen inside the
        /// game's RDInputType implementations before this method sees the keys.
        ///
        /// Asynchronous input needs one extra safeguard: scrController.UpdateInput
        /// can process several native event timestamps per frame, and its public
        /// keyDownMask is cleared between them. Only the final timestamp group is
        /// visible in input.Main(WentDown) during LateUpdate. To avoid dropping
        /// earlier groups, we also read this frame's Unity key-downs through the
        /// game's own full-keyboard MainIgnoreActive path (the game itself still
        /// polls it while async mode is on), then restrict the result to the
        /// keyboard modes assigned to players. This stays conservative: it can
        /// under-report rare special keys, but it never invents a key-down.
        /// </summary>
        public static void CollectPressedKeys(HashSet<KeyCode> destination, bool clearDestination = true)
        {
            CollectKeys(destination, clearDestination, ButtonState.WentDown);
        }

        /// <summary>Game-recognised keyboard keys released this frame.</summary>
        public static void CollectReleasedKeys(HashSet<KeyCode> destination, bool clearDestination = true)
        {
            CollectKeys(destination, clearDestination, ButtonState.WentUp);
        }

        private static void CollectKeys(HashSet<KeyCode> destination, bool clearDestination, ButtonState state)
        {
            if (clearDestination)
            {
                destination.Clear();
            }

            if (RDInput.inputs == null)
            {
                return;
            }

            bool usePlayerInputs = (ADOBase.isSwitch && !Application.isEditor) || scrController.coopMode;
            int asyncModes = 0;
            if (usePlayerInputs)
            {
                // playerInputs is populated by RDInput.ReassignControllers in co-op.
                if (RDInput.playerInputs == null || RDInput.playerInputs.Count == 0)
                {
                    return;
                }

                for (int setIndex = 0; setIndex < RDInput.playerInputs.Count; setIndex++)
                {
                    HashSet<RDInputType> set = RDInput.playerInputs[setIndex];
                    if (set == null)
                    {
                        continue;
                    }

                    foreach (RDInputType input in set)
                    {
                        CollectFromInput(input, destination, ref asyncModes, state);
                    }
                }
            }
            else
            {
                List<RDInputType> inputs = RDInput.inputs;
                for (int i = 0; i < inputs.Count; i++)
                {
                    CollectFromInput(inputs[i], destination, ref asyncModes, state);
                }
            }

            if (asyncModes != 0)
            {
                CollectFrameLevelFallbackForAsync(asyncModes, destination, state);
            }
        }

        private static void CollectFromInput(RDInputType input, HashSet<KeyCode> destination, ref int asyncModes, ButtonState state)
        {
            if (input == null || !input.isActive)
            {
                return;
            }

            if (input is RDInputType_AsyncKeyboard)
            {
                int mode = ClassifyAsyncInput((RDInputType_AsyncKeyboard)input);
                if (mode == 0)
                {
                    return;
                }

                asyncModes |= mode;
                input.Main(state);
                AddSnapshot(state == ButtonState.WentUp ? input.releaseCount.keys : input.pressCount.keys, destination);
                return;
            }

            if (input is RDInputType_Keyboard)
            {
                // Main(WentDown) refreshes that input's press snapshot for this frame,
                // applying the input's own special-key and key-limiter rules.
                input.Main(state);
                AddSnapshot(state == ButtonState.WentUp ? input.releaseCount.keys : input.pressCount.keys, destination);
            }
        }

        private static int ClassifyAsyncInput(RDInputType_AsyncKeyboard input)
        {
            if (ReferenceEquals(input, RDInput.asyncKeyboardLeft))
            {
                return ModeLeft;
            }

            if (ReferenceEquals(input, RDInput.asyncKeyboardRight))
            {
                return ModeRight;
            }

            // RDInput.asyncKeyboard and any future full-keyboard instance use AllAsyncKeys.
            return ModeFull;
        }

        private static void CollectFrameLevelFallbackForAsync(int asyncModes, HashSet<KeyCode> destination, ButtonState state)
        {
            RDInputType_Keyboard keyboard = RDInput.keyboardInput;
            if (keyboard == null)
            {
                return;
            }

            // Async mode marks keyboardInput.isActive=false, but MainIgnoreActive is
            // still the game's own full-keyboard reader for this frame's Unity
            // key-down events. It applies the current key-limiter and special-key
            // filters without changing any game input state.
            keyboard.MainIgnoreActive(state);
            List<AnyKeyCode> pressed = state == ButtonState.WentUp
                ? keyboard.releaseCount.keys
                : keyboard.pressCount.keys;
            for (int i = 0; i < pressed.Count; i++)
            {
                object value = pressed[i].value;
                if (!(value is KeyCode))
                {
                    continue;
                }

                KeyCode key = (KeyCode)value;
                if (!KeyCatalog.IsKeyboardKey(key))
                {
                    continue;
                }

                KeyLabel label = SkyHookKeyMapper.UnityKeyToSkyHookKey(key);
                if (label == KeyLabel.Unknown)
                {
                    continue;
                }

                bool allowed =
                    ((asyncModes & ModeFull) != 0 && FullKeyLabels.Contains(label)) ||
                    ((asyncModes & ModeLeft) != 0 && LeftKeyLabels.Contains(label)) ||
                    ((asyncModes & ModeRight) != 0 && RightKeyLabels.Contains(label));
                if (allowed)
                {
                    destination.Add(key);
                }
            }
        }

        private static void AddSnapshot(List<AnyKeyCode> pressed, HashSet<KeyCode> destination)
        {
            for (int i = 0; i < pressed.Count; i++)
            {
                AddCanonicalKey(pressed[i], destination);
            }
        }

        private static void AddCanonicalKey(AnyKeyCode pressed, HashSet<KeyCode> destination)
        {
            object value = pressed.value;
            if (value is KeyCode)
            {
                KeyCode key = (KeyCode)value;
                if (KeyCatalog.IsKeyboardKey(key))
                {
                    destination.Add(key);
                }

                return;
            }

            // Async keyboard snapshots contain AsyncKeyCode(nativeKey, KeyLabel).
            // Use the game's public SkyHook mapper so a per-key switch for "A"
            // applies to both legacy Input and asynchronous input modes.
            if (value is AsyncKeyCode)
            {
                AsyncKeyCode asyncKey = (AsyncKeyCode)value;
                if (asyncKey.label == KeyLabel.Unknown)
                {
                    return;
                }

                KeyCode mapped = SkyHookKeyMapper.SkyHookKeyToUnityKey(asyncKey.label);
                if (KeyCatalog.IsKeyboardKey(mapped))
                {
                    destination.Add(mapped);
                }
            }
        }
    }
}
