using System;
using System.Collections.Generic;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Gives every child of the planets panel its own parallax motion.
    ///
    ///   - run:     each planet drifts along its own direction until it is completely OUT OF SCREEN, then stops there
    ///   - betting: it comes back home (reset)
    ///   - crash:   it freezes and gets a small kick away from the crash
    ///   - always:  planets with Allow Rotation keep spinning (also while drifting / parked off screen)
    ///   - on screen: gentle bob, breathe and a lean toward the players' pointer (these fade out as the planet leaves,
    ///                so a parked planet is perfectly still)
    ///
    /// Everything is computed from (game state, time) each frame, so nothing can get stuck half-way.
    /// The off-screen distance is measured automatically from the canvas size and each planet's size and direction.
    /// Set a planet's Run Distance above 0 only if you want to override that.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlanetParallax : MonoBehaviour
    {
        [Serializable]
        public class Layer
        {
            [Tooltip("Just a label for the inspector (filled from the child's name).")]
            public string label;
            public RectTransform target;
            [Tooltip("Untick to keep this planet from ever rotating (it still moves, bobs and leans).")]
            public bool allowRotation = true;
            [Tooltip("Speed of this planet's run / return drift, relative to the others (1 = normal).")]
            [Range(0.1f, 4f)] public float speed = 1f;
            [Tooltip("Distance from the camera. Bigger = nearer = moves faster.")]
            [Range(0.2f, 3f)] public float depth = 1f;
            [Tooltip("Direction of the run drift (screen space). Does not need to be normalised.")]
            public Vector2 runDirection = new Vector2(-1f, -0.6f);
            [Tooltip("0 = automatic: travel exactly until the planet is fully off screen. Above 0 = fixed distance in pixels.")]
            public float runDistance = 0f;
            [Tooltip("How far it leans toward the players' pointer, in pixels at depth 1.")]
            public float pointerShift = 35f;
            public float bobAmplitude = 6f;
            public float bobSpeed = 0.6f;
            [Tooltip("Degrees per second (ignored when Allow Rotation is off).")]
            public float spinSpeed = 2f;
            [Range(0f, 0.1f)] public float breathe = 0.015f;

            // runtime
            [NonSerialized] public Vector2 homePos;
            [NonSerialized] public float homeRot;
            [NonSerialized] public Vector3 homeScale;
            [NonSerialized] public float progress;     // 0 = home, 1 = fully off screen
            [NonSerialized] public Vector2 kick;
            [NonSerialized] public float phase;
            [NonSerialized] public float spin;
            [NonSerialized] public float resolvedDistance;
        }

        [Tooltip("Panel that holds the planets. Empty = this object.")]
        public RectTransform panel;
        public List<Layer> layers = new List<Layer>();

        [Header("Run")]
        [Tooltip("Seconds a depth-1 planet needs to reach its off-screen position at multiplier 1.")]
        public float runSeconds = 4.5f;
        [Tooltip("Seconds a depth-1 planet needs to come home when betting opens.")]
        public float returnSeconds = 0.9f;
        public float maxMultiplier = 25f;
        [Tooltip("Extra speed at maxMultiplier (1 = none).")]
        public float maxSpeedBoost = 4f;
        [Tooltip("Extra pixels past the screen edge so a planet is fully hidden when parked.")]
        public float offscreenMargin = 40f;

        [Tooltip("Global speed of every planet's drift on top of the per-planet value. 1 = normal, 2 = twice as fast.")]
        [Range(0.2f, 4f)] public float speedScale = 1.5f;
        [Tooltip("Scales every planet's idle bob speed.")]
        [Range(0.2f, 4f)] public float bobSpeedScale = 1.5f;

        [Header("Crash")]
        public float crashKick = 40f;
        public float kickDamping = 3f;

        [Header("Pointer")]
        public float pointerFollow = 1f;

        private GameStatusEnum _lastStatus;
        private Vector2 _pointer;
        private bool _ready;
        private int _lastScreenW, _lastScreenH;

        private void Awake()
        {
            if (panel == null) panel = (RectTransform)transform;
        }

        private void Start() => Setup();

        /// <summary>Snap every planet back home immediately (e.g. when you restart a session).</summary>
        public void ResetNow()
        {
            foreach (Layer l in layers)
            {
                l.progress = 0f;
                l.kick = Vector2.zero;
            }
        }

        [ContextMenu("Rebuild Layers From Children")]
        public void RebuildLayersFromChildren()
        {
            layers.Clear();
            if (panel == null) panel = (RectTransform)transform;
            AutoBuildLayers();
            if (Application.isPlaying) Setup();
        }

        // In the editor, fill the list as soon as the component is inspected so every planet shows up with its own
        // settings (Allow Rotation, Speed, ...) and can be tuned without pressing play.
        private void OnValidate()
        {
            if (layers == null) layers = new List<Layer>();
            if (layers.Count > 0) return;
            if (panel == null) panel = transform as RectTransform;
            if (panel != null) AutoBuildLayers();
        }

        private void Setup()
        {
            if (panel == null) panel = (RectTransform)transform;
            if (layers.Count == 0) AutoBuildLayers();

            Canvas.ForceUpdateCanvases();

            for (int i = layers.Count - 1; i >= 0; i--)
            {
                Layer l = layers[i];
                if (l.target == null) { layers.RemoveAt(i); continue; }
                l.homePos = l.target.anchoredPosition;
                l.homeRot = l.target.localEulerAngles.z;
                l.homeScale = l.target.localScale;
                l.phase = i * 1.7f;
            }

            ResolveDistances();

            _lastStatus = GameConfig.Status;
            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;
            _ready = true;
        }

        private void AutoBuildLayers()
        {
            var children = new List<RectTransform>();
            foreach (Transform t in panel)
                if (t is RectTransform rt && rt.gameObject.activeSelf) children.Add(rt);
            if (children.Count == 0) return;

            float min = float.MaxValue, max = 0f;
            foreach (RectTransform rt in children)
            {
                float size = Mathf.Max(rt.rect.width, rt.rect.height);
                min = Mathf.Min(min, size);
                max = Mathf.Max(max, size);
            }

            for (int i = 0; i < children.Count; i++)
            {
                RectTransform rt = children[i];
                float size = Mathf.Max(rt.rect.width, rt.rect.height);
                float near = max > min ? Mathf.InverseLerp(min, max, size) : 0.5f;

                // Spread directions around the base drift so planets never move in lockstep.
                float angle = (-135f + Mathf.Sin(i * 2.1f) * 30f) * Mathf.Deg2Rad;
                layers.Add(new Layer
                {
                    label = rt.name,
                    target = rt,
                    depth = Mathf.Lerp(0.5f, 1.6f, near),
                    runDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                    bobAmplitude = Mathf.Lerp(4f, 9f, near),
                    bobSpeed = 0.45f + 0.13f * i,
                    spinSpeed = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(1.5f, 4f, 1f - near),
                });
            }
        }

        // Works out, for every planet, how far it must travel along its direction to be completely outside the screen.
        // Must be called while the planets are at their home positions.
        private void ResolveDistances()
        {
            Canvas canvas = panel.GetComponentInParent<Canvas>();
            RectTransform canvasRt = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            var corners = new Vector3[4];

            foreach (Layer l in layers)
            {
                if (l.target == null) continue;

                if (l.runDistance > 0f) { l.resolvedDistance = l.runDistance; continue; }

                Vector2 dir = l.runDirection.sqrMagnitude > 0.0001f ? l.runDirection.normalized : Vector2.left;
                Transform parent = l.target.parent;

                // Screen rectangle expressed in the planet's parent space (the space anchoredPosition moves in).
                float sMinX, sMaxX, sMinY, sMaxY;
                if (canvasRt != null && parent != null)
                {
                    canvasRt.GetWorldCorners(corners);
                    Vector3 a = parent.InverseTransformPoint(corners[0]);
                    Vector3 b = parent.InverseTransformPoint(corners[2]);
                    sMinX = Mathf.Min(a.x, b.x); sMaxX = Mathf.Max(a.x, b.x);
                    sMinY = Mathf.Min(a.y, b.y); sMaxY = Mathf.Max(a.y, b.y);
                }
                else
                {
                    sMinX = -Screen.width * 0.5f; sMaxX = Screen.width * 0.5f;
                    sMinY = -Screen.height * 0.5f; sMaxY = Screen.height * 0.5f;
                }

                // Planet as a circle (so rotation never matters): centre and radius in parent space.
                l.target.GetWorldCorners(corners);
                Vector3 c0 = parent != null ? parent.InverseTransformPoint(corners[0]) : corners[0];
                Vector3 c2 = parent != null ? parent.InverseTransformPoint(corners[2]) : corners[2];
                Vector2 centre = (c0 + c2) * 0.5f;
                float radius = ((Vector2)(c2 - c0)).magnitude * 0.5f + offscreenMargin;

                // Distance until the circle has fully crossed an edge. Whichever edge is reached first wins,
                // but the planet must be fully past it, so take the smallest value that is valid for an axis.
                float best = float.MaxValue;
                if (dir.x < -0.0001f) best = Mathf.Min(best, (centre.x + radius - sMinX) / -dir.x);
                else if (dir.x > 0.0001f) best = Mathf.Min(best, (sMaxX - (centre.x - radius)) / dir.x);
                if (dir.y < -0.0001f) best = Mathf.Min(best, (centre.y + radius - sMinY) / -dir.y);
                else if (dir.y > 0.0001f) best = Mathf.Min(best, (sMaxY - (centre.y - radius)) / dir.y);

                l.resolvedDistance = best == float.MaxValue ? 0f : Mathf.Max(0f, best);
            }
        }

        private void Update()
        {
            if (!_ready) return;

            // Screen size changed (rotation / window resize): re-measure from the home layout.
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
            {
                _lastScreenW = Screen.width;
                _lastScreenH = Screen.height;
                RemeasureAtHome();
            }

            float dt = Time.deltaTime;
            GameStatusEnum status = GameConfig.Status;
            bool statusChanged = status != _lastStatus;
            _lastStatus = status;

            float boost = 1f + Mathf.Clamp01((GameConfig.CurrentMultiplier - 1f) / Mathf.Max(0.01f, maxMultiplier - 1f)) * (maxSpeedBoost - 1f);
            _pointer = Vector2.Lerp(_pointer, PointerSteer.Value * pointerFollow, 1f - Mathf.Exp(-5f * dt));
            float t = Time.time;

            foreach (Layer l in layers)
            {
                float d = Mathf.Max(0.2f, l.depth);
                float rate = d * Mathf.Max(0.1f, l.speed) * speedScale;

                switch (status)
                {
                    case GameStatusEnum.Running:
                        // Moves until progress = 1 (fully off screen) and then simply stays there.
                        l.progress = Mathf.MoveTowards(l.progress, 1f, dt * rate * boost / Mathf.Max(0.1f, runSeconds));
                        break;
                    case GameStatusEnum.Crash:
                        if (statusChanged) l.kick = l.runDirection.normalized * (crashKick * d);
                        break;
                    default: // Betting / Next: reset, come home
                        l.progress = Mathf.MoveTowards(l.progress, 0f, dt * rate / Mathf.Max(0.1f, returnSeconds));
                        break;
                }

                l.kick = Vector2.Lerp(l.kick, Vector2.zero, 1f - Mathf.Exp(-kickDamping * dt));

                // Linear-ish travel with a soft landing at the end so planets don't hit a wall when they park.
                float p = l.progress;
                float eased = p < 1f ? 1f - (1f - p) * (1f - p) : 1f;
                Vector2 run = l.runDirection.normalized * (l.resolvedDistance * eased);

                // Idle motion fades out as the planet leaves, so a parked planet is completely still.
                float idle = 1f - Mathf.SmoothStep(0f, 1f, p);

                Vector2 lean = _pointer * (l.pointerShift * d) * idle;
                float ang = t * l.bobSpeed * bobSpeedScale + l.phase;
                Vector2 bob = new Vector2(Mathf.Cos(ang * 0.8f), Mathf.Sin(ang)) * (l.bobAmplitude * idle);

                l.target.anchoredPosition = l.homePos + run + l.kick + lean + bob;

                // Spin whenever allowed, in every state.
                if (l.allowRotation)
                    l.spin += l.spinSpeed * (status == GameStatusEnum.Running ? boost : 1f) * dt;
                l.target.localRotation = Quaternion.Euler(0f, 0f, l.homeRot + l.spin);
                l.target.localScale = l.homeScale * (1f + l.breathe * idle * Mathf.Sin(t * 0.9f + l.phase));
            }
        }

        private void RemeasureAtHome()
        {
            // Put planets at home for one measurement, then restore the current positions next frame automatically.
            var saved = new List<(Vector2 pos, Quaternion rot, Vector3 scale)>();
            foreach (Layer l in layers)
            {
                if (l.target == null) { saved.Add(default); continue; }
                saved.Add((l.target.anchoredPosition, l.target.localRotation, l.target.localScale));
                l.target.anchoredPosition = l.homePos;
                l.target.localRotation = Quaternion.Euler(0f, 0f, l.homeRot);
                l.target.localScale = l.homeScale;
            }
            Canvas.ForceUpdateCanvases();
            ResolveDistances();
            for (int i = 0; i < layers.Count; i++)
            {
                Layer l = layers[i];
                if (l.target == null) continue;
                l.target.anchoredPosition = saved[i].pos;
                l.target.localRotation = saved[i].rot;
                l.target.localScale = saved[i].scale;
            }
        }

        private void OnDisable()
        {
            if (!_ready) return;
            foreach (Layer l in layers)
            {
                if (l.target == null) continue;
                l.target.anchoredPosition = l.homePos;
                l.target.localRotation = Quaternion.Euler(0f, 0f, l.homeRot);
                l.target.localScale = l.homeScale;
                l.progress = 0f;
            }
        }

        private void OnEnable()
        {
            if (_ready) Setup();
        }
    }
}