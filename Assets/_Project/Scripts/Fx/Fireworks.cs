using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    public class FireworksUI : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The RectTransform of the panel fireworks should play inside. Keep its pivot at (0.5, 0.5).")]
        public RectTransform spawnPanel;

        [Header("Input")]
        public KeyCode triggerKey = KeyCode.F;

        [Header("Show Settings")]
        [Tooltip("How long a show lasts once triggered (seconds).")]
        public float showDuration = 30f;
        [Tooltip("Random delay range between individual launches/volleys during a show.")]
        public Vector2 showSpawnIntervalRange = new Vector2(0.35f, 0.9f);
        [Tooltip("If true, pressing the trigger key again while a show is running restarts the timer instead of being ignored.")]
        public bool retriggerRestartsShow = true;

        [Header("Rocket (Launch) Settings")]
        [Tooltip("Time for the rocket to travel from launch point to explosion point.")]
        public Vector2 launchDurationRange = new Vector2(0.75f, 1.2f);
        [Tooltip("How far in from the bottom corners the rockets launch from, in UI units.")]
        public float launchPadding = 24f;
        [Tooltip("Extra height above the panel's vertical center where explosions can occur.")]
        public float topMargin = 20f;
        [Tooltip("Horizontal random spread (in UI units) around center for the explosion point.")]
        public float centerSpread = 220f;
        [Tooltip("How much the rocket arcs sideways on its way up.")]
        public float arcAmount = 80f;
        public float rocketSize = 7f;
        public float trailSpawnInterval = 0.02f;

        [Header("Explosion Settings — bigger numbers = bursts fill more of the screen")]
        public Vector2Int particleCountRange = new Vector2Int(55, 95);
        public Vector2 particleSpeedRange = new Vector2(240f, 520f);
        public Vector2 particleLifeRange = new Vector2(1.8f, 2.8f);
        [Tooltip("Lower gravity lets particles travel further outward before falling, filling more of the screen.")]
        public float gravity = 150f;
        [Tooltip("Lower drag lets particles keep momentum longer, filling more of the screen.")]
        public float drag = 0.3f;
        public Vector2 particleSizeRange = new Vector2(7f, 15f);
        [Range(0f, 0.9f)]
        [Tooltip("Fraction of a particle's lifetime it stays fully bright before starting to fade. Higher = fades later/slower.")]
        public float fadeHoldFraction = 0.55f;

        [Header("Visual Quality")]
        [Tooltip("Adds a secondary faint glow layer under each particle for a brighter pop. Slightly more expensive.")]
        public bool richGlow = true;
        public int circleTextureSize = 64;

        private Sprite circleSprite;
        AviatorWebSocketClient _aviatorWebSocketClient;

        private enum FireworkStyle { Peony, Ring, Willow, Chrysanthemum, Crossette, Strobe, Palm }

        private readonly Color[][] palettes = new Color[][]
        {
            new [] { HexColor("#FF3B3B"), HexColor("#FF7A3B"), HexColor("#FFD23B"), HexColor("#FFFFFF") },
            new [] { HexColor("#3BB8FF"), HexColor("#3B5CFF"), HexColor("#B33BFF"), HexColor("#FFFFFF") },
            new [] { HexColor("#FF3BD1"), HexColor("#FF3B8F"), HexColor("#FFB3E6"), HexColor("#FFFFFF") },
            new [] { HexColor("#3BFFB0"), HexColor("#B0FF3B"), HexColor("#3BFF6E"), HexColor("#FFFFFF") },
            new [] { HexColor("#FFD700"), HexColor("#FFF7C2"), HexColor("#FFFFFF"), HexColor("#FFC24B") },
            new [] { HexColor("#FF3B3B"), HexColor("#3BB8FF"), HexColor("#FFD23B"), HexColor("#3BFF6E"), HexColor("#B33BFF") },
        };

        private static Color HexColor(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        private Coroutine showCoroutine;

        private void Awake()
        {
            circleSprite = GenerateSoftCircleSprite(circleTextureSize);
        }

        private void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;

            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.JackpotReceived += JackpotReceived;

            }
        }

        private void Update()
        {
        
        }

        private void JackpotReceived(string jackpotType, string jackpotValue, float duration, string message = null)
        {
            if (spawnPanel == null) return;

            if (showCoroutine == null)
            {
                showCoroutine = StartCoroutine(ShowRoutine(showDuration));
            }
            else if (retriggerRestartsShow)
            {
                StopCoroutine(showCoroutine);
                showCoroutine = StartCoroutine(ShowRoutine(showDuration));
            }
        }


        public void StartShow(float duration)
        {
            if (showCoroutine != null) StopCoroutine(showCoroutine);
            showCoroutine = StartCoroutine(ShowRoutine(duration));
        }

        public void StopShow()
        {
            if (showCoroutine != null) StopCoroutine(showCoroutine);
            showCoroutine = null;
        }

        private IEnumerator ShowRoutine(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                SpawnRandomVolley();

                float wait = Random.Range(showSpawnIntervalRange.x, showSpawnIntervalRange.y);
                yield return new WaitForSeconds(wait);
                elapsed += wait;
            }
            showCoroutine = null;
        }

        private void SpawnRandomVolley()
        {
            int pattern = Random.Range(0, 6);
            switch (pattern)
            {
                case 0:
                    LaunchFireworkAt(0f);
                    LaunchFireworkAt(1f);
                    break;
                case 1:
                    LaunchFireworkAt(0f);
                    break;
                case 2:
                    LaunchFireworkAt(1f);
                    break;
                case 3:
                    LaunchFireworkAt(0.5f);
                    break;
                case 4:
                    LaunchFireworkAt(Random.Range(0f, 1f));
                    break;
                case 5:
                    StartCoroutine(RapidVolley());
                    break;
            }
        }

        private IEnumerator RapidVolley()
        {
            int shots = Random.Range(2, 4);
            for (int i = 0; i < shots; i++)
            {
                LaunchFireworkAt(Random.Range(0f, 1f));
                yield return new WaitForSeconds(Random.Range(0.08f, 0.18f));
            }
        }

        private void LaunchFireworkAt(float xNormalized)
        {
            Rect r = spawnPanel.rect;

            float startX = Mathf.Lerp(r.xMin + launchPadding, r.xMax - launchPadding, Mathf.Clamp01(xNormalized));
            Vector2 start = new Vector2(startX, r.yMin + launchPadding);

            float targetX = Random.Range(-centerSpread, centerSpread);
            float targetY = r.yMax - topMargin - Random.Range(0f, r.height * 0.25f);
            Vector2 target = new Vector2(targetX, targetY);

            float arcDir = startX < target.x ? 1f : -1f;

            Color[] palette = palettes[Random.Range(0, palettes.Length)];
            FireworkStyle style = (FireworkStyle)Random.Range(0, System.Enum.GetValues(typeof(FireworkStyle)).Length);

            Image rocket = CreateParticleImage(start, palette[palette.Length - 1], rocketSize);
            StartCoroutine(RocketRoutine(rocket.rectTransform, start, target, arcDir, style, palette));
        }

        private IEnumerator RocketRoutine(RectTransform rocket, Vector2 start, Vector2 target, float arcDir, FireworkStyle style, Color[] palette)
        {
            float duration = Random.Range(launchDurationRange.x, launchDurationRange.y);
            float elapsed = 0f;
            float trailTimer = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);

                Vector2 pos = Vector2.Lerp(start, target, eased);
                pos.x += Mathf.Sin(t * Mathf.PI) * arcAmount * arcDir;

                if (rocket != null) rocket.anchoredPosition = pos;

                trailTimer += Time.deltaTime;
                if (trailTimer >= trailSpawnInterval)
                {
                    trailTimer = 0f;
                    SpawnTrailDot(pos, palette[palette.Length - 1], rocketSize * 0.7f);
                }

                yield return null;
            }

            if (rocket != null) Destroy(rocket.gameObject);
            Explode(target, style, palette);
        }

        private void SpawnTrailDot(Vector2 pos, Color color, float size)
        {
            Image dot = CreateParticleImage(pos, color, size);
            StartCoroutine(FadeAndDestroy(dot, Random.Range(0.2f, 0.35f)));
        }

        private IEnumerator FadeAndDestroy(Image img, float life)
        {
            float elapsed = 0f;
            Color c = img.color;
            while (elapsed < life && img != null)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / life;
                img.color = new Color(c.r, c.g, c.b, c.a * (1f - t));
                img.rectTransform.localScale = Vector3.one * (1f - t * 0.5f);
                yield return null;
            }
            if (img != null) Destroy(img.gameObject);
        }

        private void Explode(Vector2 pos, FireworkStyle style, Color[] palette)
        {
            SpawnFlash(pos, palette[palette.Length - 1]);

            int count = Random.Range(particleCountRange.x, particleCountRange.y);

            switch (style)
            {
                case FireworkStyle.Peony:
                    for (int i = 0; i < count; i++)
                    {
                        float angle = Random.Range(0f, 360f);
                        float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y);
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity, false, false, false);
                    }
                    break;

                case FireworkStyle.Ring:
                    for (int i = 0; i < count; i++)
                    {
                        float angle = (360f / count) * i + Random.Range(-3f, 3f);
                        float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y) * 0.9f;
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity * 0.6f, false, false, false);
                    }
                    break;

                case FireworkStyle.Willow:
                    for (int i = 0; i < count; i++)
                    {
                        float angle = Random.Range(0f, 360f);
                        float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y) * 0.75f;
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity * 1.6f, true, false, false);
                    }
                    break;

                case FireworkStyle.Chrysanthemum:
                    for (int i = 0; i < count; i++)
                    {
                        float angle = Random.Range(0f, 360f);
                        float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y);
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity, true, false, false);
                    }
                    StartCoroutine(DelayedMiniBurst(pos, palette, 0.25f));
                    break;

                case FireworkStyle.Crossette:
                    int mainCount = Mathf.Max(6, count / 5);
                    for (int i = 0; i < mainCount; i++)
                    {
                        float angle = (360f / mainCount) * i;
                        float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y);
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity, false, false, true, palette);
                    }
                    break;

                case FireworkStyle.Strobe:
                    for (int i = 0; i < count; i++)
                    {
                        float angle = Random.Range(0f, 360f);
                        float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y);
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity, false, true, false);
                    }
                    break;

                case FireworkStyle.Palm:
                    int palmCount = Mathf.Max(8, count / 4);
                    for (int i = 0; i < palmCount; i++)
                    {
                        float angle = Random.Range(0f, 360f);
                        float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y) * 1.3f;
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity * 0.8f, true, false, false, null, particleSizeRange.y * 1.4f);
                    }
                    break;
            }
        }

        private Color RandomPaletteColor(Color[] palette) => palette[Random.Range(0, palette.Length)];

        private IEnumerator DelayedMiniBurst(Vector2 pos, Color[] palette, float delay)
        {
            yield return new WaitForSeconds(delay);
            int count = Random.Range(12, 20);
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, 360f);
                float speed = Random.Range(particleSpeedRange.x, particleSpeedRange.y) * 0.5f;
                SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(palette), gravity, false, false, false, null, particleSizeRange.x * 0.7f, particleLifeRange.x * 0.6f);
            }
        }

        private void SpawnFlash(Vector2 pos, Color color)
        {
            Image flash = CreateParticleImage(pos, Color.white, particleSizeRange.y * 3f);
            StartCoroutine(FlashRoutine(flash, color));
        }

        private IEnumerator FlashRoutine(Image flash, Color tint)
        {
            float life = 0.22f;
            float elapsed = 0f;
            while (elapsed < life && flash != null)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / life;
                float scale = Mathf.Lerp(0.3f, 2.2f, t);
                flash.rectTransform.localScale = Vector3.one * scale;
                Color c = Color.Lerp(Color.white, tint, t);
                flash.color = new Color(c.r, c.g, c.b, 1f - t);
                yield return null;
            }
            if (flash != null) Destroy(flash.gameObject);
        }

        private void SpawnBurstParticle(
            Vector2 origin, float angleDeg, float speed, Color color, float grav,
            bool trail, bool flicker, bool splitLater, Color[] splitPalette = null,
            float? sizeOverride = null, float? lifeOverride = null)
        {
            float size = sizeOverride ?? Random.Range(particleSizeRange.x, particleSizeRange.y);
            float life = lifeOverride ?? Random.Range(particleLifeRange.x, particleLifeRange.y);
            Vector2 dir = new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad));
            Vector2 velocity = dir * speed;

            Image glow = null;
            if (richGlow)
            {
                glow = CreateParticleImage(origin, color, size * 2.2f);
                Color gc = glow.color;
                glow.color = new Color(gc.r, gc.g, gc.b, 0.35f);
            }

            Image core = CreateParticleImage(origin, color, size);

            StartCoroutine(ParticleRoutine(core, glow, origin, velocity, grav, life, color, trail, flicker, splitLater, splitPalette));
        }

        private IEnumerator ParticleRoutine(
            Image core, Image glow, Vector2 pos, Vector2 velocity, float grav, float life,
            Color baseColor, bool trail, bool flicker, bool splitLater, Color[] splitPalette)
        {
            float elapsed = 0f;
            float trailTimer = 0f;
            bool hasSplit = false;
            float splitDelay = life * 0.4f;

            while (elapsed < life)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                velocity.y -= grav * dt;
                velocity *= Mathf.Clamp01(1f - drag * dt);
                pos += velocity * dt;

                float t = elapsed / life;

                float fadeT = Mathf.Clamp01((t - fadeHoldFraction) / Mathf.Max(0.0001f, 1f - fadeHoldFraction));
                float fade = 1f - fadeT;

                if (flicker)
                {
                    fade *= (Mathf.Sin(elapsed * 28f) > 0f) ? 1f : 0.15f;
                }

                if (core != null)
                {
                    core.rectTransform.anchoredPosition = pos;
                    core.color = new Color(baseColor.r, baseColor.g, baseColor.b, fade);
                    core.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.5f, fadeT);
                }
                if (glow != null)
                {
                    glow.rectTransform.anchoredPosition = pos;
                    glow.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0.35f * fade);
                    glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, fadeT);
                }

                if (trail)
                {
                    trailTimer += dt;
                    if (trailTimer >= 0.035f)
                    {
                        trailTimer = 0f;
                        SpawnTrailDot(pos, baseColor, Mathf.Max(2f, (core != null ? 4f : 3f)));
                    }
                }

                if (splitLater && !hasSplit && elapsed >= splitDelay && splitPalette != null)
                {
                    hasSplit = true;
                    int miniCount = Random.Range(5, 8);
                    for (int i = 0; i < miniCount; i++)
                    {
                        float angle = Random.Range(0f, 360f);
                        float speed = Random.Range(60f, 130f);
                        SpawnBurstParticle(pos, angle, speed, RandomPaletteColor(splitPalette), grav, false, false, false, null, particleSizeRange.x * 0.6f, life * 0.4f);
                    }
                }

                yield return null;
            }

            if (core != null) Destroy(core.gameObject);
            if (glow != null) Destroy(glow.gameObject);
        }

        private Image CreateParticleImage(Vector2 anchoredPos, Color color, float size)
        {
            GameObject go = new GameObject("FX_Particle", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(spawnPanel, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = anchoredPos;

            Image img = go.GetComponent<Image>();
            img.sprite = circleSprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Sprite GenerateSoftCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 center = new Vector2(size / 2f, size / 2f);
            float maxDist = size / 2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    float t = Mathf.Clamp01(dist / maxDist);
                    float alpha = Mathf.SmoothStep(1f, 0f, t);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();

            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }


        void OnDisable()
        {
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.JackpotReceived -= JackpotReceived;

            }

        }
    }
}
