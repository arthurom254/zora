using System;
using System.Text;
using UnityEngine;

namespace Slingtone
{
    [Serializable]
    public class JwtPayload
    {
        public string device_id;
        public bool isActive;
        public long exp;
    }

    public static class JwtDecoder
    {
        /// <summary>Base64url-decodes the payload segment of a JWT into its JSON text. No signature check.</summary>
        public static bool TryDecodePayloadJson(string jwt, out string json)
        {
            json = null;
            if (string.IsNullOrWhiteSpace(jwt)) return false;

            string[] parts = jwt.Split('.');
            if (parts.Length < 2 || parts[1].Length == 0) return false;

            try
            {
                string payload = parts[1].Replace('-', '+').Replace('_', '/');
                switch (payload.Length % 4)
                {
                    case 2: payload += "=="; break;
                    case 3: payload += "="; break;
                }

                json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static JwtPayload GetPayload(string jwt)
        {
            if (!TryDecodePayloadJson(jwt, out string json))
            {
                Debug.LogError("Invalid JWT format.");
                return null;
            }

            try
            {
                return JsonUtility.FromJson<JwtPayload>(json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"Failed to decode JWT: {ex.Message}");
                return null;
            }
        }
    }
}
