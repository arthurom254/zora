using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>Tiny helpers for building uGUI hierarchies from code.</summary>
    public static class UiFactory
    {
        public static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, Vector2? min = null, Vector2? max = null)
        {
            rt.anchorMin = min ?? Vector2.zero;
            rt.anchorMax = max ?? Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static Image AddImage(RectTransform rt, Color color, Sprite sprite = null, Material material = null, bool raycast = false)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = raycast;
            if (material != null) img.material = material;
            return img;
        }

        public static TextMeshProUGUI AddText(RectTransform rt, string text, float size, Color color, TMP_FontAsset font = null,
            TextAlignmentOptions align = TextAlignmentOptions.Center, float outline = 0f)
        {
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            if (outline > 0f)
            {
                tmp.outlineWidth = outline;
                tmp.outlineColor = Color.black;
            }
            return tmp;
        }
    }
}
