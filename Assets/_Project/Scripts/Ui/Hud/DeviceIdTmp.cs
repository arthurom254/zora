using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Slingtone
{
    public class DeviceIdTmp : MonoBehaviour
    {
        public TextMeshProUGUI textMeshProUGUI;
        AviatorWebSocketClient aviatorWebSocketClient;

        void Start()
        {
            if (textMeshProUGUI == null)
            {
                textMeshProUGUI = gameObject.GetComponent<TextMeshProUGUI>();
            }
            aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
           if(aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.PlayersRefreshed += PlayersRefreshed;
            }
        }


        void OnDestroy()
        {
            if(aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.PlayersRefreshed -= PlayersRefreshed;
            }
        }
        void PlayersRefreshed(List<RefreshPlayer> players)
        {
            SetDeviceId();
        }
        void SetDeviceId()
        {
             if (textMeshProUGUI != null)
            {
                textMeshProUGUI.text = GameConfig.DeviceId;
            }
        }
    }
}
