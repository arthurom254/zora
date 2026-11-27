using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Slingtone
{
    [RequireComponent(typeof(RectTransform))]
    public class FeedEntryUI : MonoBehaviour
    {
        public Image iconImage;
        public TMP_Text statusText;
        public TMP_Text amountText;
        public TMP_Text playerText;

        [HideInInspector] public bool isWin;
        [HideInInspector] public RectTransform rect;
        [HideInInspector] public CanvasGroup canvasGroup;

        void Awake()
        {
            rect = transform as RectTransform;
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        public void ApplyFont(TMP_FontAsset font)
        {
            if (font == null) return;
            if (statusText) statusText.font = font;
            if (amountText) amountText.font = font;
            if (playerText) playerText.font = font;
        }

        public void SetAsPlay(Sprite playIcon, Color playColor, string playerName, float amount)
        {
            isWin = false;
            if (iconImage) iconImage.sprite = playIcon;
            if (statusText) { statusText.text = "Play"; statusText.color = playColor; }
            if (amountText) { amountText.text = amount.ToString("0.00"); amountText.color = playColor; }
            if (playerText) playerText.text = playerName;
        }

        public void ConvertToWin(Sprite winIcon, Color winColor)
        {
            isWin = true;
            if (iconImage) iconImage.sprite = winIcon;
            if (statusText) { statusText.text = "Win!"; statusText.color = winColor; }
            if (amountText) amountText.color = winColor;
        }
    }
}
