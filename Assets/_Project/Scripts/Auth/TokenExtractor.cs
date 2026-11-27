using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Slingtone
{
    /// <summary>Finds device JWTs inside arbitrary text (a token-only file, or a log that mentions the token).</summary>
    public static class TokenExtractor
    {
        private static readonly Regex JwtPattern =
            new Regex(@"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]*", RegexOptions.Compiled);

        /// <summary>A token we accept must decode and carry the device_id claim the game needs.</summary>
        public static bool IsValidToken(string token) =>
            JwtDecoder.TryDecodePayloadJson(token, out string json) && json.Contains("\"device_id\"");

        /// <summary>Every valid token in <paramref name="text"/>, in order of appearance (duplicates removed).</summary>
        public static List<string> FindAll(string text)
        {
            var found = new List<string>();
            if (string.IsNullOrEmpty(text)) return found;

            foreach (Match m in JwtPattern.Matches(text))
                if (IsValidToken(m.Value) && !found.Contains(m.Value))
                    found.Add(m.Value);

            return found;
        }

        /// <summary>
        /// Pulls the newest token out of a file's text. Handles a plain token, a log with the token somewhere
        /// inside, and the legacy XOR+Base64 token file. <paramref name="wholeFile"/> is true when the file holds
        /// nothing except the token, so the caller may delete it instead of editing it.
        /// </summary>
        public static bool TryExtractLatest(string text, out string token, out bool wholeFile)
        {
            token = null;
            wholeFile = false;
            if (string.IsNullOrWhiteSpace(text)) return false;

            List<string> plain = FindAll(text);
            if (plain.Count > 0)
            {
                token = plain[plain.Count - 1];
                wholeFile = text.Trim() == token;
                return true;
            }

            string decoded = LegacyXorCodec.TryDecode(text.Trim());
            if (decoded != null)
            {
                List<string> legacy = FindAll(decoded);
                if (legacy.Count > 0)
                {
                    token = legacy[legacy.Count - 1];
                    wholeFile = decoded.Trim() == token;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Replaces every token occurrence with a marker, for logs that must survive the migration.</summary>
        public static string Redact(string text) =>
            string.IsNullOrEmpty(text) ? text : JwtPattern.Replace(text, m => IsValidToken(m.Value) ? "[TOKEN MOVED TO SECURE STORAGE]" : m.Value);
    }
}
