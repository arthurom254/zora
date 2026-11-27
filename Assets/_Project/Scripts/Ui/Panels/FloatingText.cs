using TMPro;
using UnityEngine;

namespace Slingtone
{
    /// <summary>A label that rises, pulses and fades out, then destroys itself. Fire and forget - instances never interfere.</summary>
    public class FloatingText : MonoBehaviour
    {
        private TextMeshProUGUI _label;
        private RectTransform _rect;
        private Vector2 _from, _to;
        private float _duration, _age;

        public static FloatingText Spawn(Transform parent, string text, float seconds, float rise, TMPro.TMP_FontAsset font)
        {
            RectTransform rt = UiFactory.Child("TransactionText", parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(200f, 80f);

            TextMeshProUGUI tmp = UiFactory.AddText(rt, text, 32f, Color.white, font, outline: 0.25f);
            FloatingText ft = rt.gameObject.AddComponent<FloatingText>();
            ft._label = tmp;
            ft._rect = rt;
            ft._from = Vector2.zero;
            ft._to = new Vector2(0f, rise);
            ft._duration = Mathf.Max(0.1f, seconds);
            return ft;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float p = Mathf.Clamp01(_age / _duration);

            float alpha = p < 0.2f ? p / 0.2f : p > 0.8f ? 1f - (p - 0.8f) / 0.2f : 1f;
            _label.alpha = alpha;

            float scale = 1f + 0.2f * Mathf.Sin(p * _duration * 4f);
            _rect.localScale = new Vector3(scale, scale, 1f);
            _rect.anchoredPosition = Vector2.Lerp(_from, _to, Mathf.SmoothStep(0f, 1f, p));

            if (p >= 1f) Destroy(gameObject);
        }
    }
}
