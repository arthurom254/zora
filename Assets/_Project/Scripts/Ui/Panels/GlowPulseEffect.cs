using UnityEngine;
using TMPro;

namespace Slingtone
{
    /// <summary>
    /// Pulses a TMP text's color / outline using LeanTween instead of a manual coroutine.
    /// Attach to any TextMeshProUGUI you want to breathe with a glow.
    /// </summary>
    public class GlowPulseEffect : MonoBehaviour
    {
        public TextMeshProUGUI textMesh;

        [Header("Pulse Settings")]
        public float pulseSpeed = 2.0f;          // full up+down cycles per second-ish (1/pulseSpeed = half-cycle duration)
        [Range(0f, 1f)] public float glowBlend = 0.3f; // how far the base color shifts toward glowColor
        public Color glowColor = new Color(0.2f, 0.6f, 1f);
        public float minOutline = 0.2f;
        public float maxOutline = 0.4f;
        public float minOutlineAlpha = 0.6f;
        public float maxOutlineAlpha = 0.9f;

        private Color baseColor;
        private int loopId = -1;

        void Start()
        {
            if (textMesh == null)
                textMesh = GetComponent<TextMeshProUGUI>();

            if (textMesh == null) return;

            baseColor = textMesh.color;

            Material mat = new Material(textMesh.font.material);
            textMesh.fontMaterial = mat;
            textMesh.fontSharedMaterial = mat;

            textMesh.outlineWidth = minOutline;
            textMesh.outlineColor = new Color(0.4f, 0.7f, 1f, minOutlineAlpha);

            StartPulse();
        }

        public void StartPulse()
        {
            StopPulse();

            float halfDuration = 1f / Mathf.Max(0.01f, pulseSpeed);

            // Drive a single 0->1 float with LeanTween and read it every frame via onUpdate,
            // ping-ponging forever with loopType.
            loopId = LeanTween.value(gameObject, 0f, 1f, halfDuration)
                .setOnUpdate((float t) =>
                {
                    if (textMesh == null) return;

                    Color newColor = Color.Lerp(baseColor, glowColor, t * glowBlend);
                    textMesh.color = newColor;

                    textMesh.outlineWidth = Mathf.Lerp(minOutline, maxOutline, t);
                    textMesh.outlineColor = new Color(glowColor.r, glowColor.g, glowColor.b,
                                                       Mathf.Lerp(minOutlineAlpha, maxOutlineAlpha, t));
                })
                .setEaseInOutSine()
                .setLoopPingPong()
                .uniqueId;
        }

        public void StopPulse()
        {
            if (loopId != -1)
            {
                LeanTween.cancel(loopId);
                loopId = -1;
            }
        }

        void OnDestroy()
        {
            StopPulse();
        }
    }
}
