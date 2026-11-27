using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>Builds the uGUI hierarchy for one seat's panel and wires it into a <see cref="PlayerPanelView"/>.</summary>
    public static class PlayerPanelBuilder
    {
        private static readonly Color IdleBlue = new Color32(92, 115, 221, 255);

        public static PlayerPanelView Build(PlayerStatusUIGenerator style, int slot, Transform parent, float elementHeight)
        {
            RectTransform box = UiFactory.Child("PlayerStatus_" + slot, parent);
            var layout = box.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = elementHeight;
            layout.flexibleWidth = 1;

            var view = box.gameObject.AddComponent<PlayerPanelView>();
            view.Style = style;

            BuildBackground(style, box);
            BuildHeader(style, view, box, slot);
            BuildInfoPanel(style, view, box);
            view.DisabledOverlay = BuildOverlay("DisabledOverlay", box, style.disabledOverlayColor, style.disabledOverlaySprite,
                style.disabledOverlayMaterial, style.disabledLabel, 30, style, style.disabledFadeDuration);
            view.InsufficientOverlay = BuildOverlay("InsufficientOverlay", box, style.insufficientOverlayColor, style.insufficientOverlaySprite,
                style.insufficientOverlayMaterial, style.insufficientLabel, 26, style, style.insufficientFadeDuration);
            BuildLivePrompt(style, box, slot);

            view.FloatingTextParent = view.Header.transform;
            view.Bind(slot);
            return view;
        }

        private static void BuildBackground(PlayerStatusUIGenerator style, RectTransform box)
        {
            RectTransform bg = UiFactory.Child("Background", box);
            UiFactory.Stretch(bg);
            Image img = UiFactory.AddImage(bg, style.backgroundImageSprite != null ? Color.white : new Color(0.2f, 0.2f, 0.2f, 1f),
                style.backgroundImageSprite, style.glowMaterial);
            img.raycastTarget = true;
        }

        private static void BuildHeader(PlayerStatusUIGenerator style, PlayerPanelView view, RectTransform box, int slot)
        {
            RectTransform header = UiFactory.Child("Header", box);
            header.anchorMin = new Vector2(0, 0.5f);
            header.anchorMax = new Vector2(1, 1);
            header.offsetMin = header.offsetMax = Vector2.zero;

            // The original header tinted its (optional) background sprite with the status colour.
            Image headerBg = UiFactory.AddImage(header, IdleBlue, style.backgroundImageSprite);
            view.Header = header.gameObject.AddComponent<HeaderAnimator>();
            view.Header.Init(headerBg, IdleBlue, style.backgroundAnimationDuration);

            // Number circle with the seat number and the "auto" marker
            RectTransform circle = UiFactory.Child("NumberCircle", header);
            circle.anchorMin = circle.anchorMax = new Vector2(0, 0.5f);
            circle.pivot = new Vector2(0.5f, 0.5f);
            circle.sizeDelta = new Vector2(60, 60);
            circle.anchoredPosition = new Vector2(30, 0);
            UiFactory.AddImage(circle, PlayerColor(slot), style.numberBackgroundImageSprite);

            RectTransform number = UiFactory.Child("NumberText", circle);
            UiFactory.Stretch(number);
            UiFactory.AddText(number, $"<b>{slot}</b>", 36, Color.white, style.numberFont, outline: 0.2f);

            RectTransform auto = UiFactory.Child("AutoText", circle);
            UiFactory.Stretch(auto, new Vector2(0.1f, 0.01f), new Vector2(0.9f, 0.35f));
            view.AutoText = UiFactory.AddText(auto, "", 18, Color.yellow, style.numberFont);

            // Status text with its own material instance so the glow pulse does not bleed into other labels
            RectTransform status = UiFactory.Child("StatusText", header);
            status.anchorMin = Vector2.zero;
            status.anchorMax = Vector2.one;
            status.offsetMin = new Vector2(60, 0);
            status.offsetMax = Vector2.zero;
            view.StatusText = UiFactory.AddText(status, "<b></b>", 38, Color.white, style.statusFont);
            var fontMaterial = new Material(view.StatusText.font.material);
            view.StatusText.fontMaterial = fontMaterial;
            view.StatusText.fontSharedMaterial = fontMaterial;
            var glow = status.gameObject.AddComponent<GlowPulseEffect>();
            glow.textMesh = view.StatusText;
        }

        private static void BuildInfoPanel(PlayerStatusUIGenerator style, PlayerPanelView view, RectTransform box)
        {
            RectTransform info = UiFactory.Child("InfoPanel", box);
            UiFactory.Stretch(info, Vector2.zero, new Vector2(1f, 0.5f));
            UiFactory.AddImage(info, new Color(0.3686f, 0.3137f, 0.5255f, 1f));

            var row = info.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 10f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlHeight = row.childControlWidth = true;
            row.childForceExpandHeight = row.childForceExpandWidth = true;

            TextMeshProUGUI balanceText = BuildInfoCell("BALANCE", info, style.valuesFont, style.labelsFont);
            view.Balance = balanceText.gameObject.AddComponent<AnimatedNumberText>();
            view.Balance.Init(balanceText, Color.white, style.balanceIncreaseColor, style.balanceDecreaseColor, style.balanceTweenDuration);

            view.PlayLevelValue = BuildInfoCell("PLAY LEVEL", info, style.valuesFont, style.labelsFont);
        }

        private static TextMeshProUGUI BuildInfoCell(string label, Transform parent, TMP_FontAsset valueFont, TMP_FontAsset labelFont)
        {
            RectTransform cell = UiFactory.Child(label + "Cell", parent);
            var vertical = cell.gameObject.AddComponent<VerticalLayoutGroup>();
            vertical.childAlignment = TextAnchor.MiddleCenter;
            vertical.childControlHeight = vertical.childControlWidth = true;
            vertical.childForceExpandHeight = vertical.childForceExpandWidth = true;
            cell.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            RectTransform caption = UiFactory.Child(label + "Text", cell);
            UiFactory.AddText(caption, label, 18, Color.white, labelFont);

            RectTransform container = UiFactory.Child(label + "ValueContainer", cell);
            UiFactory.AddImage(container, new Color(0.2f, 0.2f, 0.4f, 1f));
            var padded = container.gameObject.AddComponent<VerticalLayoutGroup>();
            padded.padding = new RectOffset(2, 2, 2, 2);
            container.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform valueRect = UiFactory.Child(label + "Value", container);
            UiFactory.Stretch(valueRect);
            TextMeshProUGUI value = UiFactory.AddText(valueRect, "<b>0.00</b>", 24, Color.white, valueFont);
            valueRect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return value;
        }

        private static FadeOverlay BuildOverlay(string name, RectTransform box, Color color, Sprite sprite, Material material,
            string label, float fontSize, PlayerStatusUIGenerator style, float fadeSeconds)
        {
            RectTransform root = UiFactory.Child(name, box);
            UiFactory.Stretch(root);
            Image bg = UiFactory.AddImage(root, color, sprite, material, raycast: true);
            if (sprite != null) bg.type = Image.Type.Sliced;
            root.gameObject.AddComponent<CanvasGroup>();
            var overlay = root.gameObject.AddComponent<FadeOverlay>();
            overlay.Configure(fadeSeconds);

            RectTransform text = UiFactory.Child(name + "Text", root);
            UiFactory.Stretch(text, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f));
            TextMeshProUGUI tmp = UiFactory.AddText(text, $"<b>{label}</b>", fontSize, Color.red, style.statusFont, outline: 0.2f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return overlay;
        }

        private static void BuildLivePrompt(PlayerStatusUIGenerator style, RectTransform box, int slot)
        {
            LiveBetPromptStyle look = style.liveBetStyle != null ? style.liveBetStyle : LiveBetPromptStyle.Fallback();

            // Sits on the top edge of the panel, growing upward, so it reads as "on top of the mouse".
            RectTransform chip = UiFactory.Child("LiveBetPrompt", box);
            chip.anchorMin = new Vector2(look.anchorMinX, 1f);
            chip.anchorMax = new Vector2(look.anchorMaxX, 1f);
            chip.pivot = new Vector2(0.5f, 0f);
            chip.sizeDelta = new Vector2(0f, look.height);
            chip.anchoredPosition = new Vector2(0f, look.offsetY);

            var parts = new LiveBetPrompt.Parts
            {
                group = chip.gameObject.AddComponent<CanvasGroup>(),
                defaultTitleFont = style.statusFont,
                defaultSubtitleFont = style.labelsFont,
            };
            parts.group.blocksRaycasts = false;
            parts.group.interactable = false;

            // Back to front: background, overlay (border/shine), icon, texts.
            RectTransform bg = UiFactory.Child("Background", chip);
            UiFactory.Stretch(bg);
            parts.background = UiFactory.AddImage(bg, Color.white);

            RectTransform overlay = UiFactory.Child("Overlay", chip);
            UiFactory.Stretch(overlay);
            parts.overlay = UiFactory.AddImage(overlay, Color.clear);

            parts.iconRect = UiFactory.Child("Icon", chip);
            parts.iconRect.anchorMin = parts.iconRect.anchorMax = new Vector2(0f, 0.5f);
            parts.iconRect.pivot = new Vector2(0f, 0.5f);
            parts.icon = UiFactory.AddImage(parts.iconRect, Color.clear);

            parts.titleRect = UiFactory.Child("Title", chip);
            parts.title = UiFactory.AddText(parts.titleRect, "", 26, Color.black, style.statusFont);
            parts.subtitleRect = UiFactory.Child("Subtitle", chip);
            parts.subtitle = UiFactory.AddText(parts.subtitleRect, "", 15, Color.black, style.labelsFont);

            chip.gameObject.AddComponent<LiveBetPrompt>().Init(slot, look, parts);
        }

        public static Color PlayerColor(int number)
        {
            Color32[] colors =
            {
                new Color32(112, 188, 255, 255), new Color32(255, 139, 134, 255), new Color32(126, 209, 158, 255),
                new Color32(180, 180, 180, 255), new Color32(231, 212, 93, 255), new Color32(192, 123, 255, 255),
                new Color32(255, 136, 63, 255), new Color32(147, 147, 147, 255)
            };
            return colors[(number - 1) % colors.Length];
        }
    }
}
