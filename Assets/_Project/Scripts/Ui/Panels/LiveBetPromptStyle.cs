using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>Which of the three faces the live-bet chip is showing.</summary>
    public enum LiveBetPromptMode { Hidden, Prompt, Pending, Live }

    /// <summary>
    /// Everything about how the "join live bet" chip looks, as data. Create one with
    /// Assets > Create > Slingtone > Live Bet Prompt Style, tweak it in the inspector, then either drag it onto
    /// <c>PlayerStatusUIGenerator.liveBetStyle</c> or save it as <c>Resources/LiveBetPromptStyle</c>.
    /// With no asset the built-in defaults below are used, so nothing has to be set up for it to work.
    /// </summary>
    [CreateAssetMenu(menuName = "Slingtone/Live Bet Prompt Style", fileName = "LiveBetPromptStyle")]
    public class LiveBetPromptStyle : ScriptableObject
    {
        public const string ResourcePath = "LiveBetPromptStyle";

        /// <summary>Look of one face (Prompt / Pending / Live). Leave a sprite or font empty to fall back to the plain one.</summary>
        [Serializable]
        public class ModeStyle
        {
            [Header("Background")]
            [Tooltip("Optional image behind the text. Leave empty for a flat colour. Use a 9-sliced sprite so it stretches cleanly.")]
            public Sprite background;
            public Image.Type backgroundType = Image.Type.Sliced;
            [Tooltip("Tints the background sprite (or is the flat colour when there is no sprite).")]
            public Color backgroundColor = Color.white;
            [Tooltip("Optional UI material, e.g. a glow or gradient shader.")]
            public Material backgroundMaterial;

            [Header("Overlay (border / shine, drawn over the background)")]
            public Sprite overlay;
            public Image.Type overlayType = Image.Type.Sliced;
            public Color overlayColor = Color.white;
            public Material overlayMaterial;

            [Header("Icon (left side, optional)")]
            public Sprite icon;
            public Color iconColor = Color.white;
            public float iconSize = 40f;

            [Header("Title")]
            [Tooltip("Tokens: {level} {odd} {stake} {multiplier}")]
            public string titleFormat = "JOIN LIVE BET";
            [Tooltip("Empty = the panel's status font.")]
            public TMP_FontAsset titleFont;
            [Tooltip("Optional TMP material preset (outline, glow, underlay...) for the title.")]
            public Material titleMaterial;
            public float titleSize = 26f;
            public FontStyles titleFontStyle = FontStyles.Bold;
            public Color titleColor = new Color(0.1f, 0.08f, 0.02f, 1f);
            [Range(0f, 1f)] public float titleOutlineWidth = 0f;
            public Color titleOutlineColor = Color.black;

            [Header("Subtitle")]
            public string subtitleFormat = "KES {level}  -  click to join";
            [Tooltip("Empty = the panel's labels font.")]
            public TMP_FontAsset subtitleFont;
            public Material subtitleMaterial;
            public float subtitleSize = 15f;
            public FontStyles subtitleFontStyle = FontStyles.Normal;
            public Color subtitleColor = new Color(0.1f, 0.08f, 0.02f, 1f);
            [Range(0f, 1f)] public float subtitleOutlineWidth = 0f;
            public Color subtitleOutlineColor = Color.black;

            [Header("Motion")]
            [Tooltip("How much the chip breathes (0 = still). Scale amplitude.")]
            [Range(0f, 0.2f)] public float pulseAmount = 0f;
            public float pulseSpeed = 6f;

            public ModeStyle() { }

            public ModeStyle(Color background, string title, string subtitle, float pulse, Color text)
            {
                backgroundColor = background;
                titleFormat = title;
                subtitleFormat = subtitle;
                pulseAmount = pulse;
                titleColor = text;
                subtitleColor = text;
            }
        }

        [Header("Placement (relative to the player panel)")]
        [Range(0f, 1f)] public float anchorMinX = 0.05f;
        [Range(0f, 1f)] public float anchorMaxX = 0.95f;
        public float height = 54f;
        [Tooltip("Gap between the panel's top edge and the chip.")]
        public float offsetY = 6f;
        [Tooltip("Space between the chip edge and its content.")]
        public Vector4 padding = new Vector4(10f, 2f, 10f, 2f); // left, bottom, right, top
        [Range(0.1f, 0.9f)] public float titleHeightFraction = 0.58f;

        [Header("Timing")]
        public float fadeSeconds = 0.2f;
        [Tooltip("How long colours take to cross-fade when the chip changes face.")]
        public float colorBlendSeconds = 0.15f;
        [Range(0.3f, 1f)] public float popFromScale = 0.8f;

        [Header("Faces")]
        public ModeStyle prompt = new ModeStyle(new Color(1f, 0.78f, 0.1f, 0.95f), "JOIN LIVE BET", "KES {level}  -  click to join", 0.04f, new Color(0.1f, 0.08f, 0.02f));
        public ModeStyle pending = new ModeStyle(new Color(0.55f, 0.6f, 0.75f, 0.95f), "JOINING...", "waiting for the server", 0f, new Color(0.1f, 0.08f, 0.02f));
        public ModeStyle live = new ModeStyle(new Color(0.15f, 0.75f, 0.4f, 0.95f), "+{multiplier}x", "LIVE  joined @{odd}x  |  KES {stake}", 0f, Color.white);

        public ModeStyle For(LiveBetPromptMode mode)
        {
            switch (mode)
            {
                case LiveBetPromptMode.Live: return live;
                case LiveBetPromptMode.Pending: return pending;
                default: return prompt;
            }
        }

        private static LiveBetPromptStyle _default;

        /// <summary>The style to use when none is assigned: Resources/LiveBetPromptStyle if present, else the built-in defaults.</summary>
        public static LiveBetPromptStyle Fallback()
        {
            if (_default != null) return _default;
            _default = Resources.Load<LiveBetPromptStyle>(ResourcePath);
            if (_default == null)
            {
                _default = CreateInstance<LiveBetPromptStyle>();
                _default.hideFlags = HideFlags.HideAndDontSave;
            }
            return _default;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _default = null;
    }
}
