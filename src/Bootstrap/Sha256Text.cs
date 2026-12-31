using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace KeyboardSound.Bootstrap
{
    internal static class Sha256Text
    {
        public static string Compute(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(bytes));
            }
        }

        public static string ParseChecksumForAsset(string checksumFile, string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
            {
                throw new ArgumentException("Asset name is required.", "assetName");
            }

            string found = null;
            string[] lines = (checksumFile ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                int whitespace = -1;
                for (int i = 0; i < line.Length; i++)
                {
                    if (char.IsWhiteSpace(line[i]))
                    {
                        whitespace = i;
                        break;
                    }
                }

                if (whitespace != 64)
                {
                    continue;
                }

                string hash = line.Substring(0, 64).ToLowerInvariant();
                if (!ReleaseManifest.IsSha256Hex(hash))
                {
                    continue;
                }

                string name = line.Substring(whitespace).Trim();
                if (name.StartsWith("*", StringComparison.Ordinal))
                {
                    name = name.Substring(1);
                }

                if (!string.Equals(name, assetName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (found != null && !string.Equals(found, hash, StringComparison.Ordinal))
                {
                    throw new InvalidDataException("Checksum file contains conflicting hashes for " + assetName + ".");
                }

                found = hash;
            }

            if (found == null)
            {
                throw new InvalidDataException("Checksum file has no SHA-256 entry for " + assetName + ".");
            }

            return found;
        }

        private static string ToHex(byte[] hash)
        {
            var builder = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                builder.Append(hash[i].ToString("x2"));
            }

            return builder.ToString();
        }
    }
}
