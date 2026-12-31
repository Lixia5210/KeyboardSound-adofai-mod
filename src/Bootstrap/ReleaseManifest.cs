using System;
using System.Collections.Generic;
using System.IO;

namespace KeyboardSound.Bootstrap
{
    internal sealed class ReleaseAsset
    {
        public string Name { get; set; }
        public Uri DownloadUri { get; set; }
        public long Size { get; set; }
        public string Digest { get; set; }
    }

    internal sealed class ReleaseManifest
    {
        private const string RepositoryOwner = "Lixia5210";
        private const string RepositoryName = "KeyboardSound-adofai-mod";
        public const string ChecksumAssetName = "SHA256SUMS.txt";

        private readonly List<ReleaseAsset> _assets;

        private ReleaseManifest(Version version, string tagName, List<ReleaseAsset> assets)
        {
            Version = version;
            TagName = tagName;
            _assets = assets;
        }

        public Version Version { get; }
        public string TagName { get; }

        public static ReleaseManifest Parse(string json)
        {
            JsonValue root = SimpleJson.Parse(json);
            if (root.Kind != JsonKind.Object)
            {
                throw new FormatException("GitHub release response is not an object.");
            }

            string tag = root.Property("tag_name").AsString();
            Version version;
            if (!UpdateVersion.TryParse(tag, out version))
            {
                throw new FormatException("Release tag is not a stable numeric version: " + tag);
            }

            JsonValue draft = root.OptionalProperty("draft");
            if (draft != null && draft.AsBoolean())
            {
                throw new FormatException("Draft releases cannot be installed.");
            }

            JsonValue prerelease = root.OptionalProperty("prerelease");
            if (prerelease != null && prerelease.AsBoolean())
            {
                throw new FormatException("Pre-release versions cannot be auto-installed.");
            }

            var assets = new List<ReleaseAsset>();
            JsonValue assetsValue = root.OptionalProperty("assets");
            if (assetsValue != null)
            {
                foreach (JsonValue item in assetsValue.AsArray())
                {
                    if (item.Kind != JsonKind.Object)
                    {
                        throw new FormatException("Release asset entry is not an object.");
                    }

                    string name = item.Property("name").AsString();
                    string url = item.Property("browser_download_url").AsString();
                    long size = 0;
                    JsonValue sizeValue = item.OptionalProperty("size");
                    if (sizeValue != null && sizeValue.Kind != JsonKind.Null)
                    {
                        size = sizeValue.AsInt64();
                        if (size < 0)
                        {
                            throw new FormatException("Release asset size is negative.");
                        }
                    }

                    string digest = null;
                    JsonValue digestValue = item.OptionalProperty("digest");
                    if (digestValue != null && digestValue.Kind != JsonKind.Null)
                    {
                        digest = digestValue.AsString();
                    }

                    var asset = new ReleaseAsset
                    {
                        Name = name,
                        DownloadUri = ValidateDownloadUri(url, name),
                        Size = size,
                        Digest = digest,
                    };
                    assets.Add(asset);
                }
            }

            return new ReleaseManifest(version, tag, assets);
        }

        public ReleaseAsset SelectPackageAsset()
        {
            string exact = "KeyboardSound-" + UpdateVersion.Format(Version) + ".zip";
            ReleaseAsset asset = Find(exact);
            if (asset == null)
            {
                asset = Find("KeyboardSound.zip");
            }

            if (asset == null)
            {
                throw new InvalidOperationException("Release is missing " + exact + ".");
            }

            return asset;
        }

        public ReleaseAsset SelectChecksumAsset()
        {
            ReleaseAsset asset = Find(ChecksumAssetName);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "Release is missing " + ChecksumAssetName + "; refusing an unverified update.");
            }

            return asset;
        }

        public static string ExtractApiSha256Digest(ReleaseAsset asset)
        {
            if (string.IsNullOrEmpty(asset.Digest))
            {
                return null;
            }

            const string prefix = "sha256:";
            if (!asset.Digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Unsupported GitHub asset digest: " + asset.Digest);
            }

            string value = asset.Digest.Substring(prefix.Length).Trim().ToLowerInvariant();
            if (!IsSha256Hex(value))
            {
                throw new InvalidDataException("Invalid GitHub asset digest.");
            }

            return value;
        }

        private ReleaseAsset Find(string name)
        {
            ReleaseAsset found = null;
            foreach (ReleaseAsset asset in _assets)
            {
                if (!string.Equals(asset.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (found != null)
                {
                    throw new InvalidOperationException("Release contains duplicate asset: " + name);
                }

                found = asset;
            }

            return found;
        }

        private static Uri ValidateDownloadUri(string text, string assetName)
        {
            Uri uri;
            if (!Uri.TryCreate(text, UriKind.Absolute, out uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
                !uri.AbsolutePath.StartsWith(
                    "/" + RepositoryOwner + "/" + RepositoryName + "/releases/download/",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Release asset URL is outside the KeyboardSound repository: " + assetName);
            }

            return uri;
        }

        internal static bool IsSha256Hex(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 64)
            {
                return false;
            }

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
