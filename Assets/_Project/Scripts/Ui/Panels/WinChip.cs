using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>
    /// The "x multiplier / winnings" chip that pops out of the top of a seat's panel. One reveal value (0 hidden .. 1 shown)
    /// chases its goal each frame, and alpha / scale / position are all derived from it - so show, hide and re-show
    /// requests in any order simply change the goal instead of fighting over separate tweens.
    /// </summary>
    public class WinChip : MonoBehaviour
    {
        private CanvasGroup _group;
        private RectTransform _rect;
        private TextMeshProUGUI _multiplierText;
        private TextMeshProUGUI _winningText;
        private Image _leftPanel, _rightPanel;

        private float _revealSeconds, _startScale, _height, _restY;
        private float _reveal, _goal, _hideAt = -1f;
        private bool _burstPending;
        private Action<Transform> _onRevealed;

        public void Init(CanvasGroup group, TextMeshProUGUI multiplier, TextMeshProUGUI winning, Image left, Image right,
            float revealSeconds, float startScale, float height, float restY, Action<Transform> onRevealed)
        {
            _group = group;
            _rect = (RectTransform)transform;
            _multiplierText = multiplier;
            _winningText = winning;
            _leftPanel = left;
            _rightPanel = right;
            _revealSeconds = Mathf.Max(0.05f, revealSeconds);
            _startScale = startScale;
            _height = height;
            _restY = restY;
            _onRevealed = onRevealed;
            Apply(0f);
        }

        public void Show(string multiplier, string winning, Color tint, Material material, float holdSeconds)
        {
            _multiplierText.text = $"<b>{multiplier}</b>";
            _winningText.text = $"<b>{winning}</b>";
            foreach (Image panel in new[] { _leftPanel, _rightPanel })
            {
                if (panel == null) continue;
                panel.color = tint;
                if (material != null) panel.material = material;
            }

            if (_reveal > 0.6f) _reveal = 0.6f; // re-pop if it was already showing
            _goal = 1f;
            _burstPending = true;
            _hideAt = holdSeconds > 0f ? Time.time + holdSeconds : -1f;
        }

        public void Hide()
        {
            _goal = 0f;
            _hideAt = -1f;
            _burstPending = false;
        }

        private void Update()
        {
            if (_hideAt >= 0f && Time.time >= _hideAt) Hide();

            if (!Mathf.Approximately(_reveal, _goal))
            {
                float speed = _goal > _reveal ? 1f / _revealSeconds : 2f / _revealSeconds; // hide twice as fast
                _reveal = Mathf.MoveTowards(_reveal, _goal, speed * Time.deltaTime);
            }

            Apply(_reveal);

            if (_burstPending && _reveal >= 1f)
            {
                _burstPending = false;
                _onRevealed?.Invoke(transform);
            }
        }

        private void Apply(float reveal)
        {
            float eased = EaseOutBack(reveal);
            _group.alpha = Mathf.Clamp01(reveal * 1.5f);
            _group.blocksRaycasts = _group.interactable = reveal > 0.5f;
            float scale = Mathf.LerpUnclamped(_startScale, 1f, eased);
            _rect.localScale = new Vector3(scale, scale, 1f);
            _rect.anchoredPosition = new Vector2(0f, _restY - _height * 0.5f * (1f - eased));
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
