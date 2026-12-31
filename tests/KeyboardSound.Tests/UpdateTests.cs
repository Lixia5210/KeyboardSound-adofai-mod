using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using KeyboardSound.Bootstrap;

internal static class UpdateTests
{
    private const string ReleaseBase =
        "https://github.com/Lixia5210/KeyboardSound-adofai-mod/releases/download/";

    public static void TestParsing()
    {
        Version version;
        Check(UpdateVersion.TryParse("v1.2.3", out version) && UpdateVersion.Format(version) == "1.2.3",
            "v-prefixed stable tag must normalize");
        Check(UpdateVersion.TryParse("1.2.3.4", out version) && UpdateVersion.Format(version) == "1.2.3.4",
            "four-part stable version must parse");
        Check(!UpdateVersion.TryParse("1.2", out version), "two-part version must be rejected");
        Check(!UpdateVersion.TryParse("1.2.3-beta", out version), "pre-release text must be rejected");
        Check(!UpdateVersion.TryParse("release-1.2.3", out version), "arbitrary tag prefix must be rejected");
        Check(UpdateVersion.TryParse("v1.10.0", out version) && version > new Version(1, 9, 9, 0),
            "numeric rather than lexical version ordering must be used");

        JsonValue json = SimpleJson.Parse(
            "{\"url\":\"https:\\/\\/github.com\\/a\\/b\",\"flag\":true,\"count\":42,\"text\":\"a\\nb\",\"items\":[null,false]}");
        Check(json.Property("url").AsString() == "https://github.com/a/b", "JSON escaped slash must decode");
        Check(json.Property("flag").AsBoolean(), "JSON boolean must parse");
        Check(json.Property("count").AsInt64() == 42, "JSON integer must parse");
        Check(json.Property("text").AsString() == "a\nb", "JSON newline escape must decode");
        Check(json.Property("items").AsArray().Count == 2, "JSON array must parse");
        Throws<FormatException>(() => SimpleJson.Parse("{\"x\":1,\"x\":2}"), "duplicate JSON properties must fail");
        Throws<FormatException>(() => SimpleJson.Parse("{\"x\":\"unterminated}"), "invalid JSON must fail");

        byte[] package = BuildPackage("1.0.1");
        string hash = Sha256Text.Compute(package);
        string releaseJson = BuildReleaseJson("1.0.1", package, MakeChecksum(package, "1.0.1"), true, hash);
        ReleaseManifest release = ReleaseManifest.Parse(releaseJson);
        Check(release.Version == new Version(1, 0, 1, 0), "release tag must become version 1.0.1");
        ReleaseAsset packageAsset = release.SelectPackageAsset();
        Check(packageAsset.Name == "KeyboardSound-1.0.1.zip", "exact versioned zip asset must be selected");
        Check(packageAsset.Size == package.Length, "release asset size must parse");
        Check(ReleaseManifest.ExtractApiSha256Digest(packageAsset) == hash, "API sha256 digest must parse");
        Check(release.SelectChecksumAsset().Name == "SHA256SUMS.txt", "checksum asset must be selected");
        Throws<InvalidDataException>(
            () => ReleaseManifest.Parse(releaseJson.Replace("https://github.com/Lixia5210/KeyboardSound-adofai-mod/releases/download/",
                "https://evil.example/")),
            "asset outside the KeyboardSound repository must be rejected");
        Throws<FormatException>(
            () => ReleaseManifest.Parse(releaseJson.Replace("\"draft\":false", "\"draft\":true")),
            "draft release must be rejected");

        string checksumText = "# comment\n" + hash.ToUpperInvariant() + " *KeyboardSound-1.0.1.zip\n";
        Check(Sha256Text.ParseChecksumForAsset(checksumText, "KeyboardSound-1.0.1.zip") == hash,
            "sha256sum text mode and comments must parse");
        Throws<InvalidDataException>(() => Sha256Text.ParseChecksumForAsset("", "KeyboardSound-1.0.1.zip"),
            "missing checksum entry must fail");
        string other = new string('b', 64);
        Throws<InvalidDataException>(
            () => Sha256Text.ParseChecksumForAsset(hash + "  KeyboardSound-1.0.1.zip\n" + other +
                                                    "  KeyboardSound-1.0.1.zip\n", "KeyboardSound-1.0.1.zip"),
            "conflicting checksum entries must fail");
    }

    public static void TestSuccessfulInstall()
    {
        string root = NewRoot();
        try
        {
            byte[] package = BuildPackage("1.0.1");
            string checksum = MakeChecksum(package, "1.0.1");
            string hash = Sha256Text.Compute(package);
            var fake = new FakeTransport();
            SeedRelease(fake, "1.0.1", package, checksum, true, hash);

            UpdateResult result = UpdateService.CheckAndInstall(root, fake);
            Check(result.Kind == UpdateOutcomeKind.Installed, "newer release should install, got " + result.Kind + ": " + result.Detail);
            Check(result.InstalledVersion == new Version(1, 0, 1, 0), "installed version should be 1.0.1");
            Check(result.RemoteVersion == new Version(1, 0, 1, 0), "remote version should be 1.0.1");
            string installed = Path.Combine(root, "Versions", "1.0.1");
            Check(PathsEqual(result.PayloadDirectory, installed), "payload should be in Versions/1.0.1");
            Check(File.ReadAllText(Path.Combine(installed, "KeyboardSound.Core.dll")) == "CORE-1.0.1",
                "new core bytes must be installed");
            Check(File.Exists(Path.Combine(installed, "Resources", "Sounds", "LICENSE.txt")),
                "new resources must be installed");
            Check(File.ReadAllText(Path.Combine(root, "KeyboardSound.Core.dll")) == "CORE-1.0.0",
                "baseline core must remain as rollback");
            Check(File.ReadAllText(Path.Combine(root, "KeyboardSound.dll")) == "LOADER-1.0.1",
                "baseline loader should be staged for the next launch");
            Check(File.ReadAllText(Path.Combine(root, "Info.json")).Contains("\"Version\":\"1.0.0\""),
                "baseline Info.json must stay paired with the baseline fallback payload");
            Check(fake.Requests.Count == 3, "expected metadata, checksum and package requests");
            Check(fake.Requests[0] == UpdateService.LatestReleaseUri, "first request must be latest-release metadata");
            Check(!Directory.Exists(Path.Combine(root, "UpdateCache")), "temporary extraction directory must be removed");

            List<InstalledPayload> discovered = UpdateStore.Discover(root);
            Check(discovered.Count == 2 && discovered[0].Version == new Version(1, 0, 1, 0) &&
                  discovered[0].IsVersioned && discovered[0].Directory == installed && !discovered[0].Failed,
                "versioned payload must sort ahead of the baseline");
            Check(discovered[1].Version == new Version(1, 0, 0, 0) && !discovered[1].IsVersioned,
                "baseline payload must remain discoverable");

            fake.Requests.Clear();
            UpdateResult again = UpdateService.CheckAndInstall(root, fake);
            Check(again.Kind == UpdateOutcomeKind.UpToDate, "same remote version must be up to date");
            Check(fake.Requests.Count == 1, "up-to-date check must not download package or checksum");

            UpdateStore.MarkFailed(discovered[0], "simulated load failure");
            discovered = UpdateStore.Discover(root);
            Check(discovered[0].Failed, "failed version marker must be discovered");
            Check(UpdateStore.HighestInstalled(discovered).Version == new Version(1, 0, 1, 0),
                "failed version still counts as installed to avoid redownload loops");
            Check(UpdateStore.BestUsable(discovered).Version == new Version(1, 0, 0, 0),
                "failed version must not be selected for activation");

            fake.Requests.Clear();
            UpdateResult failedAgain = UpdateService.CheckAndInstall(root, fake);
            Check(failedAgain.Kind == UpdateOutcomeKind.Failed &&
                  failedAgain.InstalledVersion == new Version(1, 0, 0, 0),
                "a version marked failed must keep the older usable payload");
        }
        finally
        {
            Cleanup(root);
        }
    }

    public static void TestFailuresAndFallback()
    {
        string root = NewRoot();
        try
        {
            var offline = new FakeTransport { Offline = true };
            UpdateResult result = UpdateService.CheckAndInstall(root, offline);
            Check(result.Kind == UpdateOutcomeKind.Failed && result.InstalledVersion == new Version(1, 0, 0, 0) &&
                  PathsEqual(result.PayloadDirectory, root),
                "offline startup must keep the baseline usable payload");
            Check(!Directory.Exists(Path.Combine(root, "Versions")), "failed metadata check must not create versions");

            var noRelease = new FakeTransport();
            result = UpdateService.CheckAndInstall(root, noRelease);
            Check(result.Kind == UpdateOutcomeKind.NoPublishedRelease, "404 latest release must be reported as no release");

            byte[] sameVersion = BuildPackage("1.0.0");
            var sameTransport = new FakeTransport();
            SeedRelease(sameTransport, "1.0.0", sameVersion, MakeChecksum(sameVersion, "1.0.0"), true, null);
            result = UpdateService.CheckAndInstall(root, sameTransport);
            Check(result.Kind == UpdateOutcomeKind.UpToDate && sameTransport.Requests.Count == 1,
                "same-version release must not download or install");

            byte[] package = BuildPackage("1.0.1");
            var badChecksum = new FakeTransport();
            SeedRelease(badChecksum, "1.0.1", package, MakeChecksum(package, "1.0.1"), true, null);
            byte[] tampered = (byte[])package.Clone();
            tampered[tampered.Length / 2] ^= 0x40;
            badChecksum.Responses[ReleaseBase + "v1.0.1/KeyboardSound-1.0.1.zip"] = tampered;
            result = UpdateService.CheckAndInstall(root, badChecksum);
            Check(result.Kind == UpdateOutcomeKind.Failed &&
                  result.Detail.IndexOf("SHA-256", StringComparison.OrdinalIgnoreCase) >= 0,
                "checksum mismatch must fail");
            Check(!Directory.Exists(Path.Combine(root, "Versions", "1.0.1")),
                "checksum mismatch must not leave an installed version");

            var missingChecksum = new FakeTransport();
            SeedRelease(missingChecksum, "1.0.1", package, "", false, null);
            result = UpdateService.CheckAndInstall(root, missingChecksum);
            Check(result.Kind == UpdateOutcomeKind.Failed, "missing checksum asset must fail closed");

            var digestConflict = new FakeTransport();
            SeedRelease(digestConflict, "1.0.1", package, MakeChecksum(package, "1.0.1"), true, new string('a', 64));
            result = UpdateService.CheckAndInstall(root, digestConflict);
            Check(result.Kind == UpdateOutcomeKind.Failed && digestConflict.Requests.Count == 2,
                "checksum/API digest conflict must fail before downloading the package");

            byte[] zipSlip = BuildPackage("1.0.1", "../evil.txt");
            var unsafeZip = new FakeTransport();
            SeedRelease(unsafeZip, "1.0.1", zipSlip, MakeChecksum(zipSlip, "1.0.1"), true, null);
            result = UpdateService.CheckAndInstall(root, unsafeZip);
            Check(result.Kind == UpdateOutcomeKind.Failed, "zip traversal must fail");
            Check(!Directory.Exists(Path.Combine(root, "Versions", "1.0.1")),
                "unsafe zip must not become a versioned payload");
            Check(!Directory.EnumerateFiles(root, "evil.txt", SearchOption.AllDirectories).Any(),
                "unsafe zip entry must not be extracted");
            Check(File.ReadAllText(Path.Combine(root, "KeyboardSound.Core.dll")) == "CORE-1.0.0" &&
                  PathsEqual(result.PayloadDirectory, root),
                "all failed updates must leave the baseline payload selected");
        }
        finally
        {
            Cleanup(root);
        }
    }

    private static string NewRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "KeyboardSound.UpdateTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "Resources", "Sounds"));
        Directory.CreateDirectory(Path.Combine(root, "CustomSounds"));
        File.WriteAllText(Path.Combine(root, "Info.json"),
            "{\"Id\":\"KeyboardSound\",\"Version\":\"1.0.0\",\"AssemblyName\":\"KeyboardSound.dll\",\"EntryMethod\":\"KeyboardSound.Bootstrap.Boot.Load\"}",
            new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(root, "KeyboardSound.Core.dll"), "CORE-1.0.0", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(root, "KeyboardSound.dll"), "LOADER-1.0.0", new UTF8Encoding(false));
        File.WriteAllBytes(Path.Combine(root, "Resources", "Sounds", "dummy.wav"), new byte[] { 1 });
        return root;
    }

    private static byte[] BuildPackage(string version, string extraEntry = null)
    {
        using (var output = new MemoryStream())
        {
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                string root = "KeyboardSound/";
                AddText(zip, root + "Info.json",
                    "{\"Id\":\"KeyboardSound\",\"Version\":\"" + version +
                    "\",\"AssemblyName\":\"KeyboardSound.dll\",\"EntryMethod\":\"KeyboardSound.Bootstrap.Boot.Load\"}");
                AddText(zip, root + "KeyboardSound.Core.dll", "CORE-" + version);
                AddText(zip, root + "KeyboardSound.dll", "LOADER-" + version);
                AddText(zip, root + "Resources/Sounds/LICENSE.txt", "license");
                AddText(zip, root + "Resources/Sounds/CREDITS.md", "credits");
                AddText(zip, root + "CustomSounds/README.txt", "readme");
                for (int i = 0; i < 210; i++)
                {
                    AddText(zip, root + "Resources/Sounds/mechanical/letter-" + i.ToString("000") + ".wav", string.Empty);
                }

                if (extraEntry != null)
                {
                    AddText(zip, root + extraEntry, "unsafe");
                }
            }

            return output.ToArray();
        }
    }

    private static void AddText(ZipArchive zip, string name, string text)
    {
        ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
        using (Stream stream = entry.Open())
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }
    }

    private static string MakeChecksum(byte[] package, string version)
    {
        return Sha256Text.Compute(package) + "  KeyboardSound-" + version + ".zip\n";
    }

    private static void SeedRelease(
        FakeTransport transport,
        string version,
        byte[] package,
        string checksumText,
        bool includeChecksumAsset,
        string digestOverride)
    {
        byte[] checksumBytes = new UTF8Encoding(false).GetBytes(checksumText ?? string.Empty);
        string digest = digestOverride ?? Sha256Text.Compute(package);
        transport.Responses[UpdateService.LatestReleaseUri.AbsoluteUri] = new UTF8Encoding(false).GetBytes(
            BuildReleaseJson(version, package, checksumText, includeChecksumAsset, digest));
        string tag = "v" + version;
        string packageUrl = ReleaseBase + tag + "/KeyboardSound-" + version + ".zip";
        string checksumUrl = ReleaseBase + tag + "/SHA256SUMS.txt";
        transport.Responses[packageUrl] = package;
        transport.Responses[checksumUrl] = checksumBytes;
    }

    private static string BuildReleaseJson(
        string version,
        byte[] package,
        string checksumText,
        bool includeChecksumAsset,
        string digest)
    {
        string tag = "v" + version;
        string assetBase = ReleaseBase + tag + "/";
        string packageAsset =
            "{\"name\":\"KeyboardSound-" + version + ".zip\",\"browser_download_url\":\"" + assetBase +
            "KeyboardSound-" + version + ".zip\",\"size\":" + package.Length +
            (string.IsNullOrEmpty(digest) ? string.Empty : ",\"digest\":\"sha256:" + digest + "\"") + "}";
        string checksumAsset =
            "{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"" + assetBase +
            "SHA256SUMS.txt\",\"size\":" + new UTF8Encoding(false).GetByteCount(checksumText ?? string.Empty) + "}";
        string assets = packageAsset + (includeChecksumAsset ? "," + checksumAsset : string.Empty);
        return "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":false,\"assets\":[" + assets + "]}";
    }

    private sealed class FakeTransport : IUpdateTransport
    {
        public readonly Dictionary<string, byte[]> Responses = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        public readonly List<Uri> Requests = new List<Uri>();
        public bool Offline;

        public byte[] Download(Uri uri, long maxBytes, string accept, int timeoutMs)
        {
            Requests.Add(uri);
            if (Offline)
            {
                throw new UpdateHttpException(0, "simulated offline", null);
            }

            byte[] value;
            if (!Responses.TryGetValue(uri.AbsoluteUri, out value))
            {
                throw new UpdateHttpException(404, "simulated 404", null);
            }

            if (value.LongLength > maxBytes)
            {
                throw new UpdateHttpException(0, "response too large", null);
            }

            return value;
        }
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(
            Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }

        throw new InvalidOperationException(message);
    }

    private static void Cleanup(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
        catch
        {
        }
    }
}
