using TMPro;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// A number label that eases toward whatever value it is told to show and flashes green / red while it moves.
    /// State-driven: the shown value, colour and text are recomputed from (target, time) every frame, so calling
    /// <see cref="SetTarget"/> again mid-animation (or a hundred times) can never leave it stuck on a stale colour -
    /// the resting colour is stored once and is never read back from the label.
    /// </summary>
    public class AnimatedNumberText : MonoBehaviour
    {
        private TextMeshProUGUI _label;
        private Color _restColor;
        private Color _increaseColor;
        private Color _decreaseColor;
        private float _settleSeconds;
        private float _flashSeconds;

        private float _target;
        private float _shown;
        private Color _flashColor;
        private float _flashRemaining;
        private string _lastText;
        private bool _initialised;

        public float Target => _target;

        public void Init(TextMeshProUGUI label, Color restColor, Color increase, Color decrease,
            float settleSeconds = 0.6f, float flashSeconds = 0.9f)
        {
            _label = label;
            _restColor = restColor;
            _increaseColor = increase;
            _decreaseColor = decrease;
            _settleSeconds = Mathf.Max(0.05f, settleSeconds);
            _flashSeconds = Mathf.Max(0.05f, flashSeconds);
            _label.color = restColor;
        }

        /// <summary>Show <paramref name="value"/>; animate there unless <paramref name="instant"/> or this is the first value.</summary>
        public void SetTarget(float value, bool instant = false)
        {
            if (!_initialised || instant)
            {
                _initialised = true;
                _target = _shown = value;
                _flashRemaining = 0f;
                Render();
                return;
            }

            if (Mathf.Approximately(value, _target)) return;

            _flashColor = value > _target ? _increaseColor : _decreaseColor;
            _flashRemaining = _flashSeconds;
            _target = value;
        }

        private void Update()
        {
            if (_label == null) return;

            if (!Mathf.Approximately(_shown, _target))
            {
                // Exponential ease: ~95% of the way after _settleSeconds, independent of frame rate.
                float k = 1f - Mathf.Exp(-3f * Time.deltaTime / _settleSeconds);
                _shown = Mathf.Lerp(_shown, _target, k);
                if (Mathf.Abs(_shown - _target) < 0.005f) _shown = _target;
            }

            if (_flashRemaining > 0f)
            {
                _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.deltaTime);
                _label.color = Color.Lerp(_restColor, _flashColor, _flashRemaining / _flashSeconds);
            }
            else if (_label.color != _restColor)
            {
                _label.color = _restColor;
            }

            Render();
        }

        private void Render()
        {
            if (_label == null) return;
            string text = $"<b>{Numeric.Format(_shown)}</b>";
            if (text == _lastText) return;
            _lastText = text;
            _label.text = text;
        }
    }
}
