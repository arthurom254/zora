using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>
    /// The chip on top of a seat's panel for live betting.
    ///   Prompt  - the seat could join the running round right now.
    ///   Pending - the request is on its way to the server.
    ///   Live    - the seat joined late: shows its multiplier (current multiplier minus the odd it joined at).
    /// The face is derived from player + game state every frame (<see cref="LiveBetRules"/>), so it cannot drift out of
    /// sync. Looks come entirely from a <see cref="LiveBetPromptStyle"/>; this class only decides what to show.
    /// </summary>
    public class LiveBetPrompt : MonoBehaviour
    {
        /// <summary>The child objects the builder creates; kept together so Init stays readable.</summary>
        public class Parts
        {
            public CanvasGroup group;
            public Image background, overlay, icon;
            public RectTransform iconRect, titleRect, subtitleRect;
            public TextMeshProUGUI title, subtitle;
            public TMP_FontAsset defaultTitleFont, defaultSubtitleFont;
        }

        private int _slot;
        private LiveBetPromptStyle _style;
        private Parts _p;
        private RectTransform _rect;

        private LiveBetPromptMode _mode = LiveBetPromptMode.Hidden;
        private LiveBetPromptMode _lastFace = LiveBetPromptMode.Prompt;
        private string _lastTitle, _lastSubtitle;

        // Displayed (blended) colours; they ease toward the current face's colours.
        private Color _bg, _overlay, _iconCol, _titleCol, _subCol;
        private bool _colorsInit;

        public void Init(int slot, LiveBetPromptStyle style, Parts parts)
        {
            _slot = slot;
            _style = style != null ? style : LiveBetPromptStyle.Fallback();
            _p = parts;
            _rect = (RectTransform)transform;
            _p.group.alpha = 0f;
        }

        private void Update()
        {
            if (_p == null) return;

            Player player = StateManager.GetPlayer(_slot);
            LiveBetPromptMode wanted = Decide(player);

            if (wanted != _mode)
            {
                _mode = wanted;
                if (wanted != LiveBetPromptMode.Hidden)
                {
                    _lastFace = wanted;
                    ApplyFaceStatics(_style.For(wanted));
                    _lastTitle = _lastSubtitle = null;
                }
            }

            LiveBetPromptMode face = _mode == LiveBetPromptMode.Hidden ? _lastFace : _mode;
            LiveBetPromptStyle.ModeStyle s = _style.For(face);

            if (_mode != LiveBetPromptMode.Hidden) WriteText(player, s);
            BlendColors(s);

            float goal = _mode == LiveBetPromptMode.Hidden ? 0f : 1f;
            _p.group.alpha = Mathf.MoveTowards(_p.group.alpha, goal, Time.deltaTime / Mathf.Max(0.01f, _style.fadeSeconds));

            float pop = Mathf.Lerp(_style.popFromScale, 1f, _p.group.alpha);
            float breathe = 1f + s.pulseAmount * Mathf.Sin(Time.time * s.pulseSpeed);
            _rect.localScale = Vector3.one * (pop * breathe);
        }

        private static LiveBetPromptMode Decide(Player player)
        {
            if (player == null || !player.DeviceConnected) return LiveBetPromptMode.Hidden;
            if (player.liveBetActive && player.betStatus == PlayerBetStatusEnum.BETTING) return LiveBetPromptMode.Live;
            if (player.liveBetPending) return LiveBetPromptMode.Pending;

            return LiveBetRules.CanJoin(player, GameConfig.Status, GameConfig.CurrentMultiplier, GameConfig.MaxLiveOdd, GameConfig.BlackHoleActive)
                ? LiveBetPromptMode.Prompt
                : LiveBetPromptMode.Hidden;
        }

        /// <summary>Everything that changes only when the face changes (sprites, fonts, sizes, layout), not every frame.</summary>
        private void ApplyFaceStatics(LiveBetPromptStyle.ModeStyle s)
        {
            Setup(_p.background, s.background, s.backgroundType, s.backgroundMaterial);
            Setup(_p.overlay, s.overlay, s.overlayType, s.overlayMaterial);
            Setup(_p.icon, s.icon, Image.Type.Simple, null);
            _p.icon.preserveAspect = true;

            bool hasIcon = s.icon != null;
            Vector4 pad = _style.padding;
            float left = pad.x + (hasIcon ? s.iconSize + 6f : 0f);
            _p.iconRect.sizeDelta = new Vector2(s.iconSize, s.iconSize);
            _p.iconRect.anchoredPosition = new Vector2(pad.x, 0f);
            SetTextRect(_p.titleRect, left, pad.z, _style.titleHeightFraction, 1f, pad);
            SetTextRect(_p.subtitleRect, left, pad.z, 0f, _style.titleHeightFraction, pad);

            ApplyText(_p.title, s.titleFont != null ? s.titleFont : _p.defaultTitleFont, s.titleMaterial, s.titleSize, s.titleFontStyle,
                s.titleOutlineWidth, s.titleOutlineColor);
            ApplyText(_p.subtitle, s.subtitleFont != null ? s.subtitleFont : _p.defaultSubtitleFont, s.subtitleMaterial, s.subtitleSize,
                s.subtitleFontStyle, s.subtitleOutlineWidth, s.subtitleOutlineColor);
        }

        private static void Setup(Image img, Sprite sprite, Image.Type type, Material material)
        {
            img.sprite = sprite;
            img.type = sprite != null ? type : Image.Type.Simple;
            img.material = material; // null restores the default UI material
            img.enabled = true;
        }

        private static void SetTextRect(RectTransform rt, float left, float right, float yMin, float yMax, Vector4 pad)
        {
            rt.anchorMin = new Vector2(0f, yMin);
            rt.anchorMax = new Vector2(1f, yMax);
            rt.offsetMin = new Vector2(left, yMin <= 0f ? pad.y : 0f);
            rt.offsetMax = new Vector2(-right, yMax >= 1f ? -pad.w : 0f);
        }

        private static void ApplyText(TextMeshProUGUI tmp, TMP_FontAsset font, Material material, float size, FontStyles style,
            float outlineWidth, Color outlineColor)
        {
            if (font != null && tmp.font != font) tmp.font = font;
            if (material != null) tmp.fontSharedMaterial = material;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            if (outlineWidth > 0f)
            {
                tmp.outlineWidth = outlineWidth;
                tmp.outlineColor = outlineColor;
            }
            else if (material == null)
            {
                tmp.outlineWidth = 0f;
            }
        }

        private void BlendColors(LiveBetPromptStyle.ModeStyle s)
        {
            Color bg = s.backgroundColor, ov = s.overlay != null ? s.overlayColor : Clear(s.overlayColor);
            Color ic = s.icon != null ? s.iconColor : Clear(s.iconColor);

            if (!_colorsInit)
            {
                _bg = bg; _overlay = ov; _iconCol = ic; _titleCol = s.titleColor; _subCol = s.subtitleColor;
                _colorsInit = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, _style.colorBlendSeconds));
                _bg = Color.Lerp(_bg, bg, k);
                _overlay = Color.Lerp(_overlay, ov, k);
                _iconCol = Color.Lerp(_iconCol, ic, k);
                _titleCol = Color.Lerp(_titleCol, s.titleColor, k);
                _subCol = Color.Lerp(_subCol, s.subtitleColor, k);
            }

            _p.background.color = _bg;
            _p.overlay.color = _overlay;
            _p.icon.color = _iconCol;
            _p.title.color = _titleCol;
            _p.subtitle.color = _subCol;
        }

        private static Color Clear(Color c) { c.a = 0f; return c; }

        private void WriteText(Player player, LiveBetPromptStyle.ModeStyle s)
        {
            string title = Fill(s.titleFormat, player);
            string subtitle = Fill(s.subtitleFormat, player);

            if (title != _lastTitle) { _lastTitle = title; _p.title.text = title; }
            if (subtitle != _lastSubtitle) { _lastSubtitle = subtitle; _p.subtitle.text = subtitle; }
        }

        /// <summary>Replaces {level} {odd} {stake} {multiplier} in a format string.</summary>
        private static string Fill(string format, Player player)
        {
            if (string.IsNullOrEmpty(format)) return string.Empty;
            return format
                .Replace("{level}", Numeric.Format(player.playerPlayLevel, "0.##"))
                .Replace("{odd}", Numeric.Format(player.liveStartOdd))
                .Replace("{stake}", Numeric.Format(player.liveStake, "0.##"))
                .Replace("{multiplier}", Numeric.Format(player.LiveMultiplier(GameConfig.CurrentMultiplier)));
        }
    }
}
