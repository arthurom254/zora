using System;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// One-time import for devices that already ran the build which kept the token in the Windows Credential
    /// Manager: the token moves into the DPAPI store and the Credential Manager entry is removed.
    /// </summary>
    public static class LegacyCredentialImporter
    {
        public static bool TryImport(ITokenStore store, out string token)
        {
            token = null;
    #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                var credentialManager = new WindowsCredentialStore();
                if (!credentialManager.TryLoad(out string found) || !TokenExtractor.IsValidToken(found))
                    return false;

                store.Save(found);
                if (!store.TryLoad(out string readBack) || readBack != found)
                    throw new InvalidOperationException("token read back from the store does not match what was written");

                credentialManager.Delete();
                token = found;
                Debug.Log($"[Auth] Token moved from the Credential Manager into {store.Description}.");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Auth] Credential Manager import skipped: {e.Message}");
            }
    #endif
            return false;
        }
    }
}
