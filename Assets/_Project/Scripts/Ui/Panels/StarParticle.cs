using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>One star of the win burst: flies outward, spins, fades, destroys itself. Driven by Update, no tweens to cancel.</summary>
    public class StarParticle : MonoBehaviour
    {
        private RectTransform _rect;
        private Image _image;
        private Vector2 _end;
        private float _spin, _duration, _age;

        public static void Spawn(Transform parent, Sprite sprite, Vector2 end, float size, float spinDegrees, float duration)
        {
            RectTransform rt = UiFactory.Child("Star", parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            Image img = UiFactory.AddImage(rt, new Color(1f, 0.95f, 0.3f, 1f), sprite);
            var star = rt.gameObject.AddComponent<StarParticle>();
            star._rect = rt;
            star._image = img;
            star._end = end;
            star._spin = spinDegrees;
            star._duration = Mathf.Max(0.1f, duration);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float p = Mathf.Clamp01(_age / _duration);

            _rect.anchoredPosition = Vector2.Lerp(Vector2.zero, _end, p);
            _rect.localRotation = Quaternion.Euler(0f, 0f, _spin * p);

            Color c = _image.color;
            c.a = p < 0.65f ? 1f : 1f - (p - 0.65f) / 0.35f;
            _image.color = c;

            if (p >= 1f) Destroy(gameObject);
        }
    }
}
