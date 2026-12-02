using System;
using System.Collections.Generic;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Gives every child of the planets panel its own parallax motion. Replaces the old PanelSlider, which dragged the
    /// whole panel as one block.
    ///
    /// Each planet (a <see cref="Layer"/>) has its own depth, so near planets travel further and faster than far ones:
    ///   - run:    while the round is running it drifts along its own direction; higher multipliers speed it up
    ///   - betting: it eases back home (near planets return first)
    ///   - crash:  it freezes and gets a small kick away from the crash
    ///   - always: a gentle bob, a slow spin, and a lean toward where the players are pointing (PointerSteer)
    /// Everything is computed from (game state, time) each frame, so nothing can get stuck half-way.
    ///
    /// Leave <see cref="layers"/> empty to have one layer created per child automatically (depth follows size, so the
    /// biggest planet is the "nearest"). Right-click the component > "Rebuild Layers From Children" to regenerate.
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
            [Tooltip("Distance from the camera. Bigger = nearer = moves further and faster.")]
            [Range(0.2f, 3f)] public float depth = 1f;
            [Tooltip("Direction of the run drift (screen space). Does not need to be normalised.")]
            public Vector2 runDirection = new Vector2(-1f, -0.6f);
            [Tooltip("How far it drifts at the end of a run, in pixels. 0 = automatic from the planet's size and depth.")]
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
            [NonSerialized] public float progress;     // 0 = home, 1 = fully drifted
            [NonSerialized] public Vector2 kick;
            [NonSerialized] public float phase;
            [NonSerialized] public float spin;
            [NonSerialized] public float resolvedDistance;
        }

        [Tooltip("Panel that holds the planets. Empty = this object.")]
        public RectTransform panel;
        public List<Layer> layers = new List<Layer>();

        [Header("Run")]
        [Tooltip("Seconds a depth-1 planet needs to reach the end of its drift at multiplier 1.")]
        public float runSeconds = 4.5f;
        [Tooltip("Seconds a depth-1 planet needs to come home when betting opens.")]
        public float returnSeconds = 0.9f;
        public float maxMultiplier = 25f;
        [Tooltip("Extra speed at maxMultiplier (1 = none).")]
        public float maxSpeedBoost = 4f;

        [Tooltip("Global speed of every planet's drift on top of the per-planet value. 1 = normal, 2 = twice as fast.")]
        [Range(0.2f, 4f)] public float speedScale = 1.5f;
        [Tooltip("Scales how far planets drift during a run.")]
        [Range(0.3f, 3f)] public float distanceScale = 1.3f;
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

        private void Awake()
        {
            if (panel == null) panel = (RectTransform)transform;
        }

        private void Start() => Setup();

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
            if (layers.Count == 0) AutoBuildLayers();

            for (int i = layers.Count - 1; i >= 0; i--)
            {
                Layer l = layers[i];
                if (l.target == null) { layers.RemoveAt(i); continue; }
                l.homePos = l.target.anchoredPosition;
                l.homeRot = l.target.localEulerAngles.z;
                l.homeScale = l.target.localScale;
                l.phase = i * 1.7f;
                l.resolvedDistance = l.runDistance > 0f ? l.runDistance : AutoDistance(l);
            }

            _lastStatus = GameConfig.Status;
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

        private float AutoDistance(Layer l)
        {
            float size = Mathf.Max(l.target.rect.width, l.target.rect.height);
            return (size * 0.55f + 80f) * l.depth * distanceScale;
        }

        private void Update()
        {
            if (!_ready) return;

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
                        l.progress = Mathf.MoveTowards(l.progress, 1f, dt * rate * boost / Mathf.Max(0.1f, runSeconds));
                        break;
                    case GameStatusEnum.Crash:
                        if (statusChanged) l.kick = l.runDirection.normalized * (crashKick * d);
                        break;
                    default: // Betting / Next: come home
                        l.progress = Mathf.MoveTowards(l.progress, 0f, dt * rate / Mathf.Max(0.1f, returnSeconds));
                        break;
                }

                l.kick = Vector2.Lerp(l.kick, Vector2.zero, 1f - Mathf.Exp(-kickDamping * dt));

                float eased = 1f - (1f - l.progress) * (1f - l.progress); // ease-out: fast start, settles
                Vector2 run = l.runDirection.normalized * (l.resolvedDistance * eased);
                Vector2 lean = _pointer * (l.pointerShift * d);
                float ang = t * l.bobSpeed * bobSpeedScale + l.phase;
                Vector2 bob = new Vector2(Mathf.Cos(ang * 0.8f), Mathf.Sin(ang)) * l.bobAmplitude;

                l.target.anchoredPosition = l.homePos + run + l.kick + lean + bob;

                if (l.allowRotation)
                    l.spin += l.spinSpeed * (status == GameStatusEnum.Running ? boost : 1f) * dt;
                l.target.localRotation = Quaternion.Euler(0f, 0f, l.homeRot + l.spin);
                l.target.localScale = l.homeScale * (1f + l.breathe * Mathf.Sin(t * 0.9f + l.phase));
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
