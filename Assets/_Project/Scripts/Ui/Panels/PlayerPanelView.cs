using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>
    /// One seat's panel (balance, play level, status, overlays). Owns direct references to all its parts - no
    /// Transform.Find by name - and exposes <see cref="Refresh"/>, which makes the whole panel match a Player.
    /// Refresh is idempotent: call it as often as you like, in any order, and the panel ends up correct.
    /// </summary>
    public class PlayerPanelView : MonoBehaviour
    {
        public int Slot { get; private set; }

        // Wired by PlayerPanelBuilder
        public HeaderAnimator Header;
        public TextMeshProUGUI StatusText;
        public TextMeshProUGUI AutoText;
        public AnimatedNumberText Balance;
        public TextMeshProUGUI PlayLevelValue;
        public FadeOverlay DisabledOverlay;
        public FadeOverlay InsufficientOverlay;
        public Transform FloatingTextParent;
        public PlayerStatusUIGenerator Style; // colours, materials, fonts shared by all panels

        private PlayerBetStatusEnum _lastBetStatus = (PlayerBetStatusEnum)(-1);
        private float _lastPlayLevel = float.NaN;
        private bool _lastAuto;
        private float _punch; // 0..1, decays - brief scale kick on the play level number
        private Color _punchColor = Color.white;
        private Color _levelRestColor = Color.white;

        public void Bind(int slot)
        {
            Slot = slot;
            _levelRestColor = PlayLevelValue != null ? PlayLevelValue.color : Color.white;
        }

        public void Refresh(Player player)
        {
            if (player == null) return;

            Balance.SetTarget(player.accountBalance);

            if (!Mathf.Approximately(player.playerPlayLevel, _lastPlayLevel))
            {
                bool first = float.IsNaN(_lastPlayLevel);
                _lastPlayLevel = player.playerPlayLevel;
                PlayLevelValue.text = $"<b>{Numeric.Format(player.playerPlayLevel)}</b>";
                if (!first) OnPlayLevelChanged(player);
            }

            if (player.betStatus != _lastBetStatus)
            {
                _lastBetStatus = player.betStatus;
                ApplyBetStatus(player.betStatus);
            }

            SetConnected(player.DeviceConnected);

            if (player.autoenabled != _lastAuto)
            {
                _lastAuto = player.autoenabled;
                AutoText.text = player.autoenabled ? "<b>auto</b>" : "";
            }
        }

        // ---- Events from the generator ---------------------------------------------------------

        public void ShowTransaction(string type, float amount, string currency, float seconds)
        {
            Header.Pulse(Style.TransactionColor(type), Style.TransactionMaterial(type), seconds);
            FloatingText.Spawn(FloatingTextParent, $"<b>{type}\n{currency} {amount:N2}</b>", seconds, 40f, Style.statusFont);
        }

        public void ShowInsufficient()
        {
            InsufficientOverlay.Show(Style.insufficientShowDuration);
            Kick(new Color(1f, 0.4f, 0.4f, 1f));
        }

        /// <summary>The wheel tried to go past the lowest / highest play level.</summary>
        public void ShowPlayLevelLimit() => Kick(new Color(1f, 0.55f, 0.2f, 1f));

        public void SetAutoText(string text) => AutoText.text = text;

        // ---- Internals --------------------------------------------------------------------------

        private void OnPlayLevelChanged(Player player)
        {
            Kick(Color.white);
            Header.Blink(new Color(1f, 0.5f, 0.2f, 1f), new Color(0.2f, 0.6f, 1f, 1f), 1f);
        }

        private void Kick(Color color)
        {
            _punch = 1f;
            _punchColor = color;
        }

        private void ApplyBetStatus(PlayerBetStatusEnum status)
        {
            string text = status == PlayerBetStatusEnum.BETTING ? "BETTING"
                        : status == PlayerBetStatusEnum.WIN ? "WIN!"
                        : status == PlayerBetStatusEnum.LOOSE ? "LOSE" : "";
            StatusText.text = $"<b>{text}</b>";
            Header.SetRest(Style.StatusColor(status), Style.StatusMaterial(status));
        }

        private void SetConnected(bool connected)
        {
            if (connected) DisabledOverlay.Hide(); else DisabledOverlay.Show();
        }

        private void Update()
        {
            if (_punch <= 0f || PlayLevelValue == null) return;

            _punch = Mathf.Max(0f, _punch - Time.deltaTime / 0.35f);
            float s = 1f + 0.35f * Mathf.Sin(_punch * Mathf.PI);
            PlayLevelValue.rectTransform.localScale = new Vector3(s, s, 1f);
            PlayLevelValue.color = Color.Lerp(_levelRestColor, _punchColor, _punch);
        }
    }
}
