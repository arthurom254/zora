using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Moves the plane along its launch curve. Position is a pure function of (round state, multiplier, time) evaluated
    /// every frame - there are no tweens to pause / resume / cancel - so the plane cannot end up stuck mid-air:
    ///   Waiting  - idles on the launch pad, gently bobbing (betting phase)
    ///   Flying   - climbs the curve in step with the live multiplier, banking into the climb, shaking a little at high odds
    ///   FlyingOut- crash: shoots toward the fly-out target while tumbling
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class PlaneCurveMover : MonoBehaviour
    {
        [SerializeField] private RectTransform startPoint;
        [SerializeField] private RectTransform endPoint;

        [Tooltip("Fallback climb time (seconds) when 'Follow Multiplier' is off, and the base response time otherwise.")]
        [SerializeField] private float duration = 3f;
        [Range(0.1f, 10f)] public float curveSteepness = 3.5f;

        [Header("Fly Out")]
        [SerializeField] private RectTransform flyOutTarget;
        [SerializeField] private float flyOutDuration = 1.2f;
        [Tooltip("Extra rotation (degrees) the plane tumbles through while flying out.")]
        [SerializeField] private float flyOutTumble = 220f;

        [Header("Rotation")]
        [SerializeField] private float targetZRotation = -45f;

        [Header("Live Motion")]
        [Tooltip("Climb with the server multiplier instead of a fixed timer.")]
        [SerializeField] private bool followMultiplier = true;
        [Tooltip("Multiplier at which the plane reaches the end of the curve (log scale).")]
        [SerializeField] private float multiplierForFullPath = 10f;
        [Tooltip("Idle bob amplitude in UI pixels (0 = none).")]
        [SerializeField] private float hoverAmplitude = 7f;
        [SerializeField] private float hoverSpeed = 1.7f;
        [Tooltip("Degrees the plane rolls into a climb / out of a dive.")]
        [SerializeField] private float bankDegrees = 7f;
        [Tooltip("Cockpit rattle in UI pixels at high multipliers (0 = none).")]
        [SerializeField] private float rattlePixels = 3f;

        [Header("Betting Phase")]
        [Tooltip("Hide the plane (and everything parented to it, e.g. its trail) while the 'receiving bets' counter is up.")]
        [SerializeField] private bool hideDuringBetting = true;
        [SerializeField] private float fadeSeconds = 0f;

        private enum Phase { Waiting, Flying, FlyingOut }

        private CanvasGroup _group;

        private RectTransform _rect;
        private AviatorWebSocketClient _server;

        private Phase _phase = Phase.Waiting;
        private bool _paused;
        private float _progress;          // 0..1 along the curve, what is drawn
        private float _progressVelocity;  // SmoothDamp state, also drives banking
        private float _phaseStart;
        private float _initialZ;
        private Vector2 _flyOutFrom;

        private Vector2 StartPos => startPoint.anchoredPosition;
        private Vector2 EndPos => endPoint.anchoredPosition;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        private void Start()
        {
            _initialZ = _rect.localEulerAngles.z; // captured at Start (not Awake) so scene setup has run
            EnterPhase(Phase.Waiting);

            _server = MonoSingleton<AviatorWebSocketClient>.instance;
            if (_server != null)
            {
                _server.GameStateReceived += OnGameState;
                _server.ClearReceived += OnClear;
            }
        }

        private void OnDestroy()
        {
            if (_server == null) return;
            _server.GameStateReceived -= OnGameState;
            _server.ClearReceived -= OnClear;
        }

        // ---- Commands (kept for existing callers) -----------------------------------------------

        public void PlayFromStart()
        {
            _paused = false;
            EnterPhase(Phase.Flying);
        }

        public void ResetPlane() => PlayFromStart();

        public void StopPlane()
        {
            if (_phase != Phase.FlyingOut) _paused = true;
        }

        public void ContinuePlane()
        {
            if (_phase != Phase.FlyingOut) _paused = false;
        }

        public void FlyOut()
        {
            _flyOutFrom = _rect.anchoredPosition;
            _paused = false;
            EnterPhase(Phase.FlyingOut);
        }

        // ---- Server events ----------------------------------------------------------------------

        private void OnClear(string gameId)
        {
            PlayFromStart();
        }

        private void OnGameState(GameStatusEnum state)
        {
            switch (state)
            {
                case GameStatusEnum.Betting:
                    _paused = false;
                    EnterPhase(Phase.Waiting);
                    break;
                case GameStatusEnum.Running:
                    PlayFromStart();
                    break;
                case GameStatusEnum.Crash:
                    FlyOut();
                    break;
            }
        }

        private void EnterPhase(Phase phase)
        {
            _phase = phase;
            _phaseStart = Time.time;

            if (phase != Phase.FlyingOut)
            {
                _progress = 0f;
                _progressVelocity = 0f;
            }
        }

        // ---- Per-frame motion -------------------------------------------------------------------

        private void Update()
        {
            UpdateVisibility();

            if (startPoint == null || endPoint == null || _paused) return;

            switch (_phase)
            {
                case Phase.Waiting: UpdateWaiting(); break;
                case Phase.Flying: UpdateFlying(); break;
                case Phase.FlyingOut: UpdateFlyOut(); break;
            }
        }

        /// <summary>Visible unless the betting counter is showing. A function of the round state, so it cannot stay hidden.</summary>
        private void UpdateVisibility()
        {
            bool shouldBeVisible = !(hideDuringBetting &&
                                    GameConfig.Status == GameStatusEnum.Betting);

            float goal = shouldBeVisible ? 1f : 0f;

            _group.alpha = Mathf.MoveTowards(
                _group.alpha,
                goal,
                Time.deltaTime / Mathf.Max(0.01f, fadeSeconds)
            );

            foreach (Transform child in transform)
            {
                if (child.gameObject.activeSelf != shouldBeVisible)
                    child.gameObject.SetActive(shouldBeVisible);
            }
        }

        private void UpdateWaiting()
        {
            float bob = Mathf.Sin((Time.time - _phaseStart) * hoverSpeed) * hoverAmplitude;
            _rect.anchoredPosition = StartPos + new Vector2(0f, bob);
            SetRotation(0f, Mathf.Cos((Time.time - _phaseStart) * hoverSpeed) * bankDegrees * 0.3f);
        }

        private void UpdateFlying()
        {
            float target = followMultiplier
                ? MultiplierProgress(GameConfig.CurrentMultiplier)
                : Mathf.Clamp01((Time.time - _phaseStart) / Mathf.Max(0.1f, duration));

            float smoothTime = Mathf.Max(0.05f, duration * 0.2f);
            _progress = Mathf.SmoothDamp(_progress, target, ref _progressVelocity, smoothTime);

            // Hover fades out as the plane commits to the climb; the rattle grows with the odds.
            float hover = Mathf.Sin((Time.time - _phaseStart) * hoverSpeed * 1.4f) * hoverAmplitude * (1f - _progress * 0.7f);
            float rattle = Mathf.Clamp01(GameConfig.CurrentMultiplier / multiplierForFullPath);
            Vector2 shake = ScreenTrauma.Offset(rattlePixels * 3f, 5.1f) + Random.insideUnitCircle * (rattlePixels * rattle * 0.25f);

            _rect.anchoredPosition = EvaluateCurve(_progress) + new Vector2(0f, hover) + shake;
            SetRotation(_progress, Mathf.Clamp(_progressVelocity * 4f, -1f, 1f) * bankDegrees);
        }

        private void UpdateFlyOut()
        {
            float t = Mathf.Clamp01((Time.time - _phaseStart) / Mathf.Max(0.05f, flyOutDuration));
            float eased = t <= 0f ? 0f : Mathf.Pow(2f, 10f * t - 10f); // easeInExpo

            Vector2 target = flyOutTarget != null ? flyOutTarget.anchoredPosition : _flyOutFrom;
            _rect.anchoredPosition = Vector2.LerpUnclamped(_flyOutFrom, target, eased);
            SetRotation(_progress, flyOutTumble * t * t);
        }

        private float MultiplierProgress(float multiplier)
        {
            float full = Mathf.Log(Mathf.Max(1.01f, multiplierForFullPath));
            return Mathf.Clamp01(Mathf.Log(Mathf.Max(1f, multiplier)) / full);
        }

        private Vector2 EvaluateCurve(float t)
        {
            t = Mathf.Clamp01(t);
            float x = Mathf.Lerp(StartPos.x, EndPos.x, t);

            float expDenominator = Mathf.Exp(curveSteepness) - 1f;
            float curveT = expDenominator > 0.0001f ? (Mathf.Exp(curveSteepness * t) - 1f) / expDenominator : t;
            float y = Mathf.Lerp(StartPos.y, EndPos.y, curveT);

            return new Vector2(x, y);
        }

        private void SetRotation(float progress, float extraDegrees)
        {
            float z = Mathf.LerpAngle(_initialZ, targetZRotation, Mathf.Clamp01(progress)) + extraDegrees;
            Vector3 euler = _rect.localEulerAngles;
            euler.z = z;
            _rect.localEulerAngles = euler;
        }
    }
}
