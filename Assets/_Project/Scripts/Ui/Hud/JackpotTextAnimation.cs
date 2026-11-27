using UnityEngine;
using TMPro;

namespace Slingtone
{
    [RequireComponent(typeof(TMP_Text))]
    public class JackpotTextAnimation : MonoBehaviour
    {
        [Header("Setup")]
        [SerializeField] private bool playOnEnable = true;
        [SerializeField] private bool useUnscaledTime = true;

        [Header("Pop In")]
        [SerializeField] private float popDuration = 0.6f;
        [SerializeField] private float overshootScale = 1.2f;
        [SerializeField] private float startRotation = -8f;

        [Header("Idle Pulse (gentle, loops)")]
        [SerializeField] private float pulseScale = 1.04f;
        [SerializeField] private float pulseDuration = 1.0f;

        [Header("Readability (outline + shadow)")]
        [SerializeField] private bool useOutline = true;
        [SerializeField, Range(0f, 1f)] private float outlineWidth = 0.22f;
        [SerializeField] private Color32 outlineColor = new Color32(95, 40, 0, 255);
        [SerializeField] private bool useShadow = true;
        [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.55f);
        [SerializeField, Range(-1f, 1f)] private float shadowOffset = 0.5f;
        [SerializeField, Range(0f, 1f)] private float shadowSoftness = 0.25f;

        [Header("Gold Gradient")]
        [SerializeField] private Color topColor = new Color(1f, 0.96f, 0.6f);
        [SerializeField] private Color bottomColor = new Color(1f, 0.72f, 0.05f);

        [Header("Light Sweep (shine passes over the text)")]
        [SerializeField] private Color sweepColor = new Color(1f, 1f, 0.9f);
        [SerializeField, Range(0f, 1f)] private float sweepStrength = 0.75f;
        [SerializeField, Range(0.05f, 0.6f)] private float sweepWidth = 0.18f;
        [SerializeField] private float sweepDuration = 0.7f;
        [SerializeField] private float sweepPause = 1.2f;

        [Header("Letter Wave (small, keeps text legible)")]
        [SerializeField] private bool useWave = true;
        [SerializeField, Range(0f, 0.2f)] private float waveHeight = 0.05f;
        [SerializeField] private float waveSpeed = 4f;
        [SerializeField] private float waveSpacing = 0.6f;

        [Header("Landing Flash")]
        [SerializeField] private float flashDuration = 0.35f;

        [Header("Count Up (optional)")]
        [SerializeField] private bool countUp = false;
        [SerializeField] private float startValue = 0f;
        [SerializeField] private float endValue = 1000000f;
        [SerializeField] private float countDuration = 2.5f;
        [SerializeField] private string numberFormat = "N0";
        [SerializeField] private string prefix = "";
        [SerializeField] private string suffix = "";
        [Tooltip("Fixed-width digits so the number doesn't jitter while counting. Try 0.55 - 0.65. 0 = off.")]
        [SerializeField] private float monospaceEm = 0f;

        [Header("Auto Hide")]
        [SerializeField] private bool autoHide = false;
        [SerializeField] private float visibleTime = 4f;
        [SerializeField] private float fadeOutDuration = 0.5f;

        private TMP_Text tmp;
        private Vector3 baseScale;
        private Quaternion baseRotation;

        private int pulseId = -1;

        private float masterAlpha;
        private float flash;
        private float waveWeight;
        private bool animating;
        private float animStart;

        private void Awake()
        {
            tmp = GetComponent<TMP_Text>();
            baseScale = transform.localScale;
            baseRotation = transform.localRotation;
            ApplyMaterialLook();
        }

        private void OnEnable()
        {
            if (playOnEnable) Play();
        }

        private void OnDisable()
        {
            Stop();
        }

        private float Now => useUnscaledTime ? Time.unscaledTime : Time.time;

        public void Play()
        {
            Stop();
            ResetState();
            animating = true;
            animStart = Now;

            // 1) POP IN: scale 0 -> overshoot -> settle
            LeanTween.scale(gameObject, baseScale * overshootScale, popDuration * 0.6f)
                .setFrom(Vector3.zero)
                .setEase(LeanTweenType.easeOutBack)
                .setIgnoreTimeScale(useUnscaledTime)
                .setOnComplete(() =>
                {
                    LeanTween.scale(gameObject, baseScale, popDuration * 0.4f)
                        .setEase(LeanTweenType.easeOutQuad)
                        .setIgnoreTimeScale(useUnscaledTime)
                        .setOnComplete(OnPopFinished);
                });

            // little wobble that settles to straight (readable once it stops)
            LeanTween.value(gameObject, startRotation, 0f, popDuration * 1.4f)
                .setEase(LeanTweenType.easeOutElastic)
                .setOnUpdate((float a) => transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, a))
                .setIgnoreTimeScale(useUnscaledTime);

            // fade in quickly during the pop
            LeanTween.value(gameObject, 0f, 1f, popDuration * 0.5f)
                .setOnUpdate((float a) => masterAlpha = a)
                .setIgnoreTimeScale(useUnscaledTime);

            // 2) Optional count-up
            if (countUp)
            {
                LeanTween.value(gameObject, startValue, endValue, countDuration)
                    .setEase(LeanTweenType.easeOutCubic)
                    .setOnUpdate((float v) => tmp.text = FormatNumber(v))
                    .setOnComplete(() =>
                    {
                        tmp.text = FormatNumber(endValue);
                        TriggerFlash();
                    })
                    .setIgnoreTimeScale(useUnscaledTime);
            }

            // 3) Auto hide
            if (autoHide)
            {
                float total = Mathf.Max(popDuration, countUp ? countDuration : 0f) + visibleTime;
                LeanTween.delayedCall(gameObject, total, Hide)
                    .setIgnoreTimeScale(useUnscaledTime);
            }
        }

        /// <summary>Fade + shrink out, then disable the object.</summary>
        public void Hide()
        {
            CancelLoops();

            LeanTween.value(gameObject, masterAlpha, 0f, fadeOutDuration)
                .setOnUpdate((float a) => masterAlpha = a)
                .setIgnoreTimeScale(useUnscaledTime);

            LeanTween.scale(gameObject, Vector3.zero, fadeOutDuration)
                .setEase(LeanTweenType.easeInBack)
                .setIgnoreTimeScale(useUnscaledTime)
                .setOnComplete(() => gameObject.SetActive(false));
        }

        /// <summary>Cancel every tween on this object and restore defaults.</summary>
        public void Stop()
        {
            animating = false;
            LeanTween.cancel(gameObject);
            pulseId = -1;
            if (tmp != null) ResetState();
        }

        // ------------------------------------------------------------------

        private void OnPopFinished()
        {
            StartLoops();

            // Flash + wave fade-in. If counting up, the flash fires when the count lands instead.
            if (!countUp) TriggerFlash();

            LeanTween.value(gameObject, 0f, 1f, 0.6f)
                .setOnUpdate((float w) => waveWeight = w)
                .setIgnoreTimeScale(useUnscaledTime);
        }

        private void StartLoops()
        {
            pulseId = LeanTween.scale(gameObject, baseScale * pulseScale, pulseDuration)
                .setEase(LeanTweenType.easeInOutSine)
                .setLoopPingPong()
                .setIgnoreTimeScale(useUnscaledTime).id;
        }

        private void CancelLoops()
        {
            if (pulseId >= 0) LeanTween.cancel(pulseId);
            pulseId = -1;
        }

        private void TriggerFlash()
        {
            LeanTween.value(gameObject, 1f, 0f, flashDuration)
                .setEase(LeanTweenType.easeOutQuad)
                .setOnUpdate((float f) => flash = f)
                .setIgnoreTimeScale(useUnscaledTime);
        }

        private string FormatNumber(float v)
        {
            string s = prefix + v.ToString(numberFormat) + suffix;
            if (monospaceEm > 0f) s = "<mspace=" + monospaceEm.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "em>" + s + "</mspace>";
            return s;
        }

        private void ResetState()
        {
            masterAlpha = 0f;
            flash = 0f;
            waveWeight = 0f;
            transform.localScale = Vector3.zero;
            transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, startRotation);
            tmp.color = Color.white; // real colors are written per-vertex in LateUpdate
            if (countUp) tmp.text = FormatNumber(startValue);
        }

        // Outline + soft drop shadow so the text reads on any background.
        private void ApplyMaterialLook()
        {
            if (useOutline)
            {
                tmp.outlineWidth = outlineWidth;
                tmp.outlineColor = outlineColor;
            }
            else
            {
                tmp.outlineWidth = 0f;
            }

            if (useShadow)
            {
                Material m = tmp.fontMaterial; // per-object instance
                m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                m.SetColor(ShaderUtilities.ID_UnderlayColor, shadowColor);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, shadowOffset);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -shadowOffset);
                m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, shadowSoftness);
                tmp.UpdateMeshPadding();
            }
        }

        // Per-letter gradient, light sweep, flash and wave. All done on the TMP mesh.
        private void LateUpdate()
        {
            if (!animating || tmp == null) return;
            if (string.IsNullOrEmpty(tmp.text)) return;

            tmp.ForceMeshUpdate();
            TMP_TextInfo info = tmp.textInfo;
            int count = info.characterCount;
            if (count == 0) return;

            float t = Now - animStart;

            // sweep position: runs 0..1 across the text, then pauses
            float cycle = Mathf.Max(0.01f, sweepDuration + sweepPause);
            float p = (t % cycle) / Mathf.Max(0.01f, sweepDuration);
            bool sweeping = p <= 1f;
            float sweepPos = Mathf.Lerp(-sweepWidth, 1f + sweepWidth, Mathf.Clamp01(p));

            Bounds b = tmp.textBounds;
            float minX = b.min.x;
            float width = Mathf.Max(0.0001f, b.size.x);
            float waveAmp = useWave ? waveHeight * tmp.fontSize * waveWeight : 0f;

            for (int i = 0; i < count; i++)
            {
                TMP_CharacterInfo ci = info.characterInfo[i];
                if (!ci.isVisible) continue;

                int mi = ci.materialReferenceIndex;
                int vi = ci.vertexIndex;
                Vector3[] verts = info.meshInfo[mi].vertices;
                Color32[] cols = info.meshInfo[mi].colors32;

                // wave
                if (waveAmp > 0f)
                {
                    float off = Mathf.Sin(t * waveSpeed - i * waveSpacing) * waveAmp;
                    Vector3 o = new Vector3(0f, off, 0f);
                    verts[vi] += o; verts[vi + 1] += o; verts[vi + 2] += o; verts[vi + 3] += o;
                }

                // sweep highlight strength for this letter
                float nx = (((ci.bottomLeft.x + ci.topRight.x) * 0.5f) - minX) / width;
                float h = 0f;
                if (sweeping)
                {
                    h = Mathf.Clamp01(1f - Mathf.Abs(nx - sweepPos) / sweepWidth);
                    h = h * h * (3f - 2f * h) * sweepStrength;
                }

                // vertices: 0 = bottom-left, 1 = top-left, 2 = top-right, 3 = bottom-right
                for (int j = 0; j < 4; j++)
                {
                    bool top = (j == 1 || j == 2);
                    Color c = top ? topColor : bottomColor;
                    c = Color.Lerp(c, sweepColor, h);
                    c = Color.Lerp(c, Color.white, flash * 0.85f);
                    c.a = masterAlpha;
                    cols[vi + j] = c;
                }
            }

            tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }
    }
}
