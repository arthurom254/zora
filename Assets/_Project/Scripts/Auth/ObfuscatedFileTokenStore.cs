using System;
using System.IO;

namespace Slingtone
{
    /// <summary>
    /// Development fallback for platforms without a secure store (Editor on macOS / Linux): keeps the token in
    /// the legacy start.log format. NOT secure - see <see cref="LegacyXorCodec"/>.
    /// </summary>
    public sealed class ObfuscatedFileTokenStore : ITokenStore
    {
        private readonly string _path;

        public ObfuscatedFileTokenStore(string path)
        {
            _path = path;
        }

        public bool IsSecure => false;
        public string Description => $"obfuscated file {_path} (not secure)";

        public bool TryLoad(out string token)
        {
            token = null;
            if (!File.Exists(_path)) return false;

            string encoded = File.ReadAllText(_path).Trim();
            token = LegacyXorCodec.TryDecode(encoded) ?? encoded;
            return token.Length > 0;
        }

        public void Save(string token)
        {
            if (string.IsNullOrEmpty(token))
                throw new ArgumentException("Token is empty.", nameof(token));

            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.WriteAllText(_path, LegacyXorCodec.Encode(token));
        }

        public void Delete()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
    }
}
