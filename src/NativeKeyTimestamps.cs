using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using SkyHook;

namespace KeyboardSound
{
    internal readonly struct NativeKeyPress
    {
        public readonly KeyLabel Label;
        public readonly double TimeSeconds;

        public NativeKeyPress(KeyLabel label, double timeSeconds)
        {
            Label = label;
            TimeSeconds = timeSeconds;
        }
    }

    /// <summary>
    /// Optional native timestamp source for the game's asynchronous input.
    /// The game's SkyHook callback already runs on the native hook thread; this
    /// listener only enqueues immutable events. All state changes and sorting
    /// happen on the Unity main thread in DrainPresses/Clear.
    ///
    /// This is a passive observer. It never changes the game's key masks, input
    /// filtering, judgement state, or SkyHook lifecycle.
    /// </summary>
    internal static class NativeKeyTimestamps
    {
        private readonly struct NativeKeyEvent
        {
            public readonly long SortTicks;
            public readonly double TimeSeconds;
            public readonly KeyLabel Label;
            public readonly bool IsDown;

            public NativeKeyEvent(long sortTicks, double timeSeconds, KeyLabel label, bool isDown)
            {
                SortTicks = sortTicks;
                TimeSeconds = timeSeconds;
                Label = label;
                IsDown = isDown;
            }
        }

        private static readonly ConcurrentQueue<NativeKeyEvent> Queue = new ConcurrentQueue<NativeKeyEvent>();
        private static readonly HashSet<KeyLabel> HeldLabels = new HashSet<KeyLabel>();
        private static readonly List<NativeKeyEvent> EventScratch = new List<NativeKeyEvent>(64);
        private static int _captureEnabled;
        private static bool _attached;

        public static void Attach()
        {
            if (_attached)
            {
                return;
            }

            Volatile.Write(ref _captureEnabled, 0);
            ClearQueueAndHeld();
            SkyHookManager.KeyUpdated.AddListener(OnKeyUpdated);
            _attached = true;
        }

        public static void Detach()
        {
            if (_attached)
            {
                SkyHookManager.KeyUpdated.RemoveListener(OnKeyUpdated);
                _attached = false;
            }

            Volatile.Write(ref _captureEnabled, 0);
            ClearQueueAndHeld();
        }

        public static void SetCaptureEnabled(bool enabled)
        {
            Volatile.Write(ref _captureEnabled, enabled ? 1 : 0);
        }

        /// <summary>
        /// Moves all queued native events to the caller's list, sorted by the
        /// OS timestamp, and returns only newly pressed keys (held-key repeats
        /// are ignored). Key-up events update the held set but are not returned.
        /// Must be called from the Unity main thread.
        /// </summary>
        public static void DrainPresses(List<NativeKeyPress> destination)
        {
            EventScratch.Clear();
            NativeKeyEvent keyEvent;
            while (Queue.TryDequeue(out keyEvent))
            {
                EventScratch.Add(keyEvent);
            }

            if (EventScratch.Count > 1)
            {
                EventScratch.Sort((left, right) => left.SortTicks.CompareTo(right.SortTicks));
            }

            for (int i = 0; i < EventScratch.Count; i++)
            {
                NativeKeyEvent item = EventScratch[i];
                if (item.IsDown)
                {
                    if (HeldLabels.Add(item.Label))
                    {
                        destination.Add(new NativeKeyPress(item.Label, item.TimeSeconds));
                    }
                }
                else
                {
                    HeldLabels.Remove(item.Label);
                }
            }

            EventScratch.Clear();
        }

        public static void Clear()
        {
            ClearQueueAndHeld();
        }

        private static void ClearQueueAndHeld()
        {
            NativeKeyEvent ignored;
            while (Queue.TryDequeue(out ignored))
            {
            }

            HeldLabels.Clear();
        }

        private static void OnKeyUpdated(SkyHookEvent ev)
        {
            if (Volatile.Read(ref _captureEnabled) == 0)
            {
                return;
            }

            // Safety valve: normally the main thread drains every frame. Never
            // let an abnormal paused/unfocused session grow memory without bound.
            if (Queue.Count >= 4096)
            {
                return;
            }

            bool isDown = ev.Type == EventType.KeyPressed;
            if (!isDown && ev.Type != EventType.KeyReleased)
            {
                return;
            }

            double timeSeconds = (double)ev.TimeSec + (double)ev.TimeSubsecNano * 1e-9;
            Queue.Enqueue(new NativeKeyEvent(ev.GetTimeInTicks(), timeSeconds, ev.Label, isDown));
        }
    }
}
