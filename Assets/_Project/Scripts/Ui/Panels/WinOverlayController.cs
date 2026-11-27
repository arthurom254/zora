using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    public class WinOverlayController : MonoBehaviour
    {

        [Header("References")]
        public PlayerStatusUIGenerator uiGenerator;

        [Header("Chip Appearance")]
        [Tooltip("Fallback flat-fill color used ONLY when no Chip Panel Sprite is assigned below.")]
        public Color chipBackgroundColor = new Color(0.05f, 0.05f, 0.05f, 0.92f);
        public Color multiplierColor = new Color(1f, 0.85f, 0.1f, 1f);
        public Color winningColor = new Color(0.3f, 1f, 0.45f, 1f);
        [Tooltip("Tint applied to the chip panels on a LOSE result.")]
        public Color loseColor = new Color(1f, 0.35f, 0.35f, 1f);
        public TMP_FontAsset overlayFont;

        [Header("Chip Panel Artwork (assign in Inspector)")]
        [Tooltip("Artwork used for the chip's background. The SAME sprite is drawn on the left half " +
                 "and mirrored on the right half, so one piece of art forms a symmetric shape with a " +
                 "natural seam down the middle -- no flat background fill needed. If left empty, a " +
                 "flat 'chipBackgroundColor' fill + thin divider line is used instead.")]
        public Sprite chipPanelSprite;
        [Tooltip("Optional material applied to both chip panel halves (e.g. a glow/blend shader).")]
        public Material chipPanelMaterial;

        [Header("Materials (blend with color + UI image)")]
        [Tooltip("Applied to the chip panels when showing a WIN.")]
        public Material winMaterial;
        [Tooltip("Applied to the chip panels when showing a LOSE (e.g. for a 'you lost' badge variant).")]
        public Material loseMaterial;

        [Tooltip("Height of the chip in UI pixels.")]
        public float chipHeight = 36f;

        [Tooltip("How far the chip overlaps the TOP of the box (positive = upward). " +
                 "Set to half chipHeight to sit exactly centred on the top edge.")]
        public float chipVerticalOffset = 18f;

        [Header("Layout")]
        [Range(0f, 0.9f)]
        [Tooltip("Fraction of the box's width (from the left) left empty for the mouse/pointer UI. " +
                 "0.25 = the chip only occupies the right 75% of the box.")]
        public float leftReservedFraction = 0.25f;

        [Header("Star Animation")]
        public Sprite starSprite;
        [Range(4, 55)] public int starCount = 6;
        public float starAnimationDuration = 1.0f;
        public float starRotationSpeed = 200f;
        public float starBurstRadius = 50f;

        [Header("Reveal Animation")]
        public float revealDuration = 0.3f;
        public LeanTweenType revealEase = LeanTweenType.easeOutBack;
        [Tooltip("How small the chip starts before popping to full size, for the 'emerging from " +
                 "behind' feel.")]
        [Range(0.1f, 1f)] public float revealStartScale = 0.7f;

        [Header("Auto-hide")]
        public float autoHideDelay = 5f;

        [Header("Keyboard Demo")]
        public bool enableKeyboardDemo = true;
        public int demoPlayerNumber = 1;
        public KeyCode demoKey = KeyCode.T;
        private const bool IsWin = true; // the server only sends winning chips today
        private AviatorWebSocketClient _server;

        private readonly Dictionary<int, WinChip> _chips = new Dictionary<int, WinChip>();

        private void Start()
        {
            if (uiGenerator == null)
                uiGenerator = GetComponent<PlayerStatusUIGenerator>();

            if (uiGenerator == null)
            {
                Debug.LogError("[WinOverlayController] No PlayerStatusUIGenerator found.");
                return;
            }

            _server = MonoSingleton<AviatorWebSocketClient>.instance;
            if (_server != null) _server.NotifyPlayer += OnNotifyPlayer;
        }

        private void OnDisable()
        {
            if (_server != null) _server.NotifyPlayer -= OnNotifyPlayer;
        }

        private void OnNotifyPlayer(string playerId, string left, string right)
        {
            Player player = StateManager.GetPlayerByPlayerId(playerId);
            if (player == null) return;
            ShowWinChip(player.slot, left, right, "", IsWin);
        }

        public void ShowWinChip(int playerNumber, string multiplier, string winning, string currency = "KES", bool isWin = true)
        {
            WinChip chip = GetOrBuildChip(playerNumber);
            if (chip == null) return;
            chip.Show(multiplier, winning, isWin ? winningColor : loseColor, isWin ? winMaterial : loseMaterial, autoHideDelay);
        }

        public void HideWinChip(int playerNumber)
        {
            if (_chips.TryGetValue(playerNumber, out WinChip chip) && chip != null) chip.Hide();
        }

        public void ToggleWinChip(int playerNumber, string multiplier = "0", string winning = "0", string currency = "", bool isWin = true) =>
            ShowWinChip(playerNumber, multiplier, winning, currency, isWin);

        private WinChip GetOrBuildChip(int playerNumber)
        {
            if (_chips.TryGetValue(playerNumber, out WinChip existing) && existing != null) return existing;

            PlayerPanelView view = uiGenerator != null ? uiGenerator.GetView(playerNumber) : null;
            if (view == null)
            {
                Debug.LogWarning($"[WinOverlayController] PlayerStatus_{playerNumber} not found.");
                return null;
            }

            WinChip chip = BuildChip(view.transform);
            _chips[playerNumber] = chip;
            return chip;
        }

        private WinChip BuildChip(Transform box)
        {
            RectTransform root = UiFactory.Child("WinChip", box);
            root.SetSiblingIndex(1);
            root.anchorMin = new Vector2(leftReservedFraction, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(0f, chipHeight);
            root.anchoredPosition = new Vector2(0f, chipVerticalOffset);

            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;
            UiFactory.AddImage(root, new Color(0f, 0f, 0f, 0f), raycast: true);

            Image left, right;
            if (chipPanelSprite != null)
            {
                left = AddHalf(root, "LeftPanel", 0f, 0.5f, chipPanelSprite, mirrored: false);
                right = AddHalf(root, "RightPanel", 0.5f, 1f, chipPanelSprite, mirrored: true);
            }
            else
            {
                RectTransform leftRect = UiFactory.Child("LeftPanel", root);
                UiFactory.Stretch(leftRect);
                left = UiFactory.AddImage(leftRect, chipBackgroundColor, material: chipPanelMaterial);

                RectTransform rightRect = UiFactory.Child("RightPanel", root);
                UiFactory.Stretch(rightRect);
                right = UiFactory.AddImage(rightRect, new Color(0f, 0f, 0f, 0f));

                RectTransform divider = UiFactory.Child("Divider", root);
                UiFactory.Stretch(divider, new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.9f));
                divider.sizeDelta = new Vector2(1f, 0f);
                UiFactory.AddImage(divider, new Color(1f, 1f, 1f, 0.15f));
            }

            TextMeshProUGUI multiplier = AddLabel(root, "MultiplierText", "<b>10.00</b>", multiplierColor,
                new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(4f, 0f), new Vector2(-2f, 0f));
            TextMeshProUGUI winning = AddLabel(root, "WinningText", "<b>KES 100.00</b>", winningColor,
                new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(2f, 0f), new Vector2(-4f, 0f));

            var chip = root.gameObject.AddComponent<WinChip>();
            chip.Init(group, multiplier, winning, left, right, revealDuration, revealStartScale, chipHeight, chipVerticalOffset, PlayStarBurst);
            return chip;
        }

        private Image AddHalf(RectTransform parent, string name, float xMin, float xMax, Sprite sprite, bool mirrored)
        {
            RectTransform rt = UiFactory.Child(name, parent);
            UiFactory.Stretch(rt, new Vector2(xMin, 0f), new Vector2(xMax, 1f));
            if (mirrored) rt.localScale = new Vector3(-1f, 1f, 1f);
            return UiFactory.AddImage(rt, Color.white, sprite, chipPanelMaterial);
        }

        private TextMeshProUGUI AddLabel(RectTransform parent, string name, string text, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rt = UiFactory.Child(name, parent);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            TextMeshProUGUI tmp = UiFactory.AddText(rt, text, 22f, color, overlayFont, outline: 0.2f);
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            return tmp;
        }

        private void PlayStarBurst(Transform chipRoot)
        {
            if (starSprite == null) return;

            for (int i = 0; i < starCount; i++)
            {
                float angle = (360f / starCount) * i + Random.Range(-20f, 20f);
                float distance = Random.Range(0.6f, 1f) * starBurstRadius;
                var direction = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

                StarParticle.Spawn(chipRoot, starSprite, direction * distance, Random.Range(12f, 22f),
                    Random.Range(-starRotationSpeed, starRotationSpeed) * starAnimationDuration, starAnimationDuration);
            }
        }
    }
}
