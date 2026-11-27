using UnityEngine;
using System;

namespace Slingtone
{
    public class SpacemanLauncher : MonoBehaviour
    {
        [Header("Landing Target (optional)")]
        [Tooltip("If set, SpawnAndAnimateToTarget will convert this RectTransform's position into canvasParent's local space.")]
        public Camera uiCamera;


        [Header("Prefab & Parent")]
        [Tooltip("Prefab root must have a RectTransform (Image + child TMP + child GameObject with ParticleSystem).")]
        public GameObject spacemanPrefab;

        [Tooltip("Canvas / RectTransform this UI element will be instantiated under.")]
        public RectTransform canvasParent;

        [Tooltip("Optional landing target. If left unassigned, the spaceman will fall off-screen and shrink away instead of landing.")]
        public RectTransform landingTargetRectTransform;

        [Header("Throw Up")]
        [Tooltip("How high above the spawn point the spaceman is thrown before falling.")]
        public float throwUpHeight = 300f;
        public float throwUpDuration = 0.5f;
        public LeanTweenType throwEase = LeanTweenType.easeOutQuad;

        [Header("Fall (with target)")]
        public float fallDuration = 1.6f;
        public LeanTweenType fallEase = LeanTweenType.easeInQuad;

        [Tooltip("0-1 fraction of the fall duration at which the particle effect turns on (e.g. 0.5 = halfway down).")]
        [Range(0f, 1f)]
        public float particleEnableFraction = 0.5f;

        [Header("Falling Effects")]
        [Tooltip("Slight tumble rotation applied while falling.")]
        public float fallTumbleAngle = 25f;
        public float fallTumbleDuration = 0.4f;

        [Header("Landing (with target)")]
        [Tooltip("Squash/stretch scale punch applied on impact.")]
        public Vector3 landingSquash = new Vector3(1.25f, 0.75f, 1f);
        public float landingSquashDuration = 0.15f;
        public float destroyDelayAfterLanding = 3f;

        [Header("Fall Away (no target)")]
        [Tooltip("How far below the spawn point counts as 'off-screen' when there is no landing target.")]
        public float fallAwayDistance = 1200f;
        public float fallAwayDuration = 1.2f;
        public LeanTweenType fallAwayEase = LeanTweenType.easeInQuad;

        [Tooltip("Max horizontal distance the spaceman can randomly drift left or right while falling away (direction and amount picked randomly each launch).")]
        public float fallAwayMaxHorizontalDrift = 250f;
        public LeanTweenType fallAwayHorizontalEase = LeanTweenType.easeInOutSine;

        [Tooltip("Scale the spaceman shrinks to by the time it finishes falling away (0 = fully disappeared).")]
        public float fallAwayEndScale = 0f;
        public LeanTweenType fallAwayScaleEase = LeanTweenType.easeInQuad;

        [Header("Demo (Key 8)")]
        [Tooltip("Anchored position the spaceman lands at when pressing 8 for the demo (used only if a landing target isn't set).")]
        public Vector2 demoTargetPos = Vector2.zero;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8))
            {
                if (landingTargetRectTransform != null)
                    SpawnAndAnimateToTarget(landingTargetRectTransform);
                else
                    SpawnAndAnimate((Vector2?)null);
            }
        }

        public static Vector2 GetAnchoredPositionInParent(RectTransform target, RectTransform parent, Camera cam)
        {
            Vector3 worldPoint = target.position;
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(cam, worldPoint);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, cam, out Vector2 localPoint);
            return localPoint;
        }

        /// <summary>
        /// Converts the position of the GameObject this script is attached to into canvasParent's local
        /// (anchored) space. This is used as the default spawn point so the spaceman launches from wherever
        /// this object currently is.
        /// </summary>
        public Vector2 GetCurrentAnchoredPosition()
        {
            Vector3 worldPoint = transform.position;
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, worldPoint);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasParent, screenPoint, uiCamera, out Vector2 localPoint);
            return localPoint;
        }

        /// <summary>
        /// Spawns from this object's current position and animates toward an explicit RectTransform target
        /// (converted into canvasParent's local space).
        /// </summary>
        public GameObject SpawnAndAnimateToTarget(RectTransform landingTarget, Action onLanded = null, Action onDestroyed = null)
        {
            return SpawnAndAnimateToTarget(GetCurrentAnchoredPosition(), landingTarget, onLanded, onDestroyed);
        }

        /// <summary>
        /// Spawns and animates toward an explicit RectTransform target (converted into canvasParent's local space),
        /// using an explicit spawn position.
        /// </summary>
        public GameObject SpawnAndAnimateToTarget(Vector2 spawnPos, RectTransform landingTarget, Action onLanded = null, Action onDestroyed = null)
        {
            if (landingTarget == null)
            {
                // No target assigned -> fall away instead of erroring out.
                return SpawnAndAnimate(spawnPos, null, onLanded, onDestroyed);
            }

            Vector2 resolvedTargetPos = GetAnchoredPositionInParent(landingTarget, canvasParent, uiCamera);
            return SpawnAndAnimate(spawnPos, resolvedTargetPos, onLanded, onDestroyed);
        }

        /// <summary>
        /// Spawns from this object's current position and animates to targetPos (or falls away if targetPos is null).
        /// </summary>
        public GameObject SpawnAndAnimate(Vector2? targetPos, Action onLanded = null, Action onDestroyed = null)
        {
            return SpawnAndAnimate(GetCurrentAnchoredPosition(), targetPos, onLanded, onDestroyed);
        }

        /// <summary>
        /// Spawns and throws the spaceman up, then either falls to targetPos and lands (if provided),
        /// or falls away off-screen while shrinking until it disappears (if targetPos is null).
        /// </summary>
        public GameObject SpawnAndAnimate(Vector2 spawnPos, Vector2? targetPos, Action onLanded = null, Action onDestroyed = null)
        {
            if (spacemanPrefab == null || canvasParent == null)
            {
                Debug.LogError("[SpacemanLauncher] Prefab or canvasParent not assigned.");
                return null;
            }

            GameObject instance = Instantiate(spacemanPrefab, canvasParent);
            RectTransform rt = instance.GetComponent<RectTransform>();
            if (rt == null)
            {
                Debug.LogError("[SpacemanLauncher] Prefab root has no RectTransform.");
                Destroy(instance);
                return null;
            }

            rt.anchoredPosition = spawnPos;

            ParticleSystem ps = instance.GetComponentInChildren<ParticleSystem>(true);
            if (ps != null)
                ps.gameObject.SetActive(false);

            Vector2 peakPos = new Vector2(spawnPos.x, spawnPos.y + throwUpHeight);

            // --- 1) THROW UP (shared by both paths) ---
            LeanTween.value(instance, spawnPos, peakPos, throwUpDuration)
                .setEase(throwEase)
                .setOnUpdate((Vector2 val) =>
                {
                    if (rt != null) rt.anchoredPosition = val;
                })
                .setOnComplete(() =>
                {
                    if (targetPos.HasValue)
                        StartFallToTarget(instance, rt, ps, peakPos, targetPos.Value, onLanded, onDestroyed);
                    else
                        StartFallAway(instance, rt, ps, peakPos, onDestroyed);
                });

            return instance;
        }

        // ---------------- WITH TARGET: fall, tumble, land ----------------

        private void StartFallToTarget(GameObject instance, RectTransform rt, ParticleSystem ps,
                                        Vector2 fromPos, Vector2 targetPos, Action onLanded, Action onDestroyed)
        {
            if (instance == null) return;

            LeanTween.value(instance, fromPos, targetPos, fallDuration)
                .setEase(fallEase)
                .setOnUpdate((Vector2 val) =>
                {
                    if (rt != null) rt.anchoredPosition = val;
                })
                .setOnComplete(() =>
                {
                    OnLanded(instance, rt, onLanded, onDestroyed);
                });

            LeanTween.rotateZ(instance, fallTumbleAngle, fallTumbleDuration)
                .setEase(LeanTweenType.easeInOutSine)
                .setLoopPingPong();

            if (ps != null)
            {
                float particleDelay = fallDuration * Mathf.Clamp01(particleEnableFraction);
                LeanTween.delayedCall(instance, particleDelay, () =>
                {
                    if (instance == null) return;
                    ps.gameObject.SetActive(true);
                    ps.Play();
                });
            }
        }

        private void OnLanded(GameObject instance, RectTransform rt, Action onLanded, Action onDestroyed)
        {
            if (instance == null) return;

            LeanTween.cancel(instance, false);

            rt.localRotation = Quaternion.identity;

            Vector3 originalScale = rt.localScale;
            LeanTween.scale(rt, Vector3.Scale(originalScale, landingSquash), landingSquashDuration)
                .setEase(LeanTweenType.easeOutQuad)
                .setOnComplete(() =>
                {
                    LeanTween.scale(rt, originalScale, landingSquashDuration)
                        .setEase(LeanTweenType.easeInOutSine);
                });

            onLanded?.Invoke();

            LeanTween.delayedCall(instance, destroyDelayAfterLanding, () =>
            {
                if (instance == null) return;
                onDestroyed?.Invoke();
                Destroy(instance);
            });
        }

        // ---------------- NO TARGET: fall away off-screen while shrinking ----------------

        private void StartFallAway(GameObject instance, RectTransform rt, ParticleSystem ps,
                                    Vector2 fromPos, Action onDestroyed)
        {
            if (instance == null) return;

            float targetY = fromPos.y - fallAwayDistance;
            float driftX = UnityEngine.Random.Range(-fallAwayMaxHorizontalDrift, fallAwayMaxHorizontalDrift);
            float targetX = fromPos.x + driftX;

            Vector3 startScale = rt.localScale;
            Vector3 endScale = startScale * fallAwayEndScale;

            // Vertical fall and horizontal drift are driven by two independent tweens (different eases/feel)
            // and combined into a single anchoredPosition each update.
            float currentX = fromPos.x;
            float currentY = fromPos.y;

            LeanTween.value(instance, fromPos.y, targetY, fallAwayDuration)
                .setEase(fallAwayEase)
                .setOnUpdate((float y) =>
                {
                    currentY = y;
                    if (rt != null) rt.anchoredPosition = new Vector2(currentX, currentY);
                });

            // Random left/right drift while falling.
            LeanTween.value(instance, fromPos.x, targetX, fallAwayDuration)
                .setEase(fallAwayHorizontalEase)
                .setOnUpdate((float x) =>
                {
                    currentX = x;
                    if (rt != null) rt.anchoredPosition = new Vector2(currentX, currentY);
                });

            // Shrink to nothing over the same duration so it visibly disappears rather than popping out.
            LeanTween.value(instance, startScale, endScale, fallAwayDuration)
                .setEase(fallAwayScaleEase)
                .setOnUpdate((Vector3 val) =>
                {
                    if (rt != null) rt.localScale = val;
                })
                .setOnComplete(() =>
                {
                    if (instance == null) return;
                    onDestroyed?.Invoke();
                    Destroy(instance);
                });

            // A light tumble still reads well while falling away.
            LeanTween.rotateZ(instance, fallTumbleAngle, fallTumbleDuration)
                .setEase(LeanTweenType.easeInOutSine)
                .setLoopPingPong();

            // Optional: keep the particle trail active briefly on the way out too.
            if (ps != null)
            {
                float particleDelay = fallAwayDuration * Mathf.Clamp01(particleEnableFraction) * 0.5f;
                LeanTween.delayedCall(instance, particleDelay, () =>
                {
                    if (instance == null) return;
                    ps.gameObject.SetActive(true);
                    ps.Play();
                });
            }
        }
    }
}
