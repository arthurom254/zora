using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    public class CometSpawner : MonoBehaviour
    {
        public RectTransform panel;

        public GameObject[] cometPrefabs;

        public Color[] cometColors;

        public int maxConcurrentComets = 3;

        public float minSpawnInterval = 0.6f;
        public float maxSpawnInterval = 1.8f;

        public float minDuration = 1f;
        public float maxDuration = 2f;

        public float travelAngle = -135f;

        public float overshoot = 0.15f;

        [Range(0.1f, 1f)]
        public float verticalBand = 0.5f;

        public bool fadeInOut = true;
        [Range(0f, 0.5f)] public float fadeFraction = 0.2f;

        public float spriteForwardAngleOffset = 90f;

        private readonly List<GameObject> _activeComets = new List<GameObject>();

        private float lastServerOdd = 1.00f;
        private GameStatusEnum game_status;
        AviatorWebSocketClient _aviatorWebSocketClient;

        private void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;

            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived += OddsReceived;
                _aviatorWebSocketClient.GameStateReceived += HandleGameStateReceived;
            }
            StartCoroutine(SpawnLoop());

        }

        void OnDisable()
        {
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.OddsReceived -= OddsReceived;
                _aviatorWebSocketClient.GameStateReceived -= HandleGameStateReceived;
            }
        }

        private IEnumerator SpawnLoop()
        {
            while (true)
            {
                if (_activeComets.Count < maxConcurrentComets)
                {
                    if(lastServerOdd > 6 && game_status == GameStatusEnum.Running)
                        SpawnComet();
                }
                yield return new WaitForSeconds(Random.Range(minSpawnInterval, maxSpawnInterval));
            }
        }


        private void OddsReceived(string odds)
        {

            if (Numeric.TryParse(odds, out float serverOdd))
            {
                lastServerOdd = serverOdd;
                if(serverOdd < 30)
                {
                    minSpawnInterval = (30 - serverOdd)/100 ;
                    maxConcurrentComets = (int)serverOdd / 3;
                }
            }
        }


        private void HandleGameStateReceived(GameStatusEnum gamestatus)
        {
            game_status = gamestatus;
        }

        private void SpawnComet()
        {
            if (panel == null || cometPrefabs == null || cometPrefabs.Length == 0)
            {
                Debug.LogWarning("CometSpawner: Panel or Comet Prefabs not assigned.");
                return;
            }

            GameObject prefab = cometPrefabs[Random.Range(0, cometPrefabs.Length)];
            GameObject comet = Instantiate(prefab, panel, false);
            RectTransform rt = comet.GetComponent<RectTransform>();
            Image img = comet.GetComponent<Image>();

            if (rt == null)
            {
                Debug.LogWarning("CometSpawner: Comet prefab needs a RectTransform.");
                Destroy(comet);
                return;
            }

            // --- Color ---
            if (img != null && cometColors != null && cometColors.Length > 0)
            {
                Color c = cometColors[Random.Range(0, cometColors.Length)];
                img.color = c;
            }

            // --- Positions ---
            float w = panel.rect.width;
            float h = panel.rect.height;

            // Fixed travel direction (same for every comet) and its perpendicular.
            float rad = travelAngle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);

            // How far outside the panel to start/end so comets fully enter and exit.
            float halfDiagonal = 0.5f * Mathf.Sqrt(w * w + h * h);
            float distanceOut = halfDiagonal + Mathf.Max(w, h) * overshoot;

            // Randomize only the perpendicular offset (which "lane" the comet travels in),
            // keeping every comet parallel and moving in the exact same direction.
            float perpRange = Mathf.Min(w, h) * verticalBand * 0.5f;
            float perpOffset = Random.Range(-perpRange, perpRange);

            Vector2 startPos = -dir * distanceOut + perp * perpOffset;
            Vector2 endPos = dir * distanceOut + perp * perpOffset;

            rt.anchoredPosition = startPos;

            // Rotate to face the fixed travel direction (same for all comets).
            float angle = travelAngle;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle + spriteForwardAngleOffset);

            float duration = Random.Range(minDuration, maxDuration);

            // --- Fade setup ---
            if (fadeInOut && img != null)
            {
                Color c = img.color;
                c.a = 0f;
                img.color = c;
                LeanTween.alpha(rt, 1f, duration * fadeFraction);
                LeanTween.alpha(rt, 0f, duration * fadeFraction).setDelay(duration * (1f - fadeFraction));
            }

            // --- Movement ---
            LeanTween.move(rt, endPos, duration)
                .setEase(LeanTweenType.linear)
                .setOnComplete(() =>
                {
                    _activeComets.Remove(comet);
                    if (comet != null) Destroy(comet);
                });

            _activeComets.Add(comet);
        }
    }
}
