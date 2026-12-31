using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using UnityEngine;
using ModEntry = UnityModManagerNet.UnityModManager.ModEntry;

namespace KeyboardSound.Bootstrap
{
    /// <summary>
    /// Stable UMM entry point. It checks/downloads the next release on a worker
    /// thread, installs it into Versions/&lt;version&gt;, then loads the selected core
    /// assembly from bytes and initializes it in this same process. The baseline
    /// loader and current payload remain untouched until a verified install succeeds.
    /// </summary>
    public static class Boot
    {
        public const string Version = "1.0.0";
        private const int StatePending = 0;
        private const int StateActivating = 1;
        private const int StateLoaded = 2;
        private const int StateFailed = 3;

        // These codes are passed across the reflection boundary to Plugin.
        private const int UpdateStatusUpToDate = 1;
        private const int UpdateStatusInstalled = 2;
        private const int UpdateStatusFailed = 3;
        private const int UpdateStatusNoRelease = 4;

        private static ModEntry _modEntry;
        private static int _state = StatePending;
        private static bool _userEnabled;
        private static string _failureMessage;
        private static volatile bool _workerDone;
        private static UpdateResult _workerResult;
        private static Exception _workerException;

        /// <summary>UMM EntryMethod (Info.json).</summary>
        public static bool Load(ModEntry modEntry)
        {
            if (modEntry == null)
            {
                return false;
            }

            _modEntry = modEntry;
            try
            {
                modEntry.OnToggle = OnToggle;
                modEntry.OnGUI = OnGUI;
                modEntry.OnHideGUI = OnHideGUI;
                modEntry.OnSaveGUI = OnSaveGUI;
                modEntry.OnUpdate = OnUpdate;
                modEntry.CustomRequirements = " · 正在检查更新… / Checking for updates…";

                var thread = new Thread(CheckWorker)
                {
                    IsBackground = true,
                    Name = "KeyboardSound.Update",
                };
                modEntry.Logger.Log(
                    "[Update] Bootstrap " + Version + " checking GitHub releases for " + UpdateService.Repository + ".");
                thread.Start();
                return true;
            }
            catch (Exception exception)
            {
                _modEntry = null;
                _state = StateFailed;
                modEntry.Logger.LogException("[Update] Bootstrap failed to start.", exception);
                return false;
            }
        }

        private static void CheckWorker()
        {
            try
            {
                _workerResult = UpdateService.CheckAndInstall(_modEntry.Path, new WebRequestUpdateTransport());
            }
            catch (Exception exception)
            {
                _workerException = exception;
            }
            finally
            {
                _workerDone = true;
            }
        }

        private static bool OnToggle(ModEntry modEntry, bool enabled)
        {
            if (_state == StateLoaded)
            {
                return true;
            }

            if (_state == StateFailed || _state == StateActivating)
            {
                return !enabled;
            }

            // UMM calls OnToggle(true) immediately after Load. Keep the enabled
            // intent and perform real activation once the update decision is done.
            _userEnabled = enabled;
            return true;
        }

        private static void OnUpdate(ModEntry modEntry, float deltaTime)
        {
            if (_state != StatePending || !_workerDone)
            {
                return;
            }

            _state = StateActivating;
            try
            {
                ActivateBestPayload();
            }
            catch (Exception exception)
            {
                _state = StateFailed;
                _failureMessage = "自动更新或加载失败，请查看 UMM 日志。 / Update or load failed; see the UMM log.";
                modEntry.CustomRequirements = " · Update failed; see UMM log";
                modEntry.Logger.LogException("[Update] Could not activate a KeyboardSound payload.", exception);
            }
        }

        private static void ActivateBestPayload()
        {
            UpdateResult result = _workerResult;
            if (_workerException != null)
            {
                _modEntry.Logger.LogException("[Update] Background update worker failed.", _workerException);
            }
            else if (result != null)
            {
                _modEntry.Logger.Log(
                    "[Update] Result " + result.Kind + ": " + result.Detail);
            }
            else
            {
                _modEntry.Logger.Error("[Update] Worker returned no result; keeping the installed payload.");
            }

            List<InstalledPayload> payloads = UpdateStore.Discover(_modEntry.Path);
            var candidates = new List<InstalledPayload>();
            if (result != null && !string.IsNullOrEmpty(result.PayloadDirectory))
            {
                foreach (InstalledPayload payload in payloads)
                {
                    if (!payload.Failed && PathsEqual(payload.Directory, result.PayloadDirectory))
                    {
                        candidates.Add(payload);
                        break;
                    }
                }
            }

            foreach (InstalledPayload payload in payloads)
            {
                if (!payload.Failed && !ContainsDirectory(candidates, payload.Directory))
                {
                    candidates.Add(payload);
                }
            }

            if (candidates.Count == 0)
            {
                throw new InvalidOperationException(
                    "No usable KeyboardSound payload was found under " + _modEntry.Path + ".");
            }

            Exception lastError = _workerException;
            foreach (InstalledPayload payload in candidates)
            {
                int status = MapStatus(result);
                if (status == UpdateStatusInstalled && result != null && payload.Version != result.RemoteVersion)
                {
                    // The freshly downloaded payload failed to activate, so this
                    // is the older fallback payload rather than the new release.
                    status = UpdateStatusFailed;
                }

                try
                {
                    ActivatePayload(payload, status);
                    _state = StateLoaded;
                    _failureMessage = null;
                    _modEntry.CustomRequirements = string.Empty;
                    _modEntry.Info.Version = UpdateVersion.Format(payload.Version);
                    if (result != null && result.Kind == UpdateOutcomeKind.Installed &&
                        payload.Version == result.RemoteVersion)
                    {
                        _modEntry.Logger.Log(
                            "[Update] Hot-applied KeyboardSound " + UpdateVersion.Format(payload.Version) +
                            " in the current game launch from " + payload.Directory + "; no restart is needed.");
                    }
                    else
                    {
                        _modEntry.Logger.Log(
                            "[Update] Loaded KeyboardSound " + UpdateVersion.Format(payload.Version) +
                            " from " + payload.Directory + ".");
                    }

                    return;
                }
                catch (Exception exception)
                {
                    Exception actual = exception is TargetInvocationException && exception.InnerException != null
                        ? exception.InnerException
                        : exception;
                    lastError = actual;
                    _modEntry.Logger.LogException(
                        "[Update] Payload " + UpdateVersion.Format(payload.Version) + " failed to activate; trying fallback.",
                        actual);
                    UpdateStore.MarkFailed(payload, actual.ToString());
                }
            }

            throw new InvalidOperationException("All installed KeyboardSound payloads failed to activate.", lastError);
        }

        private static void ActivatePayload(InstalledPayload payload, int updateStatus)
        {
            string corePath = Path.Combine(payload.Directory, UpdateStore.CoreAssemblyFileName);
            byte[] bytes = File.ReadAllBytes(corePath);
            Assembly assembly = Assembly.Load(bytes);
            Type plugin = assembly.GetType("KeyboardSound.Plugin", true, false);
            MethodInfo initialize = plugin.GetMethod(
                "InitializeFromBootstrap",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(ModEntry), typeof(string), typeof(int) },
                null);
            if (initialize == null)
            {
                throw new MissingMethodException("KeyboardSound.Plugin.InitializeFromBootstrap");
            }

            object loaded = initialize.Invoke(null, new object[] { _modEntry, payload.Directory, updateStatus });
            if (!(loaded is bool) || !(bool)loaded)
            {
                throw new InvalidOperationException("Core initialization returned false.");
            }

            if (_userEnabled)
            {
                if (_modEntry.OnToggle == null || !_modEntry.OnToggle(_modEntry, true))
                {
                    throw new InvalidOperationException("Core OnToggle(true) returned false.");
                }
            }
        }

        private static int MapStatus(UpdateResult result)
        {
            if (result == null)
            {
                return UpdateStatusFailed;
            }

            switch (result.Kind)
            {
                case UpdateOutcomeKind.UpToDate: return UpdateStatusUpToDate;
                case UpdateOutcomeKind.Installed: return UpdateStatusInstalled;
                case UpdateOutcomeKind.NoPublishedRelease: return UpdateStatusNoRelease;
                default: return UpdateStatusFailed;
            }
        }

        private static bool ContainsDirectory(List<InstalledPayload> items, string directory)
        {
            foreach (InstalledPayload item in items)
            {
                if (PathsEqual(item.Directory, directory))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool PathsEqual(string left, string right)
        {
            return !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right) &&
                string.Equals(
                    Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);
        }

        private static void OnGUI(ModEntry modEntry)
        {
            if (_state == StateLoaded)
            {
                return;
            }

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("KeyboardSound");
            GUILayout.Label(_state == StateFailed && !string.IsNullOrEmpty(_failureMessage)
                ? _failureMessage
                : "正在检查并自动安装更新… / Checking for and installing updates…");
            GUILayout.EndVertical();
        }

        private static void OnHideGUI(ModEntry modEntry)
        {
        }

        private static void OnSaveGUI(ModEntry modEntry)
        {
        }
    }
}
