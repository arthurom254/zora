using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    public class YellowLineDestroy : MonoBehaviour
    {
        private Image image;
        private Material material;

        private AviatorWebSocketClient aviatorWebSocketClient;

        private static readonly int HalftoneID =
            Shader.PropertyToID("_HalftoneFade");

        [SerializeField] private float maxFadeValue = 20f;
        [SerializeField] private float crashFadeDuration = 1.5f;
        [SerializeField] private float runningFadeDuration = 3f;

        private float fadeValue;
        private Coroutine fadeRoutine;

        private void Awake()
        {
            image = GetComponent<Image>();

            if (image == null || image.material == null)
                return;

            material = Instantiate(image.material);
            image.material = material;

            fadeValue = 0;

            if (material.HasFloat(HalftoneID))
            {
                material.SetFloat(HalftoneID, fadeValue);
            }
        }

        private void Start()
        {
            aviatorWebSocketClient =
                MonoSingleton<AviatorWebSocketClient>.instance;

            if (aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.GameStateReceived += GameStateReceived;
            }
        }

        private void GameStateReceived(GameStatusEnum gameState)
        {
            switch (gameState)
            {
                case GameStatusEnum.Crash:
                    StartFade(0f, crashFadeDuration);
                    break;

                case GameStatusEnum.Running:
                    StartFade(maxFadeValue, runningFadeDuration);
                    break;

                case GameStatusEnum.Next:
                case GameStatusEnum.Betting:
                    break;

                default:
                    StopFade();

                    fadeValue = maxFadeValue;

                    if (material != null && material.HasFloat(HalftoneID))
                    {
                        material.SetFloat(HalftoneID, fadeValue);
                    }

                    break;
            }
        }

        private void StartFade(float targetValue, float duration)
        {
            if (material == null || !material.HasFloat(HalftoneID))
                return;

            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
            }

            fadeValue = material.GetFloat(HalftoneID);

            fadeRoutine = StartCoroutine(
                FadeTo(targetValue, duration)
            );
        }

        private IEnumerator FadeTo(float targetValue, float duration)
        {
            float startValue = fadeValue;
            float elapsed = 0f;

            if (duration <= 0f)
            {
                fadeValue = targetValue;
                material.SetFloat(HalftoneID, fadeValue);
                fadeRoutine = null;
                yield break;
            }

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;

                float t = Mathf.Clamp01(elapsed / duration);

                fadeValue = Mathf.Lerp(
                    startValue,
                    targetValue,
                    t
                );

                material.SetFloat(HalftoneID, fadeValue);

                yield return null;
            }

            fadeValue = targetValue;
            material.SetFloat(HalftoneID, fadeValue);

            fadeRoutine = null;
        }

        private void StopFade()
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }
        }

        private void OnDestroy()
        {
            if (aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.GameStateReceived -= GameStateReceived;
            }

            if (material != null)
            {
                Destroy(material);
            }
        }
    }
}
