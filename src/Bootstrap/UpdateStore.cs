using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KeyboardSound.Bootstrap
{
    internal sealed class InstalledPayload
    {
        public Version Version { get; set; }
        public string Directory { get; set; }
        public bool IsVersioned { get; set; }
        public bool Failed { get; set; }
    }

    /// <summary>
    /// Layout:
    ///   Mods/KeyboardSound/                    baseline payload installed by UMM
    ///   Mods/KeyboardSound/Versions/1.0.1/    atomically installed update payload
    /// User files (Settings.xml, CustomSounds) always stay in the baseline root.
    /// </summary>
    internal static class UpdateStore
    {
        public const string CoreAssemblyFileName = "KeyboardSound.Core.dll";
        public const string LoaderAssemblyFileName = "KeyboardSound.dll";
        public const string VersionsDirectoryName = "Versions";
        public const string FailedMarkerName = ".load-failed";

        public static List<InstalledPayload> Discover(string modRoot)
        {
            var result = new List<InstalledPayload>();
            InstalledPayload baseline = ReadPayload(modRoot, false);
            if (baseline != null)
            {
                result.Add(baseline);
            }

            string versionsRoot = Path.Combine(modRoot, VersionsDirectoryName);
            if (!Directory.Exists(versionsRoot))
            {
                return result;
            }

            foreach (string directory in Directory.GetDirectories(versionsRoot))
            {
                Version folderVersion;
                if (!UpdateVersion.TryParse(Path.GetFileName(directory), out folderVersion))
                {
                    continue;
                }

                InstalledPayload payload = ReadPayload(directory, true);
                if (payload == null || payload.Version != folderVersion)
                {
                    continue;
                }

                payload.Failed = File.Exists(Path.Combine(directory, FailedMarkerName));
                result.Add(payload);
            }

            result.Sort((left, right) =>
            {
                int compare = right.Version.CompareTo(left.Version);
                if (compare != 0)
                {
                    return compare;
                }

                return right.IsVersioned.CompareTo(left.IsVersioned);
            });
            return result;
        }

        public static InstalledPayload HighestInstalled(List<InstalledPayload> payloads)
        {
            // Discover returns descending order and failed versions remain in the
            // list so the same broken package is not downloaded on every launch.
            return payloads != null && payloads.Count > 0 ? payloads[0] : null;
        }

        public static InstalledPayload BestUsable(List<InstalledPayload> payloads)
        {
            if (payloads == null)
            {
                return null;
            }

            foreach (InstalledPayload payload in payloads)
            {
                if (!payload.Failed)
                {
                    return payload;
                }
            }

            return null;
        }

        public static void MarkFailed(InstalledPayload payload, string reason)
        {
            if (payload == null || !payload.IsVersioned || string.IsNullOrEmpty(payload.Directory))
            {
                return;
            }

            try
            {
                string text = DateTime.UtcNow.ToString("o") + Environment.NewLine + (reason ?? string.Empty);
                File.WriteAllText(Path.Combine(payload.Directory, FailedMarkerName), text, new UTF8Encoding(false));
            }
            catch
            {
                // Failure to persist the marker must not prevent fallback.
            }
        }

        private static InstalledPayload ReadPayload(string directory, bool isVersioned)
        {
            try
            {
                string infoPath = Path.Combine(directory, "Info.json");
                string corePath = Path.Combine(directory, CoreAssemblyFileName);
                string soundsPath = Path.Combine(directory, "Resources", "Sounds");
                if (!File.Exists(infoPath) || !File.Exists(corePath) || !Directory.Exists(soundsPath))
                {
                    return null;
                }

                JsonValue info = SimpleJson.Parse(File.ReadAllText(infoPath, Encoding.UTF8));
                if (info.Kind != JsonKind.Object ||
                    !string.Equals(info.Property("Id").AsString(), "KeyboardSound", StringComparison.Ordinal))
                {
                    return null;
                }

                Version version;
                if (!UpdateVersion.TryParse(info.Property("Version").AsString(), out version))
                {
                    return null;
                }

                return new InstalledPayload
                {
                    Version = version,
                    Directory = Path.GetFullPath(directory),
                    IsVersioned = isVersioned,
                    Failed = false,
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
