using System.Collections;
using TMPro;
using UnityEngine;

namespace Slingtone
{
    public class Multiplier : MonoSingleton<Multiplier>
    {
        AviatorWebSocketClient _aviatorWebSocketClient;
        private float updateRate = 60f;
        private float currentDisplayedOdd = 1.00f;
        private float lastServerOdd = 1.00f;
        private string latestServerOdd;
        private Coroutine smoothUpdateCoroutine;
        private float gameStartTime;
        private bool isGameRunning = false;
        [SerializeField]
        TextMeshProUGUI multiplier_tmp;


        public delegate void OnNewHistoryOdd(float newodd);
        public event OnNewHistoryOdd NewHistoryOdd;

        void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;

            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived += OddsReceived;
                _aviatorWebSocketClient.GameStateReceived += HandleGameStateReceived;
            }
            currentDisplayedOdd = 1.00f;
            UpdateDisplayText();
        }

        void Update()
        {

        }


        private void UpdateDisplayText()
        {
            if (multiplier_tmp != null)
            {
                multiplier_tmp.text = $"<mspace=0.6em>{Numeric.Format(currentDisplayedOdd)}x</mspace>";
            }
        }
        private void OddsReceived(string odds)
        {
            latestServerOdd = odds;

            if (Numeric.TryParse(odds, out float serverOdd))
            {
                lastServerOdd = serverOdd;
            }
        }


        private void HandleGameStateReceived(GameStatusEnum gamestatus)
        {
            switch (gamestatus)
            {
                case GameStatusEnum.Betting:
                    HandleBettingState();
                    break;

                case GameStatusEnum.Running:
                    HandleRunningState();
                    break;

                case GameStatusEnum.Crash:
                    HandleCrashState();
                    break;

                case GameStatusEnum.Next:
                    HandleNextState();
                    break;
            }
        }

        private void HandleBettingState()
        {
            isGameRunning = false;
            currentDisplayedOdd = 1.00f;
            lastServerOdd = 1.00f;
            multiplier_tmp.text = "";
            multiplier_tmp.color = Color.white;

            if (smoothUpdateCoroutine != null)
            {
                StopCoroutine(smoothUpdateCoroutine);
                smoothUpdateCoroutine = null;
            }
        }

        private void HandleRunningState()
        {
            isGameRunning = true;
            gameStartTime = Time.time;
            currentDisplayedOdd = 1.00f;
            lastServerOdd = 1.00f;
            multiplier_tmp.color = Color.white;

            if (smoothUpdateCoroutine == null)
            {
                smoothUpdateCoroutine = StartCoroutine(SmoothMultiplierUpdate());
            }
        }

        private void HandleCrashState()
        {
            isGameRunning = false;

            if (smoothUpdateCoroutine != null)
            {
                StopCoroutine(smoothUpdateCoroutine);
                smoothUpdateCoroutine = null;
            }

            if (Numeric.TryParse(latestServerOdd, out float crashOdd))
            {
                currentDisplayedOdd = crashOdd;
                NewHistoryOdd?.Invoke(crashOdd);
                multiplier_tmp.color = Color.red;
                UpdateDisplayText();
            }

            latestServerOdd = "1.00";
        }

        private void HandleNextState()
        {
            isGameRunning = false;
            if (smoothUpdateCoroutine != null)
            {
                StopCoroutine(smoothUpdateCoroutine);
                smoothUpdateCoroutine = null;
            }
        }


        private IEnumerator SmoothMultiplierUpdate()
        {
            float updateInterval = 1f / updateRate;

            while (isGameRunning)
            {
                float timePassed = (Time.time - gameStartTime) * 1000f;

                float calculatedMultiplier = CalculateMultiplier(timePassed);

                float targetMultiplier = Mathf.Min(calculatedMultiplier, lastServerOdd + 0.01f);

                currentDisplayedOdd = Mathf.Lerp(currentDisplayedOdd, targetMultiplier, Time.deltaTime * 10f);

                currentDisplayedOdd = Mathf.Clamp(currentDisplayedOdd, 1.00f, lastServerOdd);

                UpdateDisplayText();

                UpdateMultiplierColor();

                yield return new WaitForSeconds(updateInterval);
            }
        }


        private void UpdateMultiplierColor()
        {
            if (multiplier_tmp != null && isGameRunning)
            {
                if (currentDisplayedOdd < 2f)
                {
                    multiplier_tmp.color = Color.green;
                }
                else if (currentDisplayedOdd < 5f)
                {
                    multiplier_tmp.color = new Color(1f, 0.5f, 0f);
                }
                else
                {
                    multiplier_tmp.color = Color.yellow;
                }
            }
        }

        private float CalculateMultiplier(float timePassedMs)
        {
            try
            {
                float exponent = 6e-5f * timePassedMs * GameConfig.CurrentMultiplier;
                float result = Mathf.Exp(exponent);

                return Mathf.Round(result * 100f) / 100f;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"Error calculating multiplier: {ex.Message}");
                float exponent = 6e-5f * timePassedMs * 2f;
                float result = Mathf.Exp(exponent);
                return Mathf.Round(result * 100f) / 100f;
            }
        }

        void OnDestroy()
        {
        }

        void OnDisable()
        {
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived -= OddsReceived;
                _aviatorWebSocketClient.GameStateReceived -= HandleGameStateReceived;
            }

            if (smoothUpdateCoroutine != null)
            {
                StopCoroutine(smoothUpdateCoroutine);
                smoothUpdateCoroutine = null;
            }
        }

    }
}
