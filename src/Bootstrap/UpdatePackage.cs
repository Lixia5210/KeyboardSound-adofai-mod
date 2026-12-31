using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace KeyboardSound.Bootstrap
{
    internal static class UpdatePackage
    {
        public const string CacheDirectoryName = "UpdateCache";
        private const int MaxEntries = 1024;
        private const long MaxExtractedFileBytes = 64L * 1024L * 1024L;
        private const long MaxExtractedTotalBytes = 128L * 1024L * 1024L;
        private const int MinimumWavCount = 210;

        /// <summary>
        /// Verifies and extracts a release into Versions/&lt;version&gt;, swaps the
        /// loader for the next launch, and returns the installed payload path.
        /// The currently loaded loader and core are never overwritten here.
        /// </summary>
        public static InstalledPayload Install(
            string modRoot,
            Version version,
            byte[] zipBytes,
            string expectedSha256,
            out string detail)
        {
            if (string.IsNullOrEmpty(modRoot))
            {
                throw new ArgumentException("Mod root is required.", "modRoot");
            }

            if (zipBytes == null || zipBytes.Length == 0)
            {
                throw new InvalidDataException("Downloaded package is empty.");
            }

            if (!ReleaseManifest.IsSha256Hex(expectedSha256))
            {
                throw new InvalidDataException("Expected SHA-256 is invalid.");
            }

            string cacheRoot = Path.Combine(modRoot, CacheDirectoryName);
            string runDirectory = Path.Combine(cacheRoot, "run-" + Guid.NewGuid().ToString("N"));
            string extractDirectory = Path.Combine(runDirectory, "extract");
            Directory.CreateDirectory(extractDirectory);
            try
            {
                ExtractArchive(zipBytes, extractDirectory);
                string packageRoot = FindPackageRoot(extractDirectory);
                ValidatePackage(packageRoot, version);

                string versionsRoot = Path.GetFullPath(Path.Combine(modRoot, UpdateStore.VersionsDirectoryName));
                Directory.CreateDirectory(versionsRoot);
                string destination = Path.GetFullPath(Path.Combine(versionsRoot, UpdateVersion.Format(version)));
                string versionsPrefix = versionsRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                if (!destination.StartsWith(versionsPrefix, StringComparison.OrdinalIgnoreCase) ||
                    destination.Length <= versionsPrefix.Length)
                {
                    throw new InvalidDataException("Resolved version directory is outside Versions.");
                }

                if (Directory.Exists(destination))
                {
                    // A directory not recognized by Discover is an incomplete or
                    // corrupt staging result, never user data.
                    Directory.Delete(destination, true);
                }

                Directory.Move(packageRoot, destination);
                bool loaderUpdated = TryUpdateLoaderForNextLaunch(modRoot, destination);
                detail = "Package verified and installed to " + destination +
                    "; baseline loader " + (loaderUpdated ? "updated for next launch." : "was already current or could not be replaced.");
                return new InstalledPayload
                {
                    Version = version,
                    Directory = destination,
                    IsVersioned = true,
                    Failed = false,
                };
            }
            finally
            {
                TryDeleteDirectory(runDirectory);
                TryDeleteEmptyDirectory(cacheRoot);
            }
        }

        private static void ExtractArchive(byte[] zipBytes, string extractDirectory)
        {
            string extractRoot = Path.GetFullPath(extractDirectory);
            string extractPrefix = extractRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            long total = 0;
            int fileCount = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (var stream = new MemoryStream(zipBytes, false))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, false))
            {
                if (archive.Entries.Count > MaxEntries)
                {
                    throw new InvalidDataException("Package contains too many entries.");
                }

                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string raw = (entry.FullName ?? string.Empty).Replace('\\', '/');
                    bool directoryEntry = raw.EndsWith("/", StringComparison.Ordinal);
                    string relative = directoryEntry ? raw.TrimEnd('/') : raw;
                    ValidateRelativePath(relative);
                    if (!seen.Add(relative))
                    {
                        throw new InvalidDataException("Package contains duplicate path: " + relative);
                    }

                    string destination = Path.GetFullPath(
                        Path.Combine(extractRoot, relative.Replace('/', Path.DirectorySeparatorChar)));
                    if (!destination.StartsWith(extractPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Zip entry escapes the extraction directory: " + raw);
                    }

                    if (directoryEntry)
                    {
                        Directory.CreateDirectory(destination);
                        continue;
                    }

                    fileCount++;
                    if (fileCount > MaxEntries)
                    {
                        throw new InvalidDataException("Package contains too many files.");
                    }

                    if (entry.Length < 0 || entry.Length > MaxExtractedFileBytes)
                    {
                        throw new InvalidDataException("Package entry is too large: " + raw);
                    }

                    total += entry.Length;
                    if (total > MaxExtractedTotalBytes)
                    {
                        throw new InvalidDataException("Package expands beyond the size limit.");
                    }

                    string parent = Path.GetDirectoryName(destination);
                    if (!string.IsNullOrEmpty(parent))
                    {
                        Directory.CreateDirectory(parent);
                    }

                    long written = 0;
                    using (Stream input = entry.Open())
                    using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[81920];
                        int read;
                        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            written += read;
                            if (written > MaxExtractedFileBytes || total - entry.Length + written > MaxExtractedTotalBytes)
                            {
                                throw new InvalidDataException("Package entry expands beyond the size limit: " + raw);
                            }

                            output.Write(buffer, 0, read);
                        }
                    }

                    if (written != entry.Length)
                    {
                        throw new InvalidDataException("Package entry length mismatch: " + raw);
                    }
                }
            }
        }

        private static void ValidateRelativePath(string relative)
        {
            if (string.IsNullOrEmpty(relative) || relative[0] == '/' || relative.IndexOf('\0') >= 0 ||
                relative.IndexOf(':') >= 0)
            {
                throw new InvalidDataException("Unsafe zip entry path: " + relative);
            }

            string[] segments = relative.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (segment.Length == 0 || segment == "." || segment == ".." ||
                    segment.EndsWith(" ", StringComparison.Ordinal) ||
                    segment.EndsWith(".", StringComparison.Ordinal))
                {
                    throw new InvalidDataException("Unsafe zip entry path: " + relative);
                }
            }
        }

        private static string FindPackageRoot(string extractDirectory)
        {
            string root = Path.GetFullPath(extractDirectory);
            if (File.Exists(Path.Combine(root, "Info.json")))
            {
                return root;
            }

            string[] directories = Directory.GetDirectories(root);
            if (directories.Length == 1 && File.Exists(Path.Combine(directories[0], "Info.json")))
            {
                return Path.GetFullPath(directories[0]);
            }

            throw new InvalidDataException("Zip does not contain one KeyboardSound package root.");
        }

        private static void ValidatePackage(string packageRoot, Version expectedVersion)
        {
            JsonValue info = SimpleJson.Parse(File.ReadAllText(Path.Combine(packageRoot, "Info.json"), Encoding.UTF8));
            if (info.Kind != JsonKind.Object ||
                !string.Equals(info.Property("Id").AsString(), "KeyboardSound", StringComparison.Ordinal))
            {
                throw new InvalidDataException("Package Info.json has an unexpected mod id.");
            }

            Version infoVersion;
            if (!UpdateVersion.TryParse(info.Property("Version").AsString(), out infoVersion) ||
                infoVersion != expectedVersion)
            {
                throw new InvalidDataException("Package Info.json version does not match the release tag.");
            }

            JsonValue assemblyName = info.OptionalProperty("AssemblyName");
            JsonValue entryMethod = info.OptionalProperty("EntryMethod");
            if (assemblyName != null && assemblyName.Kind != JsonKind.Null &&
                !string.Equals(assemblyName.AsString(), UpdateStore.LoaderAssemblyFileName, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Package AssemblyName is not " + UpdateStore.LoaderAssemblyFileName + ".");
            }

            if (entryMethod != null && entryMethod.Kind != JsonKind.Null &&
                !string.Equals(entryMethod.AsString(), "KeyboardSound.Bootstrap.Boot.Load", StringComparison.Ordinal))
            {
                throw new InvalidDataException("Package EntryMethod is not the KeyboardSound updater bootstrap.");
            }

            RequireNonEmptyFile(Path.Combine(packageRoot, UpdateStore.LoaderAssemblyFileName));
            RequireNonEmptyFile(Path.Combine(packageRoot, UpdateStore.CoreAssemblyFileName));
            RequireNonEmptyFile(Path.Combine(packageRoot, "Resources", "Sounds", "LICENSE.txt"));
            RequireNonEmptyFile(Path.Combine(packageRoot, "Resources", "Sounds", "CREDITS.md"));
            RequireNonEmptyFile(Path.Combine(packageRoot, "CustomSounds", "README.txt"));

            string sounds = Path.Combine(packageRoot, "Resources", "Sounds");
            int wavCount = Directory.GetFiles(sounds, "*.wav", SearchOption.AllDirectories).Length;
            if (wavCount < MinimumWavCount)
            {
                throw new InvalidDataException(
                    "Package is missing built-in WAVs: expected at least " + MinimumWavCount + ", found " + wavCount + ".");
            }
        }

        private static void RequireNonEmptyFile(string path)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0)
            {
                throw new InvalidDataException("Package is missing required file: " + path);
            }
        }

        /// <summary>
        /// UMM loads the launcher from a .cache copy, so the baseline loader on
        /// disk can be replaced while the current launcher keeps executing.
        /// If replacement is blocked, the already-installed loader remains in
        /// place and the payload update is still usable when the contracts match.
        /// </summary>
        private static bool TryUpdateLoaderForNextLaunch(string modRoot, string installedPayload)
        {
            try
            {
                string currentPath = Path.Combine(modRoot, UpdateStore.LoaderAssemblyFileName);
                string nextPath = Path.Combine(installedPayload, UpdateStore.LoaderAssemblyFileName);
                byte[] next = File.ReadAllBytes(nextPath);
                if (File.Exists(currentPath))
                {
                    byte[] current = File.ReadAllBytes(currentPath);
                    if (BytesEqual(current, next))
                    {
                        return true;
                    }
                }

                string temporary = currentPath + ".update-" + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllBytes(temporary, next);
                    if (File.Exists(currentPath))
                    {
                        try
                        {
                            File.Replace(temporary, currentPath, null, true);
                        }
                        catch (PlatformNotSupportedException)
                        {
                            File.Delete(currentPath);
                            File.Move(temporary, currentPath);
                        }
                    }
                    else
                    {
                        File.Move(temporary, currentPath);
                    }

                    return true;
                }
                finally
                {
                    TryDeleteFile(temporary);
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
            }
        }

        private static void TryDeleteEmptyDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
                {
                    Directory.Delete(path, false);
                }
            }
            catch
            {
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }
    }
}
