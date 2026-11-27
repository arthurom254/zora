#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Slingtone
{
    /// <summary>
    /// Keeps the token in a file that is encrypted with the Windows Data Protection API (DPAPI), bound to the
    /// current Windows user. The file is useless on another account or machine, and the key is managed by
    /// Windows, so there is no secret in the game to extract. Called through crypt32.dll directly because Unity's
    /// .NET profile does not ship System.Security.Cryptography.ProtectedData.
    /// </summary>
    public sealed class DpapiTokenStore : ITokenStore
    {
        private const uint CRYPTPROTECT_UI_FORBIDDEN = 0x1; // never pop a dialog, fail instead

        // Extra salt: another program running as the same user cannot decrypt the file by accident.
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Slingtone.DeviceToken.v1");

        private readonly string _path;

        public DpapiTokenStore(string path)
        {
            _path = path;
        }

        public bool IsSecure => true;
        public string Description => "Windows DPAPI (" + _path + ")";

        public bool TryLoad(out string token)
        {
            token = null;
            if (!File.Exists(_path)) return false;

            byte[] cipher = File.ReadAllBytes(_path);
            if (cipher.Length == 0) return false;

            byte[] plain = null;
            try
            {
                plain = Transform(cipher, protect: false);
                token = Encoding.UTF8.GetString(plain);
                return token.Length > 0;
            }
            finally
            {
                if (plain != null) Array.Clear(plain, 0, plain.Length);
            }
        }

        public void Save(string token)
        {
            if (string.IsNullOrEmpty(token))
                throw new ArgumentException("Token is empty.", nameof(token));

            byte[] plain = Encoding.UTF8.GetBytes(token);
            try
            {
                byte[] cipher = Transform(plain, protect: true);

                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                // Write beside the target first so a crash can never leave a half-written token file.
                string temp = _path + ".tmp";
                File.WriteAllBytes(temp, cipher);
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(temp, _path);
            }
            finally
            {
                Array.Clear(plain, 0, plain.Length);
            }
        }

        public void Delete()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }

        // ---- DPAPI -------------------------------------------------------------------------------

        private static byte[] Transform(byte[] input, bool protect)
        {
            DATA_BLOB inBlob = ToBlob(input), entropy = ToBlob(Entropy), outBlob = default(DATA_BLOB);
            try
            {
                bool ok = protect
                    ? CryptProtectData(ref inBlob, "Slingtone device token", ref entropy, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, out outBlob)
                    : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropy, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, out outBlob);

                if (!ok)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), protect ? "CryptProtectData failed" : "CryptUnprotectData failed");

                var result = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, result, 0, result.Length);
                return result;
            }
            finally
            {
                Free(inBlob, wipe: true);
                Free(entropy, wipe: false);
                if (outBlob.pbData != IntPtr.Zero)
                {
                    // Windows allocated this one; wipe it, then give it back with LocalFree.
                    Marshal.Copy(new byte[outBlob.cbData], 0, outBlob.pbData, outBlob.cbData);
                    LocalFree(outBlob.pbData);
                }
            }
        }

        private static DATA_BLOB ToBlob(byte[] data)
        {
            IntPtr ptr = Marshal.AllocHGlobal(Math.Max(1, data.Length));
            Marshal.Copy(data, 0, ptr, data.Length);
            return new DATA_BLOB { cbData = data.Length, pbData = ptr };
        }

        private static void Free(DATA_BLOB blob, bool wipe)
        {
            if (blob.pbData == IntPtr.Zero) return;
            if (wipe) Marshal.Copy(new byte[blob.cbData], 0, blob.pbData, blob.cbData);
            Marshal.FreeHGlobal(blob.pbData);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DATA_BLOB
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(ref DATA_BLOB dataIn, string description, ref DATA_BLOB entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out DATA_BLOB dataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(ref DATA_BLOB dataIn, IntPtr description, ref DATA_BLOB entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out DATA_BLOB dataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr handle);
    }
}
#endif
