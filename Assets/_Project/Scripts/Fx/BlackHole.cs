using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Slingtone
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("UI/Effects/Black Hole")]
    public class BlackHole : MonoBehaviour
    {
        public float duration = 45f;
        // public bool playOnStart = true;
        [SerializeField]
        TextMeshProUGUI textMeshProBlackHole;
        [SerializeField]
        TextMeshProUGUI textMeshProBlackHoleDesc;

        public bool loop = false;
        public bool useUnscaledTime = true;
        public float introTime = 2.5f;
        public float collapseTime = 3.5f;
        public float tailTime = 4f;

        public Vector2 startPoint = new Vector2(0.88f, 0.86f);
        public Vector2 endPoint = new Vector2(0.12f, 0.14f);
        [Range(0f, 1f)] public float wobble = 0.5f;

        [Range(0.3f, 2.5f)] public float holeSize = 1f;

        [Range(0.2f, 3f)] public float intensity = 1f;

        [Range(0f, 1f)] public float flashIntensity = 1f;
        [Range(0f, 2f)] public float shakeStrength = 1f;

        [Range(0f, 2f)] public float gravityStrength = 1f;
        [Range(0.5f, 1f)] public float discTilt = 0.9f;


        public bool showBackdrop = true;
        [Range(0f, 1f)] public float backdropOpacity = 1f;

        public bool clipToPanel = true;

        public bool renderBehindChildren = true;
        [Range(500, 9000)] public int maxParticles = 6000;

        public Material additiveMaterial;


        public UnityEvent onFinished;

        public bool IsPlaying { get { return playing; } }
        public float Progress { get { return Mathf.Clamp01(time / Mathf.Max(1f, duration)); } }
        AviatorWebSocketClient _aviatorWebSocketClient;

        [ContextMenu("Play")]
        public void Play()
        {
            rt = (RectTransform)transform;
            EnsureBuilt();
            container.gameObject.SetActive(true);
            ResetState();
            playing = true;
        }

        // public void Restart() { Play(); }

        public void Stop()
        {
            playing = false;
            ClearLayers();
        }

        void Start()
        {
            _aviatorWebSocketClient = MonoSingleton<AviatorWebSocketClient>.instance;
            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.BlackHoleReceived += BlackHoleReceived;
                _aviatorWebSocketClient.GameStateReceived += HandleGameStateReceived;
            }
        }
        private void HandleGameStateReceived(GameStatusEnum gamestatus)
        {
            textMeshProBlackHole.gameObject.SetActive(false);
            textMeshProBlackHoleDesc.gameObject.SetActive(false);
            Stop();
        }
        void BlackHoleReceived(string status, float game_speed, float duration)
        {
            if (status == "start")
            {
                this.duration = duration - 4;
                textMeshProBlackHole.gameObject.SetActive(true);
                textMeshProBlackHoleDesc.gameObject.SetActive(true);
                Play();
            }
            else
            {
                textMeshProBlackHole.gameObject.SetActive(false);
                textMeshProBlackHoleDesc.gameObject.SetActive(false);
                Stop();
            }
        }

        const byte F_STAR = 1, F_TWINKLE = 2, F_CRACKLE = 4, F_FOLLOW = 8;

        const float CW = 1f / 3f, CH = 0.5f;
        static Rect Cell(int cx, int cy)
        {
            const float e = 0.003f;
            return new Rect(cx * CW + e, cy * CH + e, CW - 2f * e, CH - 2f * e);
        }
        static readonly Rect UV_SOFT = Cell(0, 0);     // soft round glow
        static readonly Rect UV_RING = Cell(1, 0);     // thin glowing ring
        static readonly Rect UV_BEAM = Cell(2, 0);     // uniform glow line (lightning)
        static readonly Rect UV_DISC = Cell(0, 1);     // hard disc with soft rim (event horizon)
        static readonly Rect UV_SPIRAL = Cell(1, 1);   // rotating spiral waves
        static readonly Rect UV_COMET = Cell(2, 1);    // streak with bright head, fading tail
        static readonly Rect UV_SOLID = new Rect(CW * 0.5f - 0.01f, CH + CH * 0.5f - 0.01f, 0.02f, 0.02f);

        static readonly Color[] Palette =
        {
            new Color(1.00f, 0.80f, 0.25f),   // gold
            new Color(1.00f, 0.22f, 0.60f),   // hot pink
            new Color(0.25f, 0.92f, 1.00f),   // cyan
            new Color(0.60f, 1.00f, 0.30f),   // lime
            new Color(0.68f, 0.32f, 1.00f),   // violet
            new Color(1.00f, 0.42f, 0.15f),   // orange
            new Color(0.28f, 0.52f, 1.00f),   // electric blue
            new Color(1.00f, 1.00f, 1.00f),   // white
            new Color(1.00f, 0.25f, 1.00f),   // magenta
            new Color(0.10f, 1.00f, 0.65f),   // teal
        };

        static readonly Vector2[] NebPos = { new Vector2(0.2f, 0.8f), new Vector2(0.75f, 0.7f), new Vector2(0.5f, 0.45f), new Vector2(0.15f, 0.2f), new Vector2(0.85f, 0.15f) };
        static readonly Color[] NebCol =
        {
            new Color(0.15f, 0.10f, 0.60f), new Color(0.45f, 0.10f, 0.55f), new Color(0.05f, 0.25f, 0.65f),
            new Color(0.55f, 0.10f, 0.35f), new Color(0.10f, 0.35f, 0.70f)
        };
        static readonly float[] NebSize = { 0.55f, 0.6f, 0.7f, 0.5f, 0.55f };

        enum PType : byte { Disc, Spark, Glitter, Flash, Ring }

        struct Particle
        {
            public PType type;
            public byte flags;
            public Vector2 pos, vel;
            public float a, b;            // Disc: a = normalised radius, b = angle
            public float life, maxLife;
            public float size, size1;
            public Color c0, c1;
            public float alpha;
            public float drag, grav;      // grav in px/s^2
            public float trail, acc;
            public float seed;
        }

        struct Star
        {
            public Vector2 n;
            public float size, speed, phase;
            public Color color;
            public bool big;
        }

        class Bolt
        {
            public Vector2[] pts;
            public float life, maxLife, width;
            public Color color;
        }

        RectTransform rt, container;
        BlackHoleLayer back, glow, front, top;
        Texture2D atlas;
        Material ownedAdditive;

        Particle[] ps;
        int pCount;
        readonly List<Bolt> bolts = new List<Bolt>();
        Star[] stars;
        readonly float[] spiralRot = new float[3];

        bool playing, holeAlive, finaleDone, pendingBirth;
        float time, afterTime;
        Rect rect;
        float unit, sc;

        Vector2 holePos;
        float hs, holeR, discR, pull, soft2, infall, collapseU, violence;
        const float DiscSpin = 1.3f;
        Color hueColor, hueColor2;

        float hue, armPhase;
        float discAcc, fwTimer, boltTimer, waveTimer, debrisAcc;
        float flashLevel, strobe, strobeCooldown, shake, pulse;
        Color flashColor = Color.white, strobeColor = Color.white;
        float finaleTimer;
        int finaleLeft;

        // void OnEnable() { if (playOnStart) Play(); }
        void OnDisable() { Stop(); }

        void OnDestroy()
        {
            if (container != null) Destroy(container.gameObject);
            if (atlas != null) Destroy(atlas);
            if (ownedAdditive != null) Destroy(ownedAdditive);

            if (_aviatorWebSocketClient != null)
            {
                _aviatorWebSocketClient.BlackHoleReceived -= BlackHoleReceived;
                _aviatorWebSocketClient.GameStateReceived -= HandleGameStateReceived;
            }

        }

        void OnValidate()
        {
            duration = Mathf.Max(1f, duration);
            introTime = Mathf.Max(0.05f, introTime);
            collapseTime = Mathf.Clamp(collapseTime, 0.2f, duration * 0.5f);
            tailTime = Mathf.Max(0.5f, tailTime);
        }

        void FixedUpdate()
        {
            if (!playing) return;

            float dt = Mathf.Min(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime, 0.05f);
            Vector2 size = rt.rect.size;
            if (size.x < 4f || size.y < 4f) return;

            rect = new Rect(-size.x * 0.5f, -size.y * 0.5f, size.x, size.y);
            unit = Mathf.Min(size.x, size.y);
            sc = unit / 600f;
            time += dt;

            UpdateTimeline(dt);

            back.Begin(); glow.Begin(); front.Begin(); top.Begin();
            back.clipEnabled = glow.clipEnabled = front.clipEnabled = top.clipEnabled = clipToPanel;
            back.clipBounds = glow.clipBounds = front.clipBounds = top.clipBounds = rect;

            if (pendingBirth) { pendingBirth = false; Birth(); }

            UpdateEvents(dt);
            UpdateParticlesAndDraw(dt);

            DrawBackdrop();
            DrawStars();
            DrawSpirals(dt);
            DrawHoleGlow();
            DrawBolts(dt);
            DrawHoleBody();
            DrawStrobe();

            back.Commit(); glow.Commit(); front.Commit(); top.Commit();

            flashLevel = Mathf.MoveTowards(flashLevel, 0f, dt * 2.2f);
            strobe = Mathf.MoveTowards(strobe, 0f, dt * 9f);
            strobeCooldown = Mathf.Max(0f, strobeCooldown - dt);
            shake = Mathf.MoveTowards(shake, 0f, dt * 3f);
            pulse = Mathf.MoveTowards(pulse, 0f, dt * 2f);

            if (finaleDone)
            {
                afterTime += dt;
                if ((afterTime > tailTime && pCount == 0 && bolts.Count == 0 && finaleLeft <= 0) || afterTime > tailTime + 6f)
                    Finish();
            }
        }

        void EnsureBuilt()
        {
            if (container != null) return;

            atlas = BuildAtlas();

            Material addMat = additiveMaterial;
            if (addMat == null)
            {
                string[] names = { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive" };
                for (int i = 0; i < names.Length && addMat == null; i++)
                {
                    Shader sh = Shader.Find(names[i]);
                    if (sh != null && sh.isSupported)
                    {
                        ownedAdditive = new Material(sh);
                        ownedAdditive.hideFlags = HideFlags.HideAndDontSave;
                        addMat = ownedAdditive;
                    }
                }
            }

            GameObject go = new GameObject("BlackHole FX", typeof(RectTransform));
            go.layer = gameObject.layer;
            container = (RectTransform)go.transform;
            container.SetParent(transform, false);
            Stretch(container);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            if (renderBehindChildren) container.SetAsFirstSibling(); else container.SetAsLastSibling();

            back = MakeLayer("Back", null);       // backdrop + nebula        (alpha)
            glow = MakeLayer("Glow", addMat);     // particles, glow, sparks  (additive)
            front = MakeLayer("Front", null);     // black event horizon      (alpha)
            top = MakeLayer("Top", addMat);       // photon ring + strobe     (additive)
        }

        BlackHoleLayer MakeLayer(string layerName, Material mat)
        {
            GameObject go = new GameObject(layerName, typeof(RectTransform));
            go.layer = gameObject.layer;
            RectTransform r = (RectTransform)go.transform;
            r.SetParent(container, false);
            Stretch(r);
            BlackHoleLayer l = go.AddComponent<BlackHoleLayer>();
            l.raycastTarget = false;
            l.Setup(atlas, mat);
            return l;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.localScale = Vector3.one;
        }

        void ResetState()
        {
            if (ps == null || ps.Length != maxParticles) ps = new Particle[maxParticles];
            pCount = 0;
            bolts.Clear();
            time = 0f; afterTime = 0f;
            holeAlive = true; finaleDone = false; pendingBirth = true;
            discAcc = 0f; debrisAcc = 0f;
            fwTimer = 1.2f; boltTimer = 1.5f; waveTimer = 1.0f;
            flashLevel = 0f; strobe = 0f; strobeCooldown = 0f; shake = 0f; pulse = 0f;
            finaleLeft = 0; finaleTimer = 0f;
            hue = Random.value;
            armPhase = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < spiralRot.Length; i++) spiralRot[i] = Random.value * Mathf.PI * 2f;

            stars = new Star[220];
            for (int i = 0; i < stars.Length; i++)
            {
                Star s = new Star();
                s.n = new Vector2(Random.value, Random.value);
                s.big = Random.value < 0.1f;
                s.size = s.big ? Random.Range(2.5f, 4f) : Random.Range(1.0f, 2.4f);
                s.speed = Random.Range(1.5f, 5f);
                s.phase = Random.value * 6.283f;
                Color c = Color.Lerp(Color.white, Palette[Random.Range(0, Palette.Length)], Random.Range(0.1f, 0.55f));
                s.color = c;
                stars[i] = s;
            }
            ClearLayers();
        }

        void ClearLayers()
        {
            if (back != null) { back.Begin(); back.Commit(); }
            if (glow != null) { glow.Begin(); glow.Commit(); }
            if (front != null) { front.Begin(); front.Commit(); }
            if (top != null) { top.Begin(); top.Commit(); }
        }

        void Finish()
        {
            textMeshProBlackHole.gameObject.SetActive(false);
            textMeshProBlackHoleDesc.gameObject.SetActive(false);
            playing = false;
            ClearLayers();
            if (onFinished != null) onFinished.Invoke();
            if (loop && isActiveAndEnabled) Play();
        }

        void UpdateTimeline(float dt)
        {
            float T = Mathf.Max(1f, duration);
            float t01 = Mathf.Clamp01(time / T);
            bool wasAlive = holeAlive;
            holeAlive = time < T;

            float cTime = Mathf.Min(collapseTime, T * 0.5f);
            collapseU = Mathf.Clamp01((time - (T - cTime)) / cTime);
            float intro = Mathf.Clamp01(time / Mathf.Max(0.05f, introTime));

            if (holeAlive)
            {
                float grow = EaseOutBack(intro);
                float collapse = (1f + 0.3f * Mathf.Sin(Mathf.PI * collapseU)) * (1f - collapseU * collapseU * collapseU);
                hs = Mathf.Max(0f, grow * collapse * (1f + 0.04f * Mathf.Sin(time * 3.1f) + pulse * 0.15f));
            }
            else hs = 0f;

            float pathT = Mathf.Lerp(t01, Sstep(0f, 1f, t01), 0.35f);
            Vector2 a = ToLocal(startPoint), b = ToLocal(endPoint);
            Vector2 pos = Vector2.Lerp(a, b, pathT);
            Vector2 dir = (b - a);
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.left;
            Vector2 nrm = new Vector2(-dir.y, dir.x);
            pos += nrm * ((Mathf.Sin(time * 0.8f) * 0.045f + Mathf.Sin(time * 2.3f + 1f) * 0.012f) * unit * wobble);
            pos += Random.insideUnitCircle * (shake * 0.012f * unit * shakeStrength);
            holePos = pos;

            holeR = 0.05f * unit * holeSize * hs;
            discR = 0.42f * unit * holeSize * hs;
            float k = unit * unit * unit * 0.06f * gravityStrength;
            pull = k * hs;
            soft2 = 0.0036f * unit * unit;
            infall = 1f + 0.8f * collapseU;
            violence = 0.7f + 1.2f * t01 + 1.5f * collapseU;

            hue = Mathf.Repeat(hue + dt * 0.08f, 1f);
            hueColor = Color.HSVToRGB(hue, 0.8f, 1f);
            hueColor2 = Color.HSVToRGB(Mathf.Repeat(hue + 0.5f, 1f), 0.6f, 1f);

            if (wasAlive && !holeAlive && !finaleDone) Finale();
        }

        Vector2 ToLocal(Vector2 n)
        {
            return new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, n.x), Mathf.Lerp(rect.yMin, rect.yMax, n.y));
        }

        void UpdateEvents(float dt)
        {
            if (holeAlive && hs > 0.03f)
            {
                float rate = 650f * intensity * Mathf.Clamp01(hs) * (1f + 0.5f * collapseU);
                discAcc += rate * dt;
                armPhase += dt * 0.5f;
                int n = (int)discAcc;
                discAcc -= n;
                for (int i = 0; i < n; i++) SpawnDisc();

                debrisAcc += 22f * intensity * violence * dt;
                int nd = (int)debrisAcc;
                debrisAcc -= nd;
                for (int i = 0; i < nd; i++) SpawnDebris();

                waveTimer -= dt;
                if (waveTimer <= 0f)
                {
                    waveTimer = Random.Range(0.8f, 1.6f) / violence;
                    SpawnRing(holePos, holeR * 1.3f, Random.Range(0.5f, 0.95f) * unit, hueColor, 0.45f, Random.Range(1.6f, 2.4f), true);
                }
            }

            if (holeAlive)
            {
                fwTimer -= dt;
                if (fwTimer <= 0f)
                {
                    fwTimer = Random.Range(0.35f, 1.1f) / (violence * Mathf.Sqrt(intensity));
                    LaunchRandomFirework();
                    if (Random.value < 0.25f * violence) LaunchRandomFirework();
                }

                boltTimer -= dt;
                if (boltTimer <= 0f)
                {
                    boltTimer = Random.Range(0.7f, 2.0f) / violence;
                    SpawnRandomBolt();
                }
            }
            else if (finaleDone && finaleLeft > 0)
            {
                finaleTimer -= dt;
                if (finaleTimer <= 0f)
                {
                    finaleTimer = 0.09f;
                    finaleLeft--;
                    Vector2 c = ClampToRect(holePos + Random.insideUnitCircle * (0.45f * unit));
                    SpawnFirework(c, Random.Range(0, 6), Random.Range(0.8f, 1.5f));
                }
            }
        }

        void Birth()
        {
            SpawnFlash(holePos, 0.1f * unit, 1.2f * unit, Color.white, 0.9f, 0.7f, true);
            SpawnRing(holePos, 0.02f * unit, 0.7f * unit, Palette[2], 0.7f, 1.8f, false);
            SpawnRing(holePos, 0.02f * unit, 1.0f * unit, Palette[4], 0.5f, 2.4f, false);
            for (int i = 0; i < 3; i++)
            {
                Vector2 d = Random.insideUnitCircle.normalized;
                SpawnBolt(holePos, holePos + d * (0.6f * unit), true);
            }
            TriggerFlash(Color.white, 1f, true);
            shake = 1f;
        }

        void Finale()
        {
            finaleDone = true;
            afterTime = 0f;
            finaleLeft = 16;
            finaleTimer = 0f;

            for (int i = 0; i < pCount; i++)
            {
                if (ps[i].type != PType.Disc) continue;
                Vector2 d = ps[i].pos - holePos;
                float m = d.magnitude;
                Vector2 dir = m > 0.001f ? d / m : Random.insideUnitCircle.normalized;
                Vector2 tan = new Vector2(-dir.y, dir.x);
                ps[i].type = PType.Spark;
                ps[i].vel = dir * (Random.Range(0.25f, 0.95f) * unit) + tan * (0.2f * unit);
                float l = Random.Range(1.0f, 2.0f);
                ps[i].life = l; ps[i].maxLife = l;
                ps[i].c1 = Color.Lerp(ps[i].c0, new Color(0.9f, 0.2f, 0.05f), 0.65f);
                ps[i].alpha = 0.9f;
                ps[i].drag = 1.2f;
                ps[i].grav = 0f;
                ps[i].flags = F_TWINKLE;
                ps[i].size = Mathf.Max(ps[i].size, 4f * sc);
            }

            SpawnFlash(holePos, 0.4f * unit, 2.6f * unit, Color.white, 1f, 0.9f, true);
            SpawnFlash(holePos, 0.2f * unit, 1.4f * unit, Palette[Random.Range(0, Palette.Length)], 1f, 0.6f, false);
            for (int i = 0; i < 4; i++)
                SpawnRing(holePos, 0.02f * unit, (0.6f + 0.35f * i) * unit, Palette[Random.Range(0, Palette.Length)], 0.8f, 1.6f + 0.3f * i, false);
            for (int i = 0; i < 6; i++)
                SpawnBolt(holePos, holePos + Random.insideUnitCircle.normalized * (Random.Range(0.4f, 0.9f) * unit), true);

            flashLevel = 1f * Mathf.Max(0.3f, flashIntensity);
            flashColor = Color.white;
            if (flashIntensity > 0f) { strobe = 1f; strobeColor = Color.white; strobeCooldown = 0.35f; }
            shake = 2.5f;
        }

        void TriggerFlash(Color c, float amount, bool allowStrobe)
        {
            flashLevel = Mathf.Max(flashLevel, amount * flashIntensity);
            flashColor = c;
            if ((allowStrobe || amount > 0.5f) && strobeCooldown <= 0f && Random.value < 0.6f && flashIntensity > 0f)
            {
                strobe = 1f;
                strobeColor = Color.Lerp(c, Color.white, 0.5f);
                strobeCooldown = 0.35f;   // max ~3 full-panel flashes / second
            }
        }

        void LaunchRandomFirework()
        {
            Vector2 c;
            if (Random.value < 0.35f) c = holePos + Random.insideUnitCircle * (0.22f * unit);
            else c = new Vector2(Random.Range(rect.xMin * 0.9f, rect.xMax * 0.9f), Random.Range(rect.yMin * 0.9f, rect.yMax * 0.9f));
            SpawnFirework(ClampToRect(c), Random.Range(0, 6), Random.Range(0.6f, 1.2f));
        }

        Vector2 ClampToRect(Vector2 p)
        {
            p.x = Mathf.Clamp(p.x, rect.xMin * 0.95f, rect.xMax * 0.95f);
            p.y = Mathf.Clamp(p.y, rect.yMin * 0.95f, rect.yMax * 0.95f);
            return p;
        }

        void SpawnRandomBolt()
        {
            Vector2 a, b;
            if (holeAlive && Random.value < 0.6f)
            {
                Vector2 d = Random.insideUnitCircle.normalized;
                a = holePos + d * (holeR * 1.2f);
                b = holePos + d * (Random.Range(0.35f, 0.9f) * unit);
            }
            else
            {
                a = new Vector2(Random.Range(rect.xMin, rect.xMax), Random.Range(rect.yMin, rect.yMax));
                b = a + Random.insideUnitCircle.normalized * (Random.Range(0.25f, 0.6f) * unit);
            }
            SpawnBolt(a, b, true);
            TriggerFlash(Palette[Random.Range(0, Palette.Length)], 0.55f, false);
            shake = Mathf.Min(shake + 0.3f, 2f);
        }

        void Add(Particle p)
        {
            if (pCount < ps.Length) ps[pCount++] = p;
        }

        void SpawnDisc()
        {
            int arm = Random.Range(0, 3);
            float ang = armPhase + arm * (Mathf.PI * 2f / 3f) + Random.Range(-0.18f, 0.18f);
            Color c = Color.HSVToRGB(Mathf.Repeat(hue + arm * 0.17f + Random.Range(-0.03f, 0.03f), 1f), Random.Range(0.55f, 0.95f), 1f);

            Particle p = new Particle();
            p.type = PType.Disc;
            p.a = Random.Range(0.85f, 1f);
            p.b = ang;
            p.life = 8f; p.maxLife = 8f;
            p.size = Random.Range(5f, 12f) * sc;
            p.c0 = c;
            p.alpha = Random.Range(0.3f, 0.75f);
            p.seed = Random.value;
            float rad = p.a * discR;
            p.pos = holePos + new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad * discTilt);
            Add(p);
        }

        void SpawnDebris()
        {
            Vector2 p = new Vector2(Random.Range(rect.xMin, rect.xMax), Random.Range(rect.yMin, rect.yMax));
            for (int tries = 0; tries < 3 && (p - holePos).sqrMagnitude < 0.09f * unit * unit; tries++)
                p = new Vector2(Random.Range(rect.xMin, rect.xMax), Random.Range(rect.yMin, rect.yMax));

            Vector2 to = holePos - p;
            float dist = Mathf.Max(1f, to.magnitude);
            Vector2 dir = to / dist;
            Vector2 tan = new Vector2(-dir.y, dir.x);
            if (Random.value < 0.5f) tan = -tan;

            Color c = Random.value < 0.6f
                ? Color.Lerp(Color.white, Palette[Random.Range(0, Palette.Length)], 0.5f)
                : Palette[Random.Range(0, Palette.Length)];

            Particle q = new Particle();
            q.type = PType.Spark;
            q.flags = F_TWINKLE;
            q.pos = p;
            q.vel = dir * (Random.Range(0.02f, 0.1f) * unit) + tan * (Random.Range(0.15f, 0.35f) * unit);
            q.life = 6f; q.maxLife = 6f;
            q.size = Random.Range(2.5f, 5.5f) * sc;
            q.c0 = c; q.c1 = c;
            q.alpha = 0.85f;
            q.drag = 0f; q.grav = 0f;
            q.seed = Random.value;
            Add(q);
        }

        void SpawnGlitter(Vector2 pos, Color c, float sizeMul, float life)
        {
            Particle p = new Particle();
            p.type = PType.Glitter;
            p.pos = pos + Random.insideUnitCircle * (2f * sc);
            p.vel = Random.insideUnitCircle * (0.06f * unit);
            float l = life * Random.Range(0.6f, 1.2f);
            p.life = l; p.maxLife = l;
            p.size = Random.Range(2f, 4.5f) * sc * sizeMul;
            p.c0 = Color.Lerp(c, Color.white, 0.4f);
            p.c1 = Color.Lerp(c, new Color(0.9f, 0.2f, 0.05f), 0.7f);
            p.alpha = 0.9f;
            p.drag = 2f;
            p.grav = 0.05f * unit;
            p.seed = Random.value;
            Add(p);
        }

        void SpawnCrackle(Vector2 pos)
        {
            for (int i = 0; i < 4; i++) SpawnGlitter(pos, Palette[Random.Range(0, 2) == 0 ? 0 : 7], 1.3f, 0.5f);
        }

        void SpawnFlash(Vector2 pos, float size0, float size1, Color c, float alpha, float life, bool star)
        {
            Particle p = new Particle();
            p.type = PType.Flash;
            p.flags = star ? F_STAR : (byte)0;
            p.pos = pos;
            p.life = life; p.maxLife = life;
            p.size = size0; p.size1 = size1;
            p.c0 = c; p.c1 = c;
            p.alpha = alpha * flashIntensity;
            p.seed = Random.value;
            Add(p);
        }

        void SpawnRing(Vector2 pos, float r0, float r1, Color c, float alpha, float life, bool follow)
        {
            Particle p = new Particle();
            p.type = PType.Ring;
            p.flags = follow ? F_FOLLOW : (byte)0;
            p.pos = pos;
            p.life = life; p.maxLife = life;
            p.size = r0; p.size1 = r1;
            p.c0 = c; p.c1 = c;
            p.alpha = alpha;
            Add(p);
        }

        void SpawnFirework(Vector2 c, int style, float scale)
        {
            Color ca = Palette[Random.Range(0, Palette.Length)];
            Color cb = Random.value < 0.4f ? ca : Palette[Random.Range(0, Palette.Length)];
            float baseSpeed = Random.Range(0.45f, 0.85f) * unit * scale;
            int n = Mathf.Min(220, Mathf.Max(8, Mathf.RoundToInt(Random.Range(60, 120) * intensity * Mathf.Sqrt(scale))));
            float drag = Random.Range(1.4f, 2.1f);
            float life = Random.Range(0.9f, 1.5f);
            Color ember = new Color(0.9f, 0.2f, 0.05f);

            for (int i = 0; i < n; i++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                float spd = baseSpeed;
                Color col = ca;
                float lf = life, dr = drag, gr = 0.10f * unit, trail = 0f;
                byte fl = F_TWINKLE;

                switch (style)
                {
                    case 0:   // sphere
                        spd = baseSpeed * Mathf.Lerp(0.15f, 1f, Mathf.Sqrt(Random.value));
                        col = Random.value < 0.5f ? ca : cb;
                        break;
                    case 1:   // ring
                        ang = i * Mathf.PI * 2f / n;
                        spd = baseSpeed * Random.Range(0.97f, 1.03f);
                        lf *= 1.1f;
                        break;
                    case 2:   // golden willow
                        spd = baseSpeed * Random.Range(0.35f, 0.75f);
                        col = Color.Lerp(ca, new Color(1f, 0.8f, 0.3f), 0.6f);
                        dr = 1.1f; lf *= 1.9f; gr = 0.32f * unit; trail = 10f;
                        break;
                    case 3:   // spiral galaxy
                        {
                            float k = i / (float)n;
                            ang = k * Mathf.PI * 2f * 3f;
                            spd = baseSpeed * Mathf.Lerp(0.15f, 1f, k);
                            col = Color.Lerp(ca, cb, k);
                            break;
                        }
                    case 4:   // double ring
                        {
                            bool inner = (i & 1) == 0;
                            ang = (i / 2) * (Mathf.PI * 4f / n);
                            spd = baseSpeed * (inner ? 1f : 0.55f);
                            col = inner ? ca : cb;
                            break;
                        }
                    default:  // crackle flower
                        spd = baseSpeed * Mathf.Lerp(0.2f, 1f, Random.value);
                        fl |= F_CRACKLE;
                        lf *= 1.1f;
                        break;
                }

                Particle p = new Particle();
                p.type = PType.Spark;
                p.flags = fl;
                p.pos = c;
                p.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd;
                float l = lf * Random.Range(0.85f, 1.15f);
                p.life = l; p.maxLife = l;
                p.size = Random.Range(4f, 8f) * sc;
                p.c0 = col;
                p.c1 = Color.Lerp(col, ember, 0.65f);
                p.alpha = 0.95f;
                p.drag = dr;
                p.grav = gr;
                p.trail = trail;
                p.seed = Random.value;
                Add(p);
            }

            SpawnFlash(c, 0.10f * unit * scale, 0.55f * unit * scale, Color.Lerp(ca, Color.white, 0.5f), 0.9f, 0.4f, true);
            if (style == 1 || style == 4 || Random.value < 0.2f)
                SpawnRing(c, 0.02f * unit, baseSpeed / drag * 0.85f, ca, 0.55f, 0.7f, false);
            TriggerFlash(ca, 0.45f * scale + 0.2f, false);
            shake = Mathf.Min(shake + 0.15f * scale, 2f);
        }

        void SpawnBolt(Vector2 a, Vector2 b, bool allowBranch)
        {
            if (bolts.Count >= 12) return;
            Vector2 dv = b - a;
            float len = dv.magnitude;
            if (len < 1f) return;

            const int N = 14;
            Bolt bo = new Bolt();
            bo.pts = new Vector2[N];
            Vector2 nrm = new Vector2(-dv.y, dv.x) / len;
            float off = 0f, maxOff = 0.07f * unit;
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                off = Mathf.Clamp(off + Random.Range(-1f, 1f) * 0.03f * unit, -maxOff, maxOff);
                bo.pts[i] = Vector2.Lerp(a, b, t) + nrm * (off * Mathf.Sin(t * Mathf.PI));
            }
            bo.maxLife = bo.life = Random.Range(0.12f, 0.28f);
            bo.width = Random.Range(1.5f, 3.2f) * sc;
            bo.color = Color.Lerp(Palette[Random.Range(0, Palette.Length)], Color.white, 0.35f);
            bolts.Add(bo);

            if (allowBranch)
            {
                int nb = Random.Range(0, 3);
                for (int k = 0; k < nb; k++)
                {
                    Vector2 s = bo.pts[Random.Range(3, N - 3)];
                    Vector2 e = s + Random.insideUnitCircle.normalized * (len * Random.Range(0.2f, 0.45f));
                    SpawnBolt(s, e, false);
                }
            }
        }

        void UpdateParticlesAndDraw(float dt)
        {
            for (int i = 0; i < pCount;)
            {
                Particle p = ps[i];
                p.life -= dt;
                bool dead = p.life <= 0f;
                if (!dead) dead = Step(ref p, dt);

                if (dead)
                {
                    if (p.life <= 0f && (p.flags & F_CRACKLE) != 0 && p.type == PType.Spark) SpawnCrackle(p.pos);
                    ps[i] = ps[--pCount];
                    continue;
                }

                ps[i] = p;
                switch (p.type)
                {
                    case PType.Disc: DrawDisc(ref p); break;
                    case PType.Spark: DrawSpark(ref p); break;
                    case PType.Glitter: DrawGlitter(ref p); break;
                    case PType.Flash: DrawFlash(ref p); break;
                    case PType.Ring: DrawRing(ref p); break;
                }
                i++;
            }
        }

        bool Step(ref Particle p, float dt)
        {
            switch (p.type)
            {
                case PType.Disc:
                    {
                        if (!holeAlive) return true;
                        float rn = p.a;
                        rn -= 0.28f * infall * dt / Mathf.Sqrt(rn);
                        if (rn < 0.125f) return true;
                        float w = Mathf.Min(DiscSpin * (1f + 1.2f * collapseU) * Mathf.Pow(rn, -1.5f), 16f);
                        p.b += w * dt;
                        p.a = rn;
                        float rad = rn * discR;
                        float cs = Mathf.Cos(p.b), sn = Mathf.Sin(p.b);
                        p.pos = holePos + new Vector2(cs * rad, sn * rad * discTilt);
                        float vt = w * rad;
                        float vr = 0.28f * infall / Mathf.Sqrt(rn) * discR;
                        p.vel = new Vector2(-sn * vt - cs * vr, (cs * vt - sn * vr) * discTilt);
                        return false;
                    }

                case PType.Spark:
                case PType.Glitter:
                    {
                        if (holeAlive && p.type == PType.Spark)
                        {
                            Vector2 d = holePos - p.pos;
                            float d2 = d.sqrMagnitude;
                            float dist = Mathf.Sqrt(d2);
                            if (dist < holeR) return true;                       // swallowed
                            if (dist > 0.0001f)
                            {
                                float acc = pull / (d2 + soft2);
                                p.vel += d * (acc * dt / dist);
                            }
                        }
                        p.vel.y -= p.grav * dt;
                        p.vel /= (1f + p.drag * dt);
                        p.pos += p.vel * dt;

                        if (p.trail > 0f)
                        {
                            p.acc += p.trail * dt;
                            while (p.acc >= 1f)
                            {
                                p.acc -= 1f;
                                SpawnGlitter(p.pos, p.c0, 0.8f, 0.5f);
                            }
                        }
                        return false;
                    }

                case PType.Ring:
                    if ((p.flags & F_FOLLOW) != 0) p.pos = holePos;
                    return false;

                default:
                    return false;
            }
        }

        void DrawDisc(ref Particle p)
        {
            float age = p.maxLife - p.life;
            float rn = p.a;
            float fadeIn = Mathf.Clamp01(age * 3f);
            float fadeOut = Sstep(0.125f, 0.225f, rn);
            float heat = Sstep(0.55f, 0.10f, rn);
            Color col = Color.Lerp(p.c0, Color.white, heat * 0.85f);
            col.a = Mathf.Clamp01(p.alpha * fadeIn * fadeOut * (0.6f + 0.6f * heat));

            float speed = p.vel.magnitude;
            float hh = p.size * 0.7f;
            float hw = Mathf.Min(hh + speed * 0.045f, hh * 9f);
            Vector2 dir = speed > 1f ? p.vel / speed : Vector2.right;
            glow.AddQuad(p.pos - dir * hw, hw, hh, Mathf.Atan2(dir.y, dir.x), col, UV_COMET);
        }

        void DrawSpark(ref Particle p)
        {
            float age01 = 1f - p.life / p.maxLife;
            float fade = Mathf.Pow(Mathf.Max(0f, 1f - age01), 1.25f);
            if ((p.flags & F_TWINKLE) != 0 && age01 > 0.45f)
                fade *= 0.5f + 0.5f * Mathf.Sin(p.life * 55f + p.seed * 40f);

            Color col = Color.Lerp(Color.white, p.c0, Sstep(0f, 0.25f, age01));
            col = Color.Lerp(col, p.c1, age01 * age01);
            col.a = Mathf.Clamp01(p.alpha * fade);

            float speed = p.vel.magnitude;
            float hh = p.size * 0.55f;
            float hw = hh + speed * 0.05f;
            Vector2 dir = speed > 1f ? p.vel / speed : Vector2.right;
            glow.AddQuad(p.pos - dir * hw, hw, hh, Mathf.Atan2(dir.y, dir.x), col, UV_COMET);

            Color g = col; g.a *= 0.45f;
            glow.AddQuad(p.pos, hh * 2.2f, hh * 2.2f, 0f, g, UV_SOFT);
        }

        void DrawGlitter(ref Particle p)
        {
            float age01 = 1f - p.life / p.maxLife;
            float fade = (1f - age01) * (0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(p.life * 70f + p.seed * 40f)));
            Color col = Color.Lerp(p.c0, p.c1, age01);
            col.a = Mathf.Clamp01(p.alpha * fade);
            float s = p.size * (1f - 0.5f * age01);
            glow.AddQuad(p.pos, s, s, 0f, col, UV_SOFT);
        }

        void DrawFlash(ref Particle p)
        {
            float age01 = 1f - p.life / p.maxLife;
            float e = 1f - (1f - age01) * (1f - age01);
            float size = Mathf.Lerp(p.size, p.size1, e);
            float fade = (1f - age01) * (1f - age01);
            Color col = p.c0;
            col.a = Mathf.Clamp01(p.alpha * fade);
            glow.AddQuad(p.pos, size, size, 0f, col, UV_SOFT);

            if ((p.flags & F_STAR) != 0)
            {
                Color sc2 = Color.Lerp(col, Color.white, 0.5f);
                sc2.a = col.a;
                float len = size * 1.5f;
                float th = Mathf.Max(size * 0.045f, 2f * sc);
                for (int k = 0; k < 4; k++)
                {
                    float rot = p.seed * Mathf.PI * 0.5f + k * Mathf.PI * 0.5f;
                    Vector2 dir = new Vector2(Mathf.Cos(rot), Mathf.Sin(rot));
                    glow.AddQuad(p.pos - dir * len, len, th, rot, sc2, UV_COMET);
                }
            }
        }

        void DrawRing(ref Particle p)
        {
            float age01 = 1f - p.life / p.maxLife;
            float e = 1f - Mathf.Pow(1f - age01, 3f);
            float radius = Mathf.Lerp(p.size, p.size1, e);
            float half = radius / 0.82f;
            Color col = p.c0;
            col.a = Mathf.Clamp01(p.alpha * Mathf.Pow(Mathf.Max(0f, 1f - age01), 1.5f));
            glow.AddQuad(p.pos, half, half, 0f, col, UV_RING);
        }

        void DrawBackdrop()
        {
            if (!showBackdrop || backdropOpacity <= 0f) return;

            back.AddQuad(Vector2.zero, rect.width * 0.5f, rect.height * 0.5f, 0f,
                new Color(0.008f, 0.010f, 0.038f, backdropOpacity), UV_SOLID);

            float big = Mathf.Max(rect.width, rect.height);
            for (int i = 0; i < NebPos.Length; i++)
            {
                Vector2 n = NebPos[i] + new Vector2(Mathf.Sin(time * 0.11f + i * 1.7f), Mathf.Cos(time * 0.09f + i * 2.3f)) * 0.04f;
                Color c = Color.Lerp(NebCol[i], flashColor, flashLevel * 0.4f);
                c.a = Mathf.Clamp01((0.20f + 0.35f * flashLevel) * backdropOpacity);
                float s = NebSize[i] * big;
                back.AddQuad(ToLocal(n), s, s, time * 0.02f * (i + 1), c, UV_SOFT);
            }
        }

        void DrawStars()
        {
            float lensR = 0.16f * unit * holeSize * hs;
            for (int i = 0; i < stars.Length; i++)
            {
                Star s = stars[i];
                Vector2 p = ToLocal(s.n);
                if (holeAlive && hs > 0.02f)
                {
                    Vector2 d = p - holePos;
                    float dist = d.magnitude + 0.001f;
                    float push = 1f + (lensR * lensR) / (dist * dist + 0.02f * unit * unit);
                    float ang = hs * Mathf.Exp(-dist / (0.3f * unit)) * (1.2f + 0.8f * Mathf.Sin(time * 0.7f));
                    p = holePos + Rot(d * push, ang);
                }

                float tw = 0.55f + 0.45f * Mathf.Sin(time * s.speed + s.phase);
                float al = Mathf.Clamp01(tw * 0.85f + flashLevel * 0.5f);
                float sz = s.size * sc;
                Color c = s.color; c.a = al;
                glow.AddQuad(p, sz, sz, 0f, c, UV_SOFT);
                if (s.big)
                {
                    c.a = al * 0.55f;
                    glow.AddQuad(p, sz * 4f, sz * 0.35f, 0f, c, UV_BEAM);
                    glow.AddQuad(p, sz * 4f, sz * 0.35f, Mathf.PI * 0.5f, c, UV_BEAM);
                }
            }
        }

        void DrawSpirals(float dt)
        {
            if (!holeAlive || hs < 0.02f) return;
            for (int k = 0; k < 3; k++)
            {
                spiralRot[k] += (k % 2 == 0 ? 1f : -1f) * (0.35f + 0.25f * k) * dt * (1f + collapseU * 2f);
                float size = (0.62f - 0.17f * k) * unit * holeSize * hs * (1f + 0.04f * Mathf.Sin(time * 2f + k));
                Color c = Color.HSVToRGB(Mathf.Repeat(hue + k * 0.22f, 1f), 0.75f, 1f);
                c.a = Mathf.Clamp01((0.28f - 0.05f * k) * (0.75f + 0.25f * Mathf.Sin(time * 3f + k)) * Mathf.Clamp01(hs));
                glow.AddQuad(holePos, size, size, spiralRot[k], c, UV_SPIRAL);
            }
        }

        void DrawHoleGlow()
        {
            if (!holeAlive || hs < 0.02f) return;
            float breathe = 0.85f + 0.15f * Mathf.Sin(time * 5f);
            glow.AddQuad(holePos, discR * 1.35f, discR * 1.35f, 0f, WithA(hueColor, 0.22f * breathe), UV_SOFT);
            glow.AddQuad(holePos, discR * 0.6f, discR * 0.6f, 0f, WithA(hueColor2, 0.30f), UV_SOFT);
        }

        void DrawBolts(float dt)
        {
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                Bolt b = bolts[i];
                b.life -= dt;
                if (b.life <= 0f) { bolts.RemoveAt(i); continue; }

                float al = Mathf.Clamp01(b.life / b.maxLife) * (Random.value > 0.35f ? 1f : 0.3f);
                Color glowC = b.color; glowC.a = al * 0.35f;
                Color coreC = Color.Lerp(b.color, Color.white, 0.7f); coreC.a = al;
                float w = b.width;

                for (int s = 0; s < b.pts.Length - 1; s++)
                {
                    Vector2 p0 = b.pts[s], p1 = b.pts[s + 1];
                    Vector2 d = p1 - p0;
                    float len = d.magnitude;
                    if (len < 0.01f) continue;
                    Vector2 mid = (p0 + p1) * 0.5f;
                    float rot = Mathf.Atan2(d.y, d.x);
                    glow.AddQuad(mid, len * 0.5f + w, w * 3f, rot, glowC, UV_BEAM);
                    glow.AddQuad(mid, len * 0.5f + w * 0.3f, w * 0.7f, rot, coreC, UV_BEAM);
                }
            }
        }

        void DrawHoleBody()
        {
            if (!holeAlive || hs < 0.01f || holeR < 0.5f) return;
            float breathe = 0.85f + 0.15f * Mathf.Sin(time * 5f);

            front.AddQuad(holePos, holeR * 2.4f, holeR * 2.4f, 0f, new Color(0f, 0f, 0f, 0.75f), UV_SOFT);
            front.AddQuad(holePos, holeR * 1.02f, holeR * 1.02f, 0f, Color.black, UV_DISC);

            float rh = holeR * 1.06f / 0.82f;
            Color rc = Color.Lerp(Color.white, hueColor, 0.3f);
            top.AddQuad(holePos, rh, rh, 0f, WithA(rc, 1f), UV_RING);
            top.AddQuad(holePos, rh * 1.25f, rh * 1.25f, 0f, WithA(hueColor, 0.5f * breathe), UV_RING);
        }

        void DrawStrobe()
        {
            if (strobe <= 0.01f || flashIntensity <= 0f) return;
            Color c = strobeColor;
            c.a = 0.35f * strobe * flashIntensity;
            top.AddQuad(Vector2.zero, rect.width * 0.5f, rect.height * 0.5f, 0f, c, UV_SOLID);
        }

        static Color WithA(Color c, float a) { c.a = a; return c; }

        static Vector2 Rot(Vector2 v, float a)
        {
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static float Sstep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float m = x - 1f;
            return 1f + c3 * m * m * m + c1 * m * m;
        }

        static Texture2D BuildAtlas()
        {
            const int C = 256, W = C * 3, H = C * 2;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;

            Color32[] px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                int cy = y / C;
                float v = ((y % C) + 0.5f) / C * 2f - 1f;
                for (int x = 0; x < W; x++)
                {
                    int cx = x / C;
                    float u = ((x % C) + 0.5f) / C * 2f - 1f;
                    float r2 = u * u + v * v;
                    float r = Mathf.Sqrt(r2);
                    float a = 0f;

                    switch (cy * 3 + cx)
                    {
                        case 0:   // soft glow
                            a = Mathf.Exp(-r2 * 6f) * (1f - Sstep(0.75f, 1f, r));
                            break;
                        case 1:   // ring
                            {
                                float wdt = r < 0.82f ? 0.06f : 0.10f;
                                float d = (r - 0.82f) / wdt;
                                a = Mathf.Exp(-d * d) * (1f - Sstep(0.94f, 1f, r));
                                break;
                            }
                        case 2:   // beam: uniform along x, gaussian across
                            a = Mathf.Exp(-v * v * 10f) * (1f - Sstep(0.85f, 1f, Mathf.Abs(u)));
                            break;
                        case 3:   // hard disc with soft rim
                            a = 1f - Sstep(0.90f, 0.985f, r);
                            break;
                        case 4:   // two-arm spiral waves
                            {
                                float th = Mathf.Atan2(v, u);
                                float wave = 0.5f + 0.5f * Mathf.Cos(40f * r - 2f * th);
                                wave = wave * wave * wave;
                                float env = Sstep(0f, 0.12f, r) * Mathf.Pow(Mathf.Clamp01(1f - r), 1.4f);
                                a = wave * env;
                                break;
                            }
                        case 5:   // comet: bright head at +x, fading tail
                            {
                                float head = Sstep(-1f, 1f, u);
                                a = Mathf.Exp(-v * v * 9f) * Mathf.Pow(head, 1.4f) * (1f - Sstep(0.92f, 1f, Mathf.Abs(u)));
                                break;
                            }
                    }

                    px[y * W + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }

    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public class BlackHoleLayer : MaskableGraphic
    {
        Texture atlas;

        Vector3[] pos = new Vector3[2048];
        Color32[] col = new Color32[2048];
        Vector2[] uv = new Vector2[2048];
        int[] tri = new int[4096];
        int vCount, iCount;
        const int MaxVerts = 64000;

        public bool clipEnabled = true;
        public Rect clipBounds;

        struct CV { public Vector2 p, t; }
        static readonly CV[] bufA = new CV[16];
        static readonly CV[] bufB = new CV[16];

        public void Setup(Texture texture, Material mat)
        {
            atlas = texture;
            if (mat != null) material = mat;
            SetMaterialDirty();
        }

        public override Texture mainTexture
        {
            get { return atlas != null ? atlas : s_WhiteTexture; }
        }

        public void Begin() { vCount = 0; iCount = 0; }
        public void Commit() { SetVerticesDirty(); }

        void Ensure(int addV, int addI)
        {
            if (vCount + addV > pos.Length)
            {
                int n = Mathf.Max(pos.Length * 2, vCount + addV);
                System.Array.Resize(ref pos, n);
                System.Array.Resize(ref col, n);
                System.Array.Resize(ref uv, n);
            }
            if (iCount + addI > tri.Length)
                System.Array.Resize(ref tri, Mathf.Max(tri.Length * 2, iCount + addI));
        }


        public void AddQuad(Vector2 c, float hw, float hh, float rot, Color color, Rect r)
        {
            if (color.a <= 0.003f || hw <= 0.01f || hh <= 0.01f) return;
            if (vCount + 8 > MaxVerts) return;

            float s = Mathf.Sin(rot), co = Mathf.Cos(rot);
            Vector2 ax = new Vector2(co * hw, s * hw);
            Vector2 ay = new Vector2(-s * hh, co * hh);
            Vector2 p0 = c - ax - ay, p1 = c + ax - ay, p2 = c + ax + ay, p3 = c - ax + ay;
            Color32 c32 = color;

            if (clipEnabled)
            {
                float minX = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
                float maxX = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
                float minY = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
                float maxY = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));

                if (maxX < clipBounds.xMin || minX > clipBounds.xMax || maxY < clipBounds.yMin || minY > clipBounds.yMax) return;

                if (minX < clipBounds.xMin || maxX > clipBounds.xMax || minY < clipBounds.yMin || maxY > clipBounds.yMax)
                {
                    ClipAndAdd(p0, p1, p2, p3, r, c32);
                    return;
                }
            }

            Ensure(4, 6);
            int b = vCount;
            pos[b] = p0; uv[b] = new Vector2(r.xMin, r.yMin); col[b] = c32;
            pos[b + 1] = p1; uv[b + 1] = new Vector2(r.xMax, r.yMin); col[b + 1] = c32;
            pos[b + 2] = p2; uv[b + 2] = new Vector2(r.xMax, r.yMax); col[b + 2] = c32;
            pos[b + 3] = p3; uv[b + 3] = new Vector2(r.xMin, r.yMax); col[b + 3] = c32;
            vCount += 4;
            tri[iCount++] = b; tri[iCount++] = b + 1; tri[iCount++] = b + 2;
            tri[iCount++] = b; tri[iCount++] = b + 2; tri[iCount++] = b + 3;
        }

        void ClipAndAdd(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Rect r, Color32 c32)
        {
            bufA[0].p = p0; bufA[0].t = new Vector2(r.xMin, r.yMin);
            bufA[1].p = p1; bufA[1].t = new Vector2(r.xMax, r.yMin);
            bufA[2].p = p2; bufA[2].t = new Vector2(r.xMax, r.yMax);
            bufA[3].p = p3; bufA[3].t = new Vector2(r.xMin, r.yMax);

            int n = 4;
            n = ClipEdge(bufA, n, bufB, 0, clipBounds.xMin, true); if (n < 3) return;
            n = ClipEdge(bufB, n, bufA, 0, clipBounds.xMax, false); if (n < 3) return;
            n = ClipEdge(bufA, n, bufB, 1, clipBounds.yMin, true); if (n < 3) return;
            n = ClipEdge(bufB, n, bufA, 1, clipBounds.yMax, false); if (n < 3) return;

            Ensure(n, (n - 2) * 3);
            int b = vCount;
            for (int i = 0; i < n; i++)
            {
                pos[b + i] = bufA[i].p;
                uv[b + i] = bufA[i].t;
                col[b + i] = c32;
            }
            vCount += n;
            for (int k = 1; k < n - 1; k++)
            {
                tri[iCount++] = b; tri[iCount++] = b + k; tri[iCount++] = b + k + 1;
            }
        }

        static int ClipEdge(CV[] src, int n, CV[] dst, int axis, float edge, bool keepGreater)
        {
            int m = 0;
            for (int i = 0; i < n; i++)
            {
                CV a = src[i], b = src[(i + 1) % n];
                float av = axis == 0 ? a.p.x : a.p.y;
                float bv = axis == 0 ? b.p.x : b.p.y;
                bool ain = keepGreater ? av >= edge : av <= edge;
                bool bin = keepGreater ? bv >= edge : bv <= edge;

                if (ain) dst[m++] = a;
                if (ain != bin)
                {
                    float t = (edge - av) / (bv - av);
                    CV x;
                    x.p = Vector2.Lerp(a.p, b.p, t);
                    x.t = Vector2.Lerp(a.t, b.t, t);
                    dst[m++] = x;
                }
            }
            return m;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int i = 0; i < vCount; i++) vh.AddVert(pos[i], col[i], uv[i]);
            for (int i = 0; i + 2 < iCount; i += 3) vh.AddTriangle(tri[i], tri[i + 1], tri[i + 2]);
        }
    }
}
