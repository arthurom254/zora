#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Slingtone
{
    /// <summary>
    /// Stores the token in the Windows Credential Manager (Control Panel > Credential Manager > Windows
    /// Credentials). The token is first encrypted with DPAPI (<see cref="Dpapi"/>) and the encrypted bytes are what
    /// the credential holds, so the entry is protected twice and is unreadable to other Windows users and to anyone
    /// copying the game folder. Entries written as plain text by an earlier build are still read, and are
    /// re-encrypted in place the first time they are loaded.
    /// </summary>
    public sealed class WindowsCredentialStore : ITokenStore
    {
        private const uint CRED_TYPE_GENERIC = 1;
        private const uint CRED_PERSIST_LOCAL_MACHINE = 2;   // this user, this machine only (never roamed)
        private const int MaxBlobBytes = 5 * 512;            // CRED_MAX_CREDENTIAL_BLOB_SIZE
        private const int ERROR_NOT_FOUND = 1168;

        private readonly string _target;
        private readonly string _userName;

        public WindowsCredentialStore(string target = "Slingtone/DeviceToken", string userName = "slingtone")
        {
            _target = target;
            _userName = userName;
        }

        public bool IsSecure => true;
        public string Description => "Windows Credential Manager (DPAPI-encrypted)";

        public bool TryLoad(out string token)
        {
            token = null;

            if (!CredRead(_target, CRED_TYPE_GENERIC, 0, out IntPtr credPtr))
            {
                int error = Marshal.GetLastWin32Error();
                if (error != ERROR_NOT_FOUND)
                    throw new Win32Exception(error, $"CredRead failed for '{_target}'");
                return false;
            }

            byte[] bytes = null;
            try
            {
                CREDENTIAL cred = Marshal.PtrToStructure<CREDENTIAL>(credPtr);
                if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0)
                    return false;

                bytes = new byte[cred.CredentialBlobSize];
                Marshal.Copy(cred.CredentialBlob, bytes, 0, bytes.Length);
                token = Decode(bytes);
                if (string.IsNullOrEmpty(token)) return false;

                // Plain-text entry from an earlier build: encrypt it now so it does not stay readable.
                if (!LooksEncrypted(bytes))
                {
                    try { Save(token); }
                    catch (Exception) { /* still usable this run; will retry next start */ }
                }
                return true;
            }
            finally
            {
                if (bytes != null) Array.Clear(bytes, 0, bytes.Length);
                CredFree(credPtr);
            }
        }

        public void Save(string token)
        {
            if (string.IsNullOrEmpty(token))
                throw new ArgumentException("Token is empty.", nameof(token));

            byte[] plain = Encoding.UTF8.GetBytes(token);
            byte[] blob;
            try { blob = Dpapi.Protect(plain); }
            finally { Array.Clear(plain, 0, plain.Length); }

            if (blob.Length > MaxBlobBytes)
                throw new InvalidOperationException(
                    $"Token is {blob.Length} bytes; Credential Manager accepts at most {MaxBlobBytes}.");

            IntPtr blobPtr = Marshal.AllocCoTaskMem(blob.Length);
            IntPtr targetPtr = Marshal.StringToCoTaskMemUni(_target);
            IntPtr userPtr = Marshal.StringToCoTaskMemUni(_userName);
            try
            {
                Marshal.Copy(blob, 0, blobPtr, blob.Length);

                var cred = new CREDENTIAL
                {
                    Type = CRED_TYPE_GENERIC,
                    TargetName = targetPtr,
                    CredentialBlobSize = (uint)blob.Length,
                    CredentialBlob = blobPtr,
                    Persist = CRED_PERSIST_LOCAL_MACHINE,
                    UserName = userPtr
                };

                if (!CredWrite(ref cred, 0))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), $"CredWrite failed for '{_target}'");
            }
            finally
            {
                Array.Clear(blob, 0, blob.Length);
                Marshal.Copy(new byte[blob.Length], 0, blobPtr, blob.Length); // wipe native copy before freeing
                Marshal.FreeCoTaskMem(blobPtr);
                Marshal.FreeCoTaskMem(targetPtr);
                Marshal.FreeCoTaskMem(userPtr);
            }
        }

        /// <summary>Decrypts a blob; falls back to reading it as plain UTF-8 (entries from the earlier build).</summary>
        private static string Decode(byte[] blob)
        {
            if (LooksEncrypted(blob))
            {
                byte[] plain = null;
                try
                {
                    plain = Dpapi.Unprotect(blob);
                    return Encoding.UTF8.GetString(plain);
                }
                catch (Win32Exception)
                {
                    return null; // other Windows user / damaged entry: treat as "no token"
                }
                finally
                {
                    if (plain != null) Array.Clear(plain, 0, plain.Length);
                }
            }

            return Encoding.UTF8.GetString(blob);
        }

        // A DPAPI blob starts with the provider header 01 00 00 00 D0 8C 9D DF ...; a JWT is plain ASCII ("eyJ...").
        private static bool LooksEncrypted(byte[] blob) =>
            blob.Length > 4 && blob[0] == 0x01 && blob[1] == 0x00 && blob[2] == 0x00 && blob[3] == 0x00;

        public void Delete()
        {
            if (CredDelete(_target, CRED_TYPE_GENERIC, 0)) return;

            int error = Marshal.GetLastWin32Error();
            if (error != ERROR_NOT_FOUND)
                throw new Win32Exception(error, $"CredDelete failed for '{_target}'");
        }

        // ---- Win32 -------------------------------------------------------------------------------

        [StructLayout(LayoutKind.Sequential)]
        private struct CREDENTIAL
        {
            public uint Flags;
            public uint Type;
            public IntPtr TargetName;
            public IntPtr Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public IntPtr TargetAlias;
            public IntPtr UserName;
        }

        [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredRead(string target, uint type, uint reservedFlag, out IntPtr credential);

        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredWrite(ref CREDENTIAL credential, uint flags);

        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredDelete(string target, uint type, uint flags);

        [DllImport("advapi32.dll", EntryPoint = "CredFree")]
        private static extern void CredFree(IntPtr buffer);
    }
}
#endif
