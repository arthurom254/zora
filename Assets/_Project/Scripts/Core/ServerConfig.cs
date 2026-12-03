using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Resolves which server the game talks to. In release builds this is always
    /// <see cref="ProductionHost"/>. In debug mode a ".zora" file next to the game data
    /// (Application.dataPath) may override it with a host[:port] / URL.
    /// </summary>
    public static class ServerConfig
    {
        public const string ProductionHost = "softspin.beton.co.ke";
        public const string DefaultDevHost = "softspin.beton.co.ke";
        private const string OverrideFileName = ".zora";

        private static string _host;

        /// <summary>Host (and optional port) the websocket / HTTP API should use. Cached after first read.</summary>
        public static string Host
        {
            get
            {
                if (_host == null) _host = Resolve();
                return _host;
            }
        }

        public static bool UseSecureTransport => true;

        public static string WebSocketUrl =>
            (UseSecureTransport ? "wss://" : "ws://") + Host + "/game/jentrix/";

        public static string HttpBaseUrl =>
            (UseSecureTransport ? "https://" : "http://") + Host;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => _host = null;

        private static string Resolve()
        {
            if (!GameConfig.DebugMode)
                return ProductionHost;

            try
            {
                string path = Path.Combine(Application.dataPath, OverrideFileName);
                if (!File.Exists(path))
                    return DefaultDevHost;

                string text = string.Concat(File.ReadAllText(path).Where(c => !char.IsWhiteSpace(c)));
                if (text.Length == 0)
                    return DefaultDevHost;

                if (!text.StartsWith("http://") && !text.StartsWith("https://"))
                    text = "http://" + text;

                var uri = new Uri(text);
                return uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
            }
            catch (Exception e)
            {
                Debug.LogError($"[ServerConfig] Could not read {OverrideFileName}: {e.Message}");
                return DefaultDevHost;
            }
        }
    }
}
