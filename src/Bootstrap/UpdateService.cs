using System;
using System.Collections.Generic;
using System.IO;

namespace KeyboardSound.Bootstrap
{
    internal enum UpdateOutcomeKind
    {
        NoPublishedRelease,
        UpToDate,
        Installed,
        Failed,
    }

    internal sealed class UpdateResult
    {
        public UpdateOutcomeKind Kind { get; set; }
        public Version InstalledVersion { get; set; }
        public string PayloadDirectory { get; set; }
        public Version RemoteVersion { get; set; }
        public string Detail { get; set; }
    }

    /// <summary>
    /// Checks the public GitHub release, verifies both the checksum asset and
    /// GitHub's own sha256 digest when present, and installs into a versioned
    /// directory. All network and file I/O here is safe on a worker thread.
    /// </summary>
    internal static class UpdateService
    {
        public const string Repository = "Lixia5210/KeyboardSound-adofai-mod";
        public static readonly Uri LatestReleaseUri =
            new Uri("https://api.github.com/repos/" + Repository + "/releases/latest", UriKind.Absolute);

        private const long MaxMetadataBytes = 512L * 1024L;
        private const long MaxChecksumBytes = 64L * 1024L;
        private const long MaxPackageBytes = 64L * 1024L * 1024L;
        private const int MetadataTimeoutMs = 6000;
        private const int ChecksumTimeoutMs = 6000;
        private const int PackageTimeoutMs = 60000;

        public static UpdateResult CheckAndInstall(string modRoot, IUpdateTransport transport)
        {
            if (string.IsNullOrWhiteSpace(modRoot))
            {
                throw new ArgumentException("Mod root is required.", "modRoot");
            }

            if (transport == null)
            {
                throw new ArgumentNullException("transport");
            }

            modRoot = Path.GetFullPath(modRoot);
            List<InstalledPayload> initial = UpdateStore.Discover(modRoot);
            InstalledPayload highest = UpdateStore.HighestInstalled(initial);
            InstalledPayload usable = UpdateStore.BestUsable(initial);
            Version installedVersion = highest != null ? highest.Version : new Version(0, 0, 0, 0);

            byte[] metadata;
            try
            {
                metadata = transport.Download(
                    LatestReleaseUri,
                    MaxMetadataBytes,
                    "application/vnd.github+json",
                    MetadataTimeoutMs);
            }
            catch (UpdateHttpException exception) when (exception.StatusCode == 404)
            {
                return Result(
                    UpdateOutcomeKind.NoPublishedRelease,
                    usable,
                    null,
                    "GitHub has no published (non-draft, non-prerelease) release for " + Repository + ".");
            }
            catch (Exception exception)
            {
                return Result(
                    UpdateOutcomeKind.Failed,
                    usable,
                    highest != null ? highest.Version : null,
                    "Release metadata request failed; keeping the installed payload. " + exception.Message);
            }

            ReleaseManifest release;
            try
            {
                string json = new System.Text.UTF8Encoding(false).GetString(metadata);
                release = ReleaseManifest.Parse(json);
            }
            catch (Exception exception)
            {
                return Result(
                    UpdateOutcomeKind.Failed,
                    usable,
                    highest != null ? highest.Version : null,
                    "Release metadata is invalid; keeping the installed payload. " + exception.Message);
            }

            if (release.Version <= installedVersion)
            {
                if (highest != null && highest.Failed)
                {
                    return Result(
                        UpdateOutcomeKind.Failed,
                        usable,
                        release.Version,
                        "Version " + UpdateVersion.Format(highest.Version) +
                        " is already installed but marked as failed on its last load; " +
                        (usable != null ? "using " + UpdateVersion.Format(usable.Version) : "no usable fallback is available"));
                }

                return Result(
                    UpdateOutcomeKind.UpToDate,
                    usable,
                    release.Version,
                    "Installed " + UpdateVersion.Format(installedVersion) +
                    " is at least as new as GitHub release " + UpdateVersion.Format(release.Version) + ".");
            }

            try
            {
                ReleaseAsset package = release.SelectPackageAsset();
                ReleaseAsset checksum = release.SelectChecksumAsset();
                if (!string.Equals(package.Name, "KeyboardSound-" + UpdateVersion.Format(release.Version) + ".zip",
                        StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(package.Name, "KeyboardSound.zip", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Unexpected package asset name.");
                }

                byte[] checksumBytes = transport.Download(
                    checksum.DownloadUri,
                    MaxChecksumBytes,
                    "text/plain",
                    ChecksumTimeoutMs);
                string checksumText = new System.Text.UTF8Encoding(false).GetString(checksumBytes);
                string expected = Sha256Text.ParseChecksumForAsset(checksumText, package.Name);
                string apiDigest = ReleaseManifest.ExtractApiSha256Digest(package);
                if (apiDigest != null && !string.Equals(apiDigest, expected, StringComparison.Ordinal))
                {
                    throw new InvalidDataException(
                        "SHA256SUMS.txt conflicts with the GitHub API asset digest.");
                }

                byte[] packageBytes = transport.Download(
                    package.DownloadUri,
                    MaxPackageBytes,
                    "application/octet-stream",
                    PackageTimeoutMs);
                if (package.Size > 0 && packageBytes.LongLength != package.Size)
                {
                    throw new InvalidDataException(
                        "Downloaded package size does not match the GitHub release asset size.");
                }

                string actual = Sha256Text.Compute(packageBytes);
                if (!string.Equals(actual, expected, StringComparison.Ordinal))
                {
                    throw new InvalidDataException("Downloaded package SHA-256 does not match SHA256SUMS.txt.");
                }

                string installDetail;
                UpdatePackage.Install(modRoot, release.Version, packageBytes, expected, out installDetail);
                List<InstalledPayload> after = UpdateStore.Discover(modRoot);
                InstalledPayload chosen = UpdateStore.BestUsable(after);
                if (chosen == null || chosen.Version != release.Version)
                {
                    throw new InvalidDataException("Installed payload was not discovered after installation.");
                }

                return Result(
                    UpdateOutcomeKind.Installed,
                    chosen,
                    release.Version,
                    "Downloaded and verified " + package.Name + " (SHA-256 " + actual + "). " + installDetail);
            }
            catch (Exception exception)
            {
                return Result(
                    UpdateOutcomeKind.Failed,
                    usable,
                    release.Version,
                    "Update " + UpdateVersion.Format(release.Version) +
                    " was not installed; keeping the installed payload. " + exception.Message);
            }
        }

        private static UpdateResult Result(
            UpdateOutcomeKind kind,
            InstalledPayload payload,
            Version remoteVersion,
            string detail)
        {
            return new UpdateResult
            {
                Kind = kind,
                InstalledVersion = payload != null ? payload.Version : null,
                PayloadDirectory = payload != null ? payload.Directory : null,
                RemoteVersion = remoteVersion,
                Detail = detail ?? string.Empty,
            };
        }
    }
}
