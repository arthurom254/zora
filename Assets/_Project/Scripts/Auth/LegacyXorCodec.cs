using System;
using System.Text;

namespace Slingtone
{
    /// <summary>
    /// The OLD token file format (start.log): XOR with a fixed key, then Base64. This is obfuscation, not
    /// encryption - the key ships in the source. It is only kept to read tokens written by older builds
    /// and for the non-Windows development fallback store.
    /// </summary>
    public static class LegacyXorCodec
    {
        private const string Key = "c5586ac33cddf993bcdbed84b02df43c";

        public static string Encode(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return string.Empty;
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(Xor(plain)));
        }

        /// <summary>Returns the decoded text, or null if <paramref name="encoded"/> is not valid Base64.</summary>
        public static string TryDecode(string encoded)
        {
            if (string.IsNullOrEmpty(encoded)) return null;
            try
            {
                return Xor(Encoding.UTF8.GetString(Convert.FromBase64String(encoded)));
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private static string Xor(string text)
        {
            var output = new char[text.Length];
            for (int i = 0; i < text.Length; i++)
                output[i] = (char)(text[i] ^ Key[i % Key.Length]);
            return new string(output);
        }
    }
}
