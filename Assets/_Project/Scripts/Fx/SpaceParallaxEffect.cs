using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    [RequireComponent(typeof(RectTransform))]
    public class SpaceParallaxEffect : MonoBehaviour
    {

        [Header("Panel (leave empty to use this object's RectTransform)")]
        public RectTransform panel;

        [Header("Star Sprites (optional - only used if 'Use Procedural Stars' below is off)")]
        public List<Sprite> starSprites = new List<Sprite>();

        [Header("Planet Sprites (assign your 4 planet images)")]
        public List<Sprite> planetSprites = new List<Sprite>();

        [Header("Big Intro Planets (2 images, shown once at start)")]
        public List<Sprite> bigPlanetSprites = new List<Sprite>();
        public Vector2 bigPlanetSizeRange = new Vector2(180f, 260f);
        public float bigPlanetIntroDuration = 2.5f;
        public float bigPlanetDriftSpeed = 4f;
        AviatorWebSocketClient aviatorWebSocketClient;

        [Header("Server Odds -> Speed Scaling")]
        [Tooltip("The current multiplier reported by the server (clamped to maxOddsMultiplier).")]
        public float currentMultiplier = 1.00f;
        [Tooltip("Multiplier value at which the speed boost stops increasing.")]
        public float maxOddsMultiplier = 25f;
        [Tooltip("How much faster everything drifts once the multiplier reaches maxOddsMultiplier (1 = no boost).")]
        public float maxSpeedBoost = 3f;
        [Tooltip("How quickly the speed boost eases toward its target when the odds update (units/second).")]
        public float speedBoostLerpSpeed = 2f;

        // Smoothly-interpolated multiplier applied on top of speedMultiplier, driven by currentMultiplier.
        private float speedBoost = 1f;
        private float targetSpeedBoost = 1f;

        [System.Serializable]
        public class StarLayer
        {
            public string layerName = "Far Stars";
            [Tooltip("How many star sprites to spawn in this layer")]
            public int count = 60;
            [Tooltip("Tiny size range for this depth layer (pixels)")]
            public Vector2 sizeRange = new Vector2(1.5f, 3.5f);
            [Tooltip("Drift speed range (pixels/second) at full speed")]
            public Vector2 speedRange = new Vector2(4f, 10f);
            [Tooltip("Base alpha range (dimmer = farther)")]
            public Vector2 alphaRange = new Vector2(0.25f, 0.9f);
            [Tooltip("Blink cycle duration range, seconds")]
            public Vector2 blinkDurationRange = new Vector2(1f, 3f);
        }

        [System.Serializable]
        public class PlanetLayer
        {
            public string layerName = "Planets Near";
            public int count = 2;
            public Vector2 sizeRange = new Vector2(30f, 60f);
            public Vector2 speedRange = new Vector2(12f, 22f);
            public Vector2 alphaRange = new Vector2(0.6f, 1f);
        }

        [Header("Star Layers (order = depth, first = farthest)")]
        public StarLayer[] starLayers = new StarLayer[]
        {
            new StarLayer{ layerName = "Far Stars",  count = 80, sizeRange = new Vector2(10f,20f),  speedRange = new Vector2(2f,5f),  alphaRange = new Vector2(0.2f,0.6f) },
            new StarLayer{ layerName = "Mid Stars",  count = 50, sizeRange = new Vector2(20f,35f),  speedRange = new Vector2(6f,10f), alphaRange = new Vector2(0.4f,0.8f) },
            new StarLayer{ layerName = "Near Stars", count = 30, sizeRange = new Vector2(30f,50f),  speedRange = new Vector2(10f,16f),alphaRange = new Vector2(0.6f,1f) },
        };

        [Header("Planet Layers")]
        public PlanetLayer[] planetLayers = new PlanetLayer[]
        {
            new PlanetLayer{ layerName = "Far Planets",  count = 2, sizeRange = new Vector2(200f,350f), speedRange = new Vector2(8f,14f) },
            new PlanetLayer{ layerName = "Near Planets", count = 2, sizeRange = new Vector2(350f,550f), speedRange = new Vector2(16f,24f) },
        };

        [Header("Drift Direction (normalized, shared by all layers)")]
        Vector2 driftDirection = new Vector2(-1F, -1.2F);

        [Header("Interactivity")]
        [Tooltip("Planets rotate at a random speed in this range (degrees/second, sign is random). Spin scales with the odds-driven speed.")]
        public Vector2 planetSpinRange = new Vector2(6f, 22f);
        [Tooltip("How far (UI pixels) the nearest layer leans toward where the players are pointing. 0 = off.")]
        public float pointerParallaxPixels = 36f;
        [Tooltip("Maximum screen-shake displacement (UI pixels) at full trauma. 0 = off.")]
        public float shakePixels = 14f;
        [Tooltip("How much planets swell (fraction) when the multiplier hits a milestone or the plane crashes.")]
        public float milestonePulseScale = 0.08f;

        [Header("Timing")]
        [Tooltip("Time to smoothly ramp UP to full speed")]
        public float startTransitionDuration = 2.5f;
        [Tooltip("Time to smoothly ramp DOWN to a stop")]
        public float stopTransitionDuration = 2.5f;
        public LeanTweenType startEase = LeanTweenType.easeInSine;
        public LeanTweenType stopEase = LeanTweenType.easeOutSine;

        [Header("Keyboard Controls")]
        public bool enableKeyboardControls = true;
        public KeyCode resetKey = KeyCode.R;
        public KeyCode stopKey = KeyCode.S;
        public KeyCode continueKey = KeyCode.C;


        [Header("Procedural Stars & Background (no images required)")]
        [Tooltip("If on, star sprites are generated at runtime (soft glowing dots) and 'Star Sprites' above is ignored. Turn off to use your own starSprites list exactly as before.")]
        public bool useProceduralStars = true;
        [Tooltip("Chance (per star) that it gets a subtle 4-point sparkle cross instead of a plain glow dot.")]
        [Range(0f, 1f)] public float starSparkleChance = 0.25f;
        [Tooltip("Scales every procedural star's size on top of its layer's sizeRange. Raise this if stars feel too small.")]
        [Range(0.5f, 4f)] public float starSizeMultiplier = 2.2f;
        [Tooltip("Raises the floor on how dim a procedural star can be, so the field doesn't feel washed out.")]
        [Range(0f, 1f)] public float starMinBrightness = 0.8f;
        [Tooltip("Opacity of the small, sharp bright point at the center of each procedural star (the halo is separate and stays soft).")]
        [Range(0f, 1f)] public float starCoreBrightness = 0.95f;

        [Header("Space Backdrop")]
        public bool showBackdrop = true;
        public Color backdropBaseColor = new Color(0.010f, 0.014f, 0.045f, 1f);
        [Range(2, 10)] public int nebulaBlobCount = 5;
        [Tooltip("Blob size as a fraction of the panel's largest dimension.")]
        public Vector2 nebulaBlobSizeRange = new Vector2(0.55f, 0.95f);
        [Range(0f, 1f)] public float nebulaOpacity = 0.30f;
        [Tooltip("Very slow breathing/drift so the nebula doesn't feel static.")]
        public float nebulaPulseDuration = 9f;

        [Header("Planet Glow")]
        public bool enablePlanetGlow = true;
        [Range(1.1f, 3f)] public float planetGlowSizeMultiplier = 1.8f;
        [Range(0f, 1f)] public float planetGlowAlpha = 0.35f;
        public float planetGlowPulseDuration = 2.5f;
        [Tooltip("Scales every planet's size (regular layers and big intro planets) on top of their sizeRange. Raise this if planets feel too small.")]
        [Range(0.5f, 3f)] public float planetSizeMultiplier = 1.7f;

        [Header("Shooting Stars (extra flair)")]
        public bool enableShootingStars = true;
        public Vector2 shootingStarIntervalRange = new Vector2(2.5f, 6f);
        public Vector2 shootingStarLengthRange = new Vector2(80f, 180f);
        public float shootingStarTravelTime = 0.8f;

        // Soft, cosmic star/nebula/glow palette - kept separate from any gameplay data.
        static readonly Color[] StarPalette =
        {
            new Color(1f, 1f, 1f),
            new Color(0.75f, 0.85f, 1f),
            new Color(1f, 0.92f, 0.75f),
            new Color(0.80f, 0.90f, 1f),
            new Color(1f, 0.85f, 0.95f),
        };
        static readonly Color[] NebulaPalette =
        {
            new Color(0.14f, 0.10f, 0.55f),
            new Color(0.42f, 0.10f, 0.52f),
            new Color(0.05f, 0.22f, 0.60f),
            new Color(0.52f, 0.10f, 0.34f),
            new Color(0.10f, 0.32f, 0.62f),
            new Color(0.30f, 0.60f, 0.55f),
        };
        static readonly Color[] GlowPalette =
        {
            new Color(0.55f, 0.80f, 1f),
            new Color(1f, 0.75f, 0.45f),
            new Color(0.80f, 0.55f, 1f),
            new Color(0.55f, 1f, 0.85f),
            new Color(1f, 0.55f, 0.70f),
        };

        // Cached procedural assets, shared by every instance/rebuild so we only pay the cost once.
        static Sprite s_GlowSprite;
        static Sprite s_BeamSprite;
        static Material s_AdditiveMaterial;
        static bool s_TriedAdditiveMaterial;

        RectTransform backdropContainer;
        Coroutine shootingStarRoutine;

        private class MovingObject
        {
            public RectTransform rt;
            public float speed;
            public bool isBig;
            public float spin;          // degrees per second at full drift speed (0 = does not rotate)
            public float depth;         // 0 (far) .. 1 (near): how strongly it reacts to pointer parallax
            public bool pulses;         // planets swell briefly on milestones / crashes
            public Vector2 parallaxApplied;
        }

        private readonly List<MovingObject> movingObjects = new List<MovingObject>();
        private readonly List<RectTransform> spawnedRoots = new List<RectTransform>();
        private RectTransform layerContainer;

        private float speedMultiplier = 0f;
        private float pulse;               // 0..1+, decays; planets swell with it
        private float lastPulseMilestone = 1f;
        private int speedTweenId = -1;

        private float halfW, halfH;
        private const float wrapBuffer = 20f;


        void Awake()
        {
            LeanTween.init(2000);

            if (panel == null)
                panel = GetComponent<RectTransform>();
        }

        void Start()
        {
            aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            if (aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.OddsReceived += OddsReceived;
                aviatorWebSocketClient.GameStateReceived += HandleGameStateReceived;
            }
            BuildScene();
            StartAnimation();
        }

        void Update()
        {

            float dt = Time.deltaTime;

            // Ease the odds-driven speed boost toward its target so multiplier updates don't cause visible snaps.
            if (!Mathf.Approximately(speedBoost, targetSpeedBoost))
                speedBoost = Mathf.MoveTowards(speedBoost, targetSpeedBoost, speedBoostLerpSpeed * dt);

            pulse = Mathf.MoveTowards(pulse, 0f, dt * 1.6f);

            // Always run: drift and spin are scaled by speedMultiplier (0 when stopped), while pointer parallax
            // and the milestone / crash pulse keep reacting even when the scene is not drifting.
            for (int i = movingObjects.Count - 1; i >= 0; i--)
                MoveAndWrap(movingObjects[i], dt);

            ApplyContainerMotion();
        }

        // Whole-layer shake, plus a gentler (further away) shake on the backdrop so the depth reads.
        private void ApplyContainerMotion()
        {
            if (shakePixels <= 0f) return;

            if (layerContainer != null)
                layerContainer.anchoredPosition = ScreenTrauma.Offset(shakePixels, 1.3f);
            if (backdropContainer != null)
                backdropContainer.anchoredPosition = ScreenTrauma.Offset(shakePixels * 0.4f, 7.9f);
        }


        private void OddsReceived(string odds)
        {
            if (Numeric.TryParse(odds, out float serverOdd))
            {
                // Use the server odd to modify each parallax speed, until the multiplier reaches
                // maxOddsMultiplier (25x), at which point the speed boost stops increasing.
                currentMultiplier = Mathf.Min(serverOdd, maxOddsMultiplier) * 2;

                foreach (float milestone in new[] { 2f, 3f, 5f, 10f, 15f, 30f })
                {
                    if (lastPulseMilestone < milestone && serverOdd >= milestone)
                    {
                        pulse = 1f;
                        break;
                    }
                }
                lastPulseMilestone = Mathf.Max(lastPulseMilestone, serverOdd);

                float t = Mathf.InverseLerp(1f, maxOddsMultiplier, currentMultiplier);
                targetSpeedBoost = Mathf.Lerp(1f, maxSpeedBoost, t);
            }
        }

        private void HandleGameStateReceived(GameStatusEnum gamestatus)
        {
            switch (gamestatus)
            {
                case GameStatusEnum.Betting:
                    // ResetAnimation();
                    // StopAnimation();
                    break;

                case GameStatusEnum.Running:
                    // ResetAnimation();
                    lastPulseMilestone = 1f;
                    StartAnimation();
                    break;

                case GameStatusEnum.Crash:
                    pulse = 1.5f;
                    StopAnimation();
                    break;

                case GameStatusEnum.Next:
                    // ResetAnimation();
                    break;
            }
        }
   

        public void StartAnimation()
        {
            LeanTween.cancel(gameObject, speedTweenId);
            float from = speedMultiplier;
            speedTweenId = LeanTween.value(gameObject, from, 1f, startTransitionDuration)
                .setEase(startEase)
                .setOnUpdate((float v) => { speedMultiplier = v; })
                .uniqueId;
        }

        public void ContinueAnimation()
        {
            StartAnimation();
        }

        public void StopAnimation()
        {
            LeanTween.cancel(gameObject, speedTweenId);
            float from = speedMultiplier;
            speedTweenId = LeanTween.value(gameObject, from, 0f, stopTransitionDuration)
                .setEase(stopEase)
                .setOnUpdate((float v) => { speedMultiplier = v; })
                .uniqueId;
        }

        public void ResetAnimation()
        {
            LeanTween.cancel(gameObject, speedTweenId);
            speedMultiplier = 0f;

            // Reset the odds-driven boost back to baseline for the next round.
            currentMultiplier = 1f;
            targetSpeedBoost = 1f;
            speedBoost = 1f;

            ClearScene();
            BuildScene();
            StartAnimation();
        }


        private void ClearScene()
        {
            foreach (var rt in spawnedRoots)
            {
                if (rt != null)
                    LeanTween.cancel(rt.gameObject);
            }

            if (shootingStarRoutine != null)
            {
                StopCoroutine(shootingStarRoutine);
                shootingStarRoutine = null;
            }

            if (backdropContainer != null)
            {
                LeanTween.cancel(backdropContainer.gameObject);
                foreach (Transform child in backdropContainer)
                    LeanTween.cancel(child.gameObject);
                Destroy(backdropContainer.gameObject);
                backdropContainer = null;
            }

            if (layerContainer != null)
                Destroy(layerContainer.gameObject);

            movingObjects.Clear();
            spawnedRoots.Clear();
        }

        private void BuildScene()
        {
            halfW = panel.rect.width * 0.5f;
            halfH = panel.rect.height * 0.5f;

            driftDirection = driftDirection.sqrMagnitude > 0.0001f ? driftDirection.normalized : new Vector2(-1f, 0f);

            EnsureProceduralAssets();

            if (showBackdrop)
                BuildBackdrop();

            GameObject containerGO = new GameObject("SpaceParallax_Layers", typeof(RectTransform));
            layerContainer = containerGO.GetComponent<RectTransform>();
            layerContainer.SetParent(panel, false);
            layerContainer.anchorMin = Vector2.zero;
            layerContainer.anchorMax = Vector2.one;
            layerContainer.offsetMin = Vector2.zero;
            layerContainer.offsetMax = Vector2.zero;

            if (useProceduralStars || starSprites.Count > 0)
                foreach (var layer in starLayers)
                    SpawnStarLayer(layer);

            if (planetSprites.Count > 0)
                foreach (var layer in planetLayers)
                    SpawnPlanetLayer(layer);

            if (bigPlanetSprites.Count > 0)
                SpawnBigPlanets();

            if (enableShootingStars)
                shootingStarRoutine = StartCoroutine(ShootingStarLoop());
        }

        private RectTransform CreateImageObject(string name, Sprite sprite, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(layerContainer, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;

            spawnedRoots.Add(rt);
            return rt;
        }

        private Vector2 RandomPositionInPanel()
        {
            return new Vector2(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH));
        }

        private void SpawnStarLayer(StarLayer layer)
        {
            for (int i = 0; i < layer.count; i++)
            {
                RectTransform rt;
                Image img;

                float baseAlpha;

                if (useProceduralStars)
                {
                    float size = Random.Range(layer.sizeRange.x, layer.sizeRange.y) * starSizeMultiplier;
                    rt = CreateImageObject("Star_" + layer.layerName + "_" + i, s_GlowSprite, size * 3.2f);
                    img = rt.GetComponent<Image>();
                    if (s_AdditiveMaterial != null) img.material = s_AdditiveMaterial;
                    img.color = StarPalette[Random.Range(0, StarPalette.Length)];

                    // Floor the brightness so procedural stars always read as punchy rather than washed out.
                    baseAlpha = Mathf.Max(Random.Range(layer.alphaRange.x, layer.alphaRange.y), starMinBrightness);

                    // A small, sharp, near-opaque core sits on top of the soft halo so each star has a
                    // crisp bright point (not just a blurry glow), like the reference images.
                    AddStarCore(rt, size, img.color, baseAlpha);

                    if (Random.value < starSparkleChance)
                        AddStarSparkle(rt, size, img.color);
                }
                else
                {
                    Sprite sprite = starSprites[Random.Range(0, starSprites.Count)];
                    float size = Random.Range(layer.sizeRange.x, layer.sizeRange.y);
                    rt = CreateImageObject("Star_" + layer.layerName + "_" + i, sprite, size);
                    img = rt.GetComponent<Image>();
                    baseAlpha = Random.Range(layer.alphaRange.x, layer.alphaRange.y);
                }

                rt.anchoredPosition = RandomPositionInPanel();

                Color c = img.color;
                c.a = baseAlpha;
                img.color = c;

                float blinkDuration = Random.Range(layer.blinkDurationRange.x, layer.blinkDurationRange.y);
                float minBlinkAlpha = Mathf.Max(0.05f, baseAlpha * 0.15f);
                LeanTween.alpha(rt, minBlinkAlpha, blinkDuration)
                    .setEase(LeanTweenType.easeInOutSine)
                    .setLoopPingPong(-1)
                    .setDelay(Random.Range(0f, blinkDuration));

                float speed = Random.Range(layer.speedRange.x, layer.speedRange.y);
                movingObjects.Add(new MovingObject
                {
                    rt = rt, speed = speed, isBig = false, pulses = true,
                    depth = Mathf.Clamp01(speed / 25f),
                    spin = Random.Range(planetSpinRange.x, planetSpinRange.y) * (Random.value < 0.5f ? -1f : 1f)
                });
            }
        }

        // Adds a small, sharp, near-opaque point at the star's center so it reads as a bright star
        // rather than just a soft blurry halo. The halo (parent) stays large and soft around it.
        private void AddStarCore(RectTransform starRt, float size, Color tint, float haloAlpha)
        {
            if (s_GlowSprite == null) return;

            GameObject go = new GameObject("Core", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(starRt, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            float coreSize = size * 1.1f;
            rt.sizeDelta = new Vector2(coreSize, coreSize);

            Image img = go.GetComponent<Image>();
            img.sprite = s_GlowSprite;
            img.raycastTarget = false;
            if (s_AdditiveMaterial != null) img.material = s_AdditiveMaterial;
            Color c = Color.Lerp(tint, Color.white, 0.6f);
            c.a = Mathf.Clamp01(starCoreBrightness * Mathf.Max(haloAlpha, 0.6f));
            img.color = c;
        }

        // Adds a thin glowing "+" cross behind a star so a few of them read as bright sparkling stars.
        private void AddStarSparkle(RectTransform starRt, float size, Color tint)
        {
            if (s_BeamSprite == null) return;

            float len = size * 6f;
            float thick = Mathf.Max(1f, size * 0.35f);

            for (int k = 0; k < 2; k++)
            {
                GameObject go = new GameObject("Sparkle", typeof(RectTransform), typeof(Image));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(starRt, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(len, thick);
                rt.localRotation = Quaternion.Euler(0f, 0f, k == 0 ? 0f : 90f);

                Image img = go.GetComponent<Image>();
                img.sprite = s_BeamSprite;
                img.raycastTarget = false;
                Color c = tint; c.a = 0.6f;
                img.color = c;
                if (s_AdditiveMaterial != null) img.material = s_AdditiveMaterial;
            }
        }

        private void SpawnPlanetLayer(PlanetLayer layer)
        {
            for (int i = 0; i < layer.count; i++)
            {
                Sprite sprite = planetSprites[Random.Range(0, planetSprites.Count)];
                float size = Random.Range(layer.sizeRange.x, layer.sizeRange.y) * planetSizeMultiplier;
                RectTransform rt = CreateImageObject("Planet_" + layer.layerName + "_" + i, sprite, size);
                rt.anchoredPosition = RandomPositionInPanel();

                Image img = rt.GetComponent<Image>();
                Color c = img.color;
                c.a = Random.Range(layer.alphaRange.x, layer.alphaRange.y);
                img.color = c;

                if (enablePlanetGlow)
                    AddPlanetGlow(rt, size, 1f);

                float speed = Random.Range(layer.speedRange.x, layer.speedRange.y);
                movingObjects.Add(new MovingObject { rt = rt, speed = speed, isBig = false });
            }
        }

        private void SpawnBigPlanets()
        {
            int spawnCount = Mathf.Min(2, bigPlanetSprites.Count);
            for (int i = 0; i < spawnCount; i++)
            {
                Sprite sprite = bigPlanetSprites[i];
                float size = Random.Range(bigPlanetSizeRange.x, bigPlanetSizeRange.y) * planetSizeMultiplier;
                RectTransform rt = CreateImageObject("BigPlanet_Intro_" + i, sprite, size);

                float startX = (i % 2 == 0) ? -halfW - size : halfW + size;
                rt.anchoredPosition = new Vector2(startX, Random.Range(-halfH * 0.4f, halfH * 0.4f));

                Image img = rt.GetComponent<Image>();
                Color c = img.color;
                c.a = 0f;
                img.color = c;
                rt.localScale = Vector3.zero;

                LeanTween.scale(rt, Vector3.one, bigPlanetIntroDuration).setEase(LeanTweenType.easeOutBack);
                LeanTween.alpha(rt, 1f, bigPlanetIntroDuration).setEase(LeanTweenType.easeOutSine);

                if (enablePlanetGlow)
                    AddPlanetGlow(rt, size, bigPlanetIntroDuration);

                movingObjects.Add(new MovingObject
                {
                    rt = rt, speed = bigPlanetDriftSpeed, isBig = true, depth = 0.5f,
                    spin = Random.Range(planetSpinRange.x, planetSpinRange.y) * 0.4f * (Random.value < 0.5f ? -1f : 1f)
                });
            }
        }

        // Adds a soft additive halo as a child of a planet, so it always tracks the planet's
        // movement/wrap for free. fadeInDuration > 0 fades the glow in alongside an intro tween.
        private void AddPlanetGlow(RectTransform planetRt, float planetSize, float fadeInDuration)
        {
            if (s_GlowSprite == null) return;

            GameObject go = new GameObject("Glow", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(planetRt, false);
            rt.SetAsFirstSibling();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            float glowSize = planetSize * planetGlowSizeMultiplier;
            rt.sizeDelta = new Vector2(glowSize, glowSize);

            Image img = go.GetComponent<Image>();
            img.sprite = s_GlowSprite;
            img.raycastTarget = false;
            if (s_AdditiveMaterial != null) img.material = s_AdditiveMaterial;

            Color tint = GlowPalette[Random.Range(0, GlowPalette.Length)];
            float targetAlpha = planetGlowAlpha;
            tint.a = fadeInDuration > 0f ? 0f : targetAlpha;
            img.color = tint;

            spawnedRoots.Add(rt);

            float pulseLow = targetAlpha * 0.45f;
            System.Action beginPulse = () =>
            {
                LeanTween.alpha(rt, pulseLow, planetGlowPulseDuration)
                    .setEase(LeanTweenType.easeInOutSine)
                    .setLoopPingPong(-1)
                    .setDelay(Random.Range(0f, planetGlowPulseDuration));
            };

            if (fadeInDuration > 0f)
            {
                LeanTween.alpha(rt, targetAlpha, fadeInDuration)
                    .setEase(LeanTweenType.easeOutSine)
                    .setOnComplete(beginPulse);
            }
            else
            {
                beginPulse();
            }
        }

        // Deep-space backdrop: a solid base colour plus a handful of large, slow-breathing
        // colour-tinted nebula clouds. Built once per BuildScene, sits behind everything else.
        private void BuildBackdrop()
        {
            GameObject bgGO = new GameObject("SpaceParallax_Backdrop", typeof(RectTransform));
            backdropContainer = bgGO.GetComponent<RectTransform>();
            backdropContainer.SetParent(panel, false);
            backdropContainer.SetAsFirstSibling();
            backdropContainer.anchorMin = Vector2.zero;
            backdropContainer.anchorMax = Vector2.one;
            backdropContainer.offsetMin = Vector2.zero;
            backdropContainer.offsetMax = Vector2.zero;

            GameObject baseGO = new GameObject("BaseColor", typeof(RectTransform), typeof(Image));
            RectTransform baseRt = baseGO.GetComponent<RectTransform>();
            baseRt.SetParent(backdropContainer, false);
            baseRt.anchorMin = Vector2.zero;
            baseRt.anchorMax = Vector2.one;
            baseRt.offsetMin = Vector2.zero;
            baseRt.offsetMax = Vector2.zero;
            Image baseImg = baseGO.GetComponent<Image>();
            baseImg.color = backdropBaseColor;
            baseImg.raycastTarget = false;

            if (s_GlowSprite == null) return;

            float big = Mathf.Max(panel.rect.width, panel.rect.height);
            for (int i = 0; i < nebulaBlobCount; i++)
            {
                GameObject go = new GameObject("Nebula_" + i, typeof(RectTransform), typeof(Image));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(backdropContainer, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                float size = big * Random.Range(nebulaBlobSizeRange.x, nebulaBlobSizeRange.y);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH));
                rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

                Image img = go.GetComponent<Image>();
                img.sprite = s_GlowSprite;
                img.raycastTarget = false;
                Color c = NebulaPalette[Random.Range(0, NebulaPalette.Length)];
                float baseA = nebulaOpacity * Random.Range(0.7f, 1f);
                c.a = baseA;
                img.color = c;

                float dur = nebulaPulseDuration * Random.Range(0.8f, 1.3f);
                LeanTween.alpha(rt, baseA * 0.4f, dur)
                    .setEase(LeanTweenType.easeInOutSine)
                    .setLoopPingPong(-1)
                    .setDelay(Random.Range(0f, dur));
            }
        }

        // Occasional bright streak crossing the panel for extra "wow" - purely cosmetic, fully
        // self-cleaning, and independent from the main drift/wrap/odds systems.
        private IEnumerator ShootingStarLoop()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(shootingStarIntervalRange.x, shootingStarIntervalRange.y));
                if (layerContainer == null || s_BeamSprite == null) yield break;
                SpawnShootingStar();
            }
        }

        private void SpawnShootingStar()
        {
            GameObject go = new GameObject("ShootingStar", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(layerContainer, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            float length = Random.Range(shootingStarLengthRange.x, shootingStarLengthRange.y);
            rt.sizeDelta = new Vector2(length, Mathf.Max(2f, length * 0.03f));

            Vector2 start = new Vector2(Random.Range(-halfW, halfW * 0.2f), halfH + 20f);
            Vector2 travel = new Vector2(Random.Range(-0.6f, -1.1f), Random.Range(-1.6f, -1.1f)).normalized * (halfH * 2.2f);
            Vector2 end = start + travel;
            float angle = Mathf.Atan2(travel.y, travel.x) * Mathf.Rad2Deg;

            rt.anchoredPosition = start;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);

            Image img = go.GetComponent<Image>();
            img.sprite = s_BeamSprite;
            img.raycastTarget = false;
            if (s_AdditiveMaterial != null) img.material = s_AdditiveMaterial;
            Color c = StarPalette[Random.Range(0, StarPalette.Length)];
            c.a = 0f;
            img.color = c;

            LeanTween.alpha(rt, 0.9f, shootingStarTravelTime * 0.15f).setEase(LeanTweenType.easeOutSine);
            LeanTween.moveLocal(go, end, shootingStarTravelTime).setEase(LeanTweenType.easeInSine);
            LeanTween.alpha(rt, 0f, shootingStarTravelTime * 0.4f)
                .setDelay(shootingStarTravelTime * 0.6f)
                .setOnComplete(() => { if (go != null) Destroy(go); });
        }

        // ---------------------------------------------------------------------------------
        //  Procedural texture / sprite / material generation (built once, cached statically)
        // ---------------------------------------------------------------------------------
        private static void EnsureProceduralAssets()
        {
            if (s_GlowSprite == null)
                s_GlowSprite = BuildGlowSprite(128);

            if (s_BeamSprite == null)
                s_BeamSprite = BuildBeamSprite(64, 16);

            if (!s_TriedAdditiveMaterial)
            {
                s_TriedAdditiveMaterial = true;
                string[] names = { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive" };
                foreach (var n in names)
                {
                    Shader sh = Shader.Find(n);
                    if (sh != null && sh.isSupported)
                    {
                        s_AdditiveMaterial = new Material(sh);
                        s_AdditiveMaterial.hideFlags = HideFlags.HideAndDontSave;
                        break;
                    }
                }
            }
        }

        // Soft round radial-gradient glow, used for stars, nebula blobs and planet halos.
        private static Sprite BuildGlowSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;

            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size) * 2f - 1f;
                    float r2 = u * u + v * v;
                    float a = Mathf.Exp(-r2 * 6f) * Mathf.Clamp01(1f - Mathf.Sqrt(r2));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // Uniform glowing line (gaussian across, soft ends) used for sparkle crosses and shooting stars.
        private static Sprite BuildBeamSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;

            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = ((y + 0.5f) / h) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float u = ((x + 0.5f) / w) * 2f - 1f;
                    float endFade = Mathf.Clamp01(1f - Mathf.Abs(u));
                    float a = Mathf.Exp(-v * v * 10f) * Mathf.Pow(endFade, 1.4f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }


        private void MoveAndWrap(MovingObject obj, float dt)
        {
            if (obj.rt == null)
            {
                movingObjects.Remove(obj);
                return;
            }

            Vector2 pos = obj.rt.anchoredPosition;
            // speedBoost (derived from the live server multiplier, capped at maxOddsMultiplier) scales
            // every layer's drift speed uniformly, so the whole scene visibly speeds up as the round climbs.
            pos += driftDirection * obj.speed * speedMultiplier * speedBoost * dt;

            // Lean toward where the players are pointing; nearer layers (higher depth) lean further. Applied as a
            // delta against what was applied last frame, so it never accumulates into the drift.
            Vector2 parallax = PointerSteer.Value * (pointerParallaxPixels * obj.depth);
            pos += parallax - obj.parallaxApplied;
            obj.parallaxApplied = parallax;

            if (obj.spin != 0f)
                obj.rt.Rotate(0f, 0f, obj.spin * speedMultiplier * speedBoost * dt);

            if (obj.pulses)
                obj.rt.localScale = Vector3.one * (1f + milestonePulseScale * pulse);

            bool exitedX = pos.x < -halfW - wrapBuffer || pos.x > halfW + wrapBuffer;
            bool exitedY = pos.y < -halfH - wrapBuffer || pos.y > halfH + wrapBuffer;

            if (exitedX || exitedY)
            {
                if (obj.isBig)
                {
                    movingObjects.Remove(obj);
                    Destroy(obj.rt.gameObject);
                    return;
                }

                if (exitedX)
                {
                    pos.x = pos.x < 0 ? halfW + wrapBuffer * 0.5f : -halfW - wrapBuffer * 0.5f;
                    pos.y = Random.Range(-halfH, halfH);
                }
                if (exitedY)
                {
                    pos.y = pos.y < 0 ? halfH + wrapBuffer * 0.5f : -halfH - wrapBuffer * 0.5f;
                    pos.x = Random.Range(-halfW, halfW);
                }
            }

            obj.rt.anchoredPosition = pos;
        }

        void OnDestroy()
        {
            LeanTween.cancel(gameObject);
            foreach (var rt in spawnedRoots)
            {
                if (rt != null)
                    LeanTween.cancel(rt.gameObject);
            }

            if (shootingStarRoutine != null)
            {
                StopCoroutine(shootingStarRoutine);
                shootingStarRoutine = null;
            }

            if (backdropContainer != null)
            {
                LeanTween.cancel(backdropContainer.gameObject);
                foreach (Transform child in backdropContainer)
                    LeanTween.cancel(child.gameObject);
            }

            if (aviatorWebSocketClient != null)
            {
                aviatorWebSocketClient.OddsReceived -= OddsReceived;
                aviatorWebSocketClient.GameStateReceived -= HandleGameStateReceived;
            }
        }
    }
}
