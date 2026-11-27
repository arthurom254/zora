using TMPro;
using UnityEngine;

namespace Slingtone
{
    public class DebugMonitor : MonoSingleton<DebugMonitor>
    {
        // Start is called once before the first execution of Update after the MonoBehaviour is created
        [SerializeField]
        GameObject debugBanner;
        [SerializeField]
        GameObject debugBannerText;
        void Start()
        {
            if (debugBanner != null && GameConfig.DebugMode)
            {
                debugBanner.SetActive(true);
            }
            if (debugBannerText != null && GameConfig.DebugMode)
            {
                var tmp = debugBannerText.GetComponent<TextMeshProUGUI>();
                if(tmp != null)
                {
                    debugBannerText.SetActive(true);
                    tmp.text = ServerConfig.Host;
                }
            }
        }

        // Update is called once per frame
        void Update()
        {

        }
    }
}
