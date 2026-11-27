using UnityEngine;

namespace Slingtone
{
    /// <summary>One-time player setup that used to live in the websocket client's Start().</summary>
    public static class AppBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Configure()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
            Cursor.visible = false;
            Application.runInBackground = true;
        }
    }
}
