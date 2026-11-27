using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Slingtone
{
    public class ActivationKeyHandler : MonoBehaviour
    {

        [SerializeField] private Canvas activation_key_canvas;
        [SerializeField] private TextMeshProUGUI activation_key_tmp;
        [SerializeField] private TextMeshProUGUI device_id_tmp;

        private AviatorWebSocketClient _websocketClient;

        void Start()
        {
            _websocketClient = MonoSingleton<AviatorWebSocketClient>.instance;

            // if (activation_key_canvas != null)
            //     activation_key_canvas.gameObject.SetActive(false);

            if (_websocketClient != null)
                _websocketClient.ActivationKeyReceived += ActivationKey;
                _websocketClient.PlayersRefreshed += PlayersRefreshed;
        }

        void OnDestroy()
        {
            if (_websocketClient != null)
                _websocketClient.ActivationKeyReceived -= ActivationKey;

            if (activation_key_tmp != null)
                LeanTween.cancel(activation_key_tmp.gameObject);
        }

        private void ActivationKey(string activationKey, string uuid)
        {
            device_id_tmp.text = $"Device ID: {uuid}";
            activation_key_tmp.text = $"ACTIVATION KEY: {activationKey}";
            if (activation_key_canvas != null)
                activation_key_canvas.gameObject.SetActive(true);
        }

        private void PlayersRefreshed(List<RefreshPlayer> players)
        {
            if (activation_key_canvas != null)
                activation_key_canvas.gameObject.SetActive(false);
        }

    }
}
