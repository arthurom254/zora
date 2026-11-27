using TMPro;
using UnityEngine;

namespace Slingtone
{
    public class PlayerMxStatus : MonoBehaviour
    {
        AviatorWebSocketClient _aviatorWebSocketClient;

        [SerializeField]
        GameObject player_status_group;

        [SerializeField] ParticleSystem particleSystem;

        [SerializeField]
        GameObject bg_multipler;
        [SerializeField]
        GameObject bg_multipler_2;

        [SerializeField]
        TextMeshProUGUI message_tmp;

        private float lastServerOdd = 1.00f;
        private GameStatusEnum currentStatus = GameStatusEnum.Betting;

        private static readonly float[] THRESHOLDS = { 3f, 5f, 10f, 15f, 30f };
        private static readonly string[] MESSAGES = { "BRAVO!","GLORIOUS!", "SPECTACULAR!", "MASTERFUL!" ,"SUPREME!" };
        private bool[] thresholdHit = new bool[THRESHOLDS.Length];

        private const float BOUNCE_DURATION = 2f;
        private LTDescr activeBounceTween;

        void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;

            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived += OddsReceived;
                _aviatorWebSocketClient.GameStateReceived += HandleGameStateReceived;
            }

            if (player_status_group != null) player_status_group.SetActive(false);
            if (bg_multipler != null) bg_multipler.SetActive(false);
            if (bg_multipler_2 != null) bg_multipler_2.SetActive(false);
        }

        void OnDestroy()
        {
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived -= OddsReceived;
                _aviatorWebSocketClient.GameStateReceived -= HandleGameStateReceived;
            }
        }

        void Update()
        {
        }

        private void OddsReceived(string odds)
        {
            if (!Numeric.TryParse(odds, out float serverOdd))
                return;

            lastServerOdd = serverOdd;

            UpdateStatusGroupVisibility();
            UpdateMultiplierBackgrounds();
            CheckThresholds();
        }

        private void HandleGameStateReceived(GameStatusEnum gamestatus)
        {
            currentStatus = gamestatus;

            switch (gamestatus)
            {
                case GameStatusEnum.Betting:
                    ResetRoundState();
                    break;

                case GameStatusEnum.Running:
                    break;

                case GameStatusEnum.Crash:
                    break;

                case GameStatusEnum.Next:
                    // ResetRoundState();
                    break;
            }

            UpdateStatusGroupVisibility();
        }

        private void ResetRoundState()
        {
            lastServerOdd = 1.00f;
            for (int i = 0; i < thresholdHit.Length; i++)
                thresholdHit[i] = false;

            if (activeBounceTween != null)
            {
                LeanTween.cancel(message_tmp.gameObject);
                activeBounceTween = null;
            }

            if (player_status_group != null) player_status_group.SetActive(false);
            if (bg_multipler != null) bg_multipler.SetActive(false);
            if (bg_multipler_2 != null) bg_multipler_2.SetActive(false);
        }

        private void UpdateStatusGroupVisibility()
        {
            if (player_status_group == null) return;

            bool shouldBeActive = (currentStatus != GameStatusEnum.Betting) && lastServerOdd >= 3f;
            if (player_status_group.activeSelf != shouldBeActive)
                player_status_group.SetActive(shouldBeActive);
        }

        private void UpdateMultiplierBackgrounds()
        {
            if (currentStatus != GameStatusEnum.Running) return;

            bool showFirst = lastServerOdd >= 3f && lastServerOdd <= 10f;
            bool showSecond = lastServerOdd > 10f;

            if (bg_multipler != null && bg_multipler.activeSelf != showFirst)
                bg_multipler.SetActive(showFirst);

            if (bg_multipler_2 != null && bg_multipler_2.activeSelf != showSecond)
                bg_multipler_2.SetActive(showSecond);
        }

        private void CheckThresholds()
        {
            for (int i = 0; i < THRESHOLDS.Length; i++)
            {
                if (!thresholdHit[i] && lastServerOdd >= THRESHOLDS[i])
                {
                    thresholdHit[i] = true;
                    TriggerThresholdEffect(MESSAGES[i]);
                }
            }
        }

        private void TriggerThresholdEffect(string message)
        {
            if (particleSystem != null)
                particleSystem.Play();

            if (message_tmp == null) return;

            message_tmp.text = message;

            LeanTween.cancel(message_tmp.gameObject);
            message_tmp.transform.localScale = Vector3.one;

            activeBounceTween = LeanTween.scale(message_tmp.gameObject, Vector3.one * 1.3f, BOUNCE_DURATION * 0.5f)
                .setEase(LeanTweenType.easeOutBack)
                .setOnComplete(() =>
                {
                    LeanTween.scale(message_tmp.gameObject, Vector3.one, BOUNCE_DURATION * 0.5f)
                        .setEase(LeanTweenType.easeInOutBack);
                });
        }
    }
}
