using System;
using System.IO;

namespace Slingtone
{
    /// <summary>Where auth files live: the game's log directory (%LocalAppData%\..\LocalLow\atom\slingtone).</summary>
    public static class AuthPaths
    {
        public static string Directory => System.IO.Path.GetFullPath(System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "..", "LocalLow", "atom", "slingtone"));

        /// <summary>The DPAPI-encrypted token.</summary>
        public static string EncryptedTokenFile => System.IO.Path.Combine(Directory, "token.dat");

        /// <summary>Dev-only fallback store on platforms without DPAPI.</summary>
        public static string DevTokenFile => System.IO.Path.Combine(Directory, "token.dev");
    }
}
