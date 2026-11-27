using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    public class FadeDust : MonoBehaviour
    {
        [SerializeField] private Image dustImage;
        [SerializeField] private float multiplier;
        AviatorWebSocketClient _aviatorWebSocketClient;
        private void Update()
        {
            float alpha = 1f - Mathf.Clamp01(multiplier / 5f);

            Color color = dustImage.color;
            color.a = alpha;
            dustImage.color = color;
        }


        void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;

            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived += OddsReceived;
                _aviatorWebSocketClient.GameStateReceived += HandleGameStateReceived;

            }
            multiplier = 1.00f;
        }


        private void OddsReceived(string odds)
        {
            if (Numeric.TryParse(odds, out float serverOdd))
            {
                multiplier = serverOdd;
            }
        }
        private void HandleGameStateReceived(GameStatusEnum gamestatus)
        {
            switch (gamestatus)
            {
                case GameStatusEnum.Betting:
                    multiplier = 1f;
                    break;

                case GameStatusEnum.Running:
                    multiplier = 1f;
                    break;
                case GameStatusEnum.Next:
                    multiplier = 1f;
                    break;

            }
        }

        void OnDisable()
        {
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived -= OddsReceived;
                 _aviatorWebSocketClient.GameStateReceived -= HandleGameStateReceived;

            }

        }

    }
}
