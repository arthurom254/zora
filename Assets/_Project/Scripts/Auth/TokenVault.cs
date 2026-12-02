using System;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// The one place the rest of the game goes to for the device login token.
    ///
    /// Startup order (<see cref="TryLoad"/>):
    ///   1. A token left in an old plain/obfuscated file (log.txt, start.log) is decrypted, moved into the
    ///      Windows Credential Manager (DPAPI-encrypted), login.txt is created and the old file is deleted - the user stays logged in.
    ///   2. Otherwise, if login.txt exists, the token is decrypted from the Credential Manager.
    ///   3. Otherwise (login.txt missing = the user logged out, or a fresh install) the stored token is wiped and
    ///      the game connects without one, which makes the server issue new credentials (TokenUpdated).
    ///
    /// <see cref="TrySave"/> (called for every TokenUpdated) encrypts the new token and creates login.txt.
    /// </summary>
    public static class TokenVault
    {
        private static ITokenStore _store;

        public static ITokenStore Store
        {
            get
            {
                if (_store == null) _store = CreateDefaultStore();
                return _store;
            }
        }

        /// <summary>Overrides the backing store (tests, or a future platform).</summary>
        public static void UseStore(ITokenStore store) => _store = store;

        public static bool TryLoad(out string token)
        {
            token = null;

            // 1. Upgrade path: a token still sitting in an old file.
            if (LegacyTokenMigrator.TryMigrate(Store, out token))
            {
                LoginMarker.EnsureCreated();
                return true;
            }

            // 3. Logged out (or never logged in): forget anything stored and ask for fresh credentials.
            if (!LoginMarker.Exists)
            {
                Clear();
                Debug.Log($"[Auth] {LoginMarker.FileName} not found - requesting new credentials from the server.");
                return false;
            }

            // 2. Normal start.
            try
            {
                if (Store.TryLoad(out token) && TokenExtractor.IsValidToken(token))
                    return true;
            }
            catch (Exception e)
            {
                // Wrong Windows user, copied profile, damaged file: the token is unusable, so get a new one.
                Debug.LogError($"[Auth] Could not decrypt the token from {Store.Description}: {e.Message}");
            }

            token = null;
            return false;
        }

        /// <summary>Encrypts and stores a token from the server, then makes sure login.txt exists.</summary>
        public static bool TrySave(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;

            try
            {
                Store.Save(token);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Auth] Saving the token to {Store.Description} failed: {e.Message}");
                return false;
            }

            LoginMarker.EnsureCreated();
            return true;
        }

        /// <summary>Removes the stored token (the session ends; the next start requests new credentials).</summary>
        public static void Clear()
        {
            try { Store.Delete(); }
            catch (Exception e) { Debug.LogWarning($"[Auth] Clearing the token failed: {e.Message}"); }
        }

        /// <summary>Full logout: same effect as the user deleting login.txt.</summary>
        public static void Logout()
        {
            Clear();
            LoginMarker.Delete();
        }

        private static ITokenStore CreateDefaultStore()
        {
    #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return new WindowsCredentialStore();
    #else
            Debug.LogWarning("[Auth] No Credential Manager on this platform - using the obfuscated dev fallback.");
            return new ObfuscatedFileTokenStore(AuthPaths.DevTokenFile);
    #endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState() => _store = null;
    }
}
