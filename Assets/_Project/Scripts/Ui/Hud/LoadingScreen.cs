using TMPro;
using UnityEngine;

namespace Slingtone
{
    public class LoadingScreen : MonoBehaviour
    {
        [SerializeField] private Canvas loading_canvas;
        [SerializeField] private TextMeshProUGUI status_tmp;

        [Header("Shine")]
        [SerializeField] private float shineDuration = 1.2f;

        private AviatorWebSocketClient _websocketClient;
        private Material _textMaterial;

        void Start()
        {
            _websocketClient = MonoSingleton<AviatorWebSocketClient>.instance;

            if (loading_canvas != null)
                loading_canvas.gameObject.SetActive(true);

            if (status_tmp != null)
            {
                _textMaterial = status_tmp.fontMaterial;
                SetStatus("Connecting...", Color.yellow);
            }

            if (_websocketClient != null)
                _websocketClient.ConnectionStatusChanged += AviatorStatusChanged;
        }

        void OnDestroy()
        {
            if (_websocketClient != null)
                _websocketClient.ConnectionStatusChanged -= AviatorStatusChanged;

            if (status_tmp != null)
                LeanTween.cancel(status_tmp.gameObject);
        }

        private void AviatorStatusChanged(AviatorWebSocketClient.ConnectionStatus status)
        {
            if (loading_canvas != null)
                loading_canvas.gameObject.SetActive(true);
            
            switch (status)
            {
                case AviatorWebSocketClient.ConnectionStatus.Disconnected:
                    SetStatus("Disconnected!", Color.red);
                    break;

                case AviatorWebSocketClient.ConnectionStatus.Connecting:
                    SetStatus("Connecting...", Color.yellow);
                    break;

                case AviatorWebSocketClient.ConnectionStatus.Connected:
                    SetStatus("Connected", Color.green);

                    if (loading_canvas != null)
                        loading_canvas.gameObject.SetActive(false);
                    break;

                case AviatorWebSocketClient.ConnectionStatus.Error:
                    SetStatus("Connection Error!", new Color(1f, 0.5f, 0f));
                    break;

                default:
                    SetStatus("Please Wait!", new Color(1f, 0.5f, 0f));
                    break;
            }
        }

        private void SetStatus(string text, Color color)
        {
            if (status_tmp == null) return;
            status_tmp.text = text;
            status_tmp.color = color;

            StartShine();
        }

        private void StartShine()
        {
            if (status_tmp == null || _textMaterial == null || !_textMaterial.HasProperty("_ShineLocation"))
                return;

            LeanTween.cancel(status_tmp.gameObject);

            LeanTween.value(status_tmp.gameObject, -1f, 1f, shineDuration)
                .setEase(LeanTweenType.easeInOutSine)
                .setOnUpdate(value =>
                {
                    _textMaterial.SetFloat("_ShineLocation", value);
                });
        }
    }
}
