using System;
using System.IO;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// login.txt, next to the game's logs. It is the "this device is logged in" switch:
    ///   - present  -> the token in the secure store is used
    ///   - missing  -> the game forgets the stored token and asks the server for new credentials
    /// So a user logs out simply by deleting the file. Its content is a random number (1-14000) that only exists to
    /// keep the file non-empty; it carries no secret.
    /// </summary>
    public static class LoginMarker
    {
        public const string FileName = "login.txt";

        public static string Path => System.IO.Path.Combine(AuthPaths.Directory, FileName);

        public static bool Exists
        {
            get
            {
                try { return File.Exists(Path); }
                catch { return false; }
            }
        }

        /// <summary>Creates login.txt if it is not there yet. Returns true when the file exists afterwards.</summary>
        public static bool EnsureCreated()
        {
            try
            {
                if (File.Exists(Path)) return true;

                Directory.CreateDirectory(AuthPaths.Directory);
                File.WriteAllText(Path, new System.Random().Next(1, 14001).ToString());
                Debug.Log($"[Auth] Created {Path}. Delete it to log this device out.");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Auth] Could not create {Path}: {e.Message}");
                return false;
            }
        }

        public static void Delete()
        {
            try { if (File.Exists(Path)) File.Delete(Path); }
            catch (Exception e) { Debug.LogWarning($"[Auth] Could not delete {Path}: {e.Message}"); }
        }
    }
}
