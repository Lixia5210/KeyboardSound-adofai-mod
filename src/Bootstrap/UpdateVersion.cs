using System;

namespace KeyboardSound.Bootstrap
{
    /// <summary>
    /// Strict release-version parsing shared by the launcher and offline tests.
    /// Release tags use an optional leading v followed by 2-4 numeric parts.
    /// Pre-release or arbitrary tag text is deliberately rejected.
    /// </summary>
    internal static class UpdateVersion
    {
        public static bool TryParse(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string value = text.Trim();
            if (value.Length > 1 && (value[0] == 'v' || value[0] == 'V'))
            {
                value = value.Substring(1);
            }

            if (value.IndexOf('+') >= 0 || value.IndexOf('-') >= 0)
            {
                return false;
            }

            Version parsed;
            if (!Version.TryParse(value, out parsed) || parsed.Major < 0 ||
                parsed.Minor < 0 || parsed.Build < 0 || parsed.Revision == 0)
            {
                return false;
            }

            version = new Version(
                parsed.Major,
                parsed.Minor,
                parsed.Build,
                parsed.Revision < 0 ? 0 : parsed.Revision);
            return true;
        }

        /// <summary>Formats as M.m.b, or M.m.b.r when a revision is present.</summary>
        public static string Format(Version version)
        {
            if (version == null)
            {
                throw new ArgumentNullException("version");
            }

            return version.Revision > 0
                ? version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision
                : version.Major + "." + version.Minor + "." + version.Build;
        }
    }
}
