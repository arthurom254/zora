using UnityEngine;
using UnityEngine.UI;

namespace Slingtone
{
    /// <summary>
    /// Drives a panel header's colour / material. Three layers, highest priority first:
    ///   1. a transaction pulse (cash in, bonus ...)   2. a blink (play level changed)   3. the resting status colour.
    /// The output is recomputed from those layers every frame. Nothing is "cancelled" or "restored" - when a layer
    /// expires the next one simply takes over - so two animations at once can never strand the header in the wrong state.
    /// </summary>
    public class HeaderAnimator : MonoBehaviour
    {
        private Image _image;
        private Material _defaultMaterial;

        private Color _restColor;
        private Color _shownRest;
        private Material _restMaterial;
        private float _restBlendSeconds = 0.5f;

        private bool _pulseActive;
        private Color _pulseColor;
        private Material _pulseMaterial;
        private float _pulseStart, _pulseEnd;

        private bool _blinkActive;
        private Color _blinkA, _blinkB;
        private float _blinkStart, _blinkEnd, _blinkSpeed;

        public void Init(Image image, Color restColor, float restBlendSeconds)
        {
            _image = image;
            _defaultMaterial = image.material;
            _restColor = _shownRest = restColor;
            _restBlendSeconds = Mathf.Max(0.01f, restBlendSeconds);
            _restMaterial = null;
            Apply(restColor, null);
        }

        /// <summary>Resting look for the current bet status (idle / betting / win / lose).</summary>
        public void SetRest(Color color, Material material)
        {
            _restColor = color;
            _restMaterial = material;
        }

        public void Pulse(Color color, Material material, float seconds)
        {
            _pulseActive = true;
            _pulseColor = color;
            _pulseMaterial = material;
            _pulseStart = Time.time;
            _pulseEnd = Time.time + seconds;
        }

        public void Blink(Color a, Color b, float seconds, float speed = 4f)
        {
            _blinkActive = true;
            _blinkA = a;
            _blinkB = b;
            _blinkStart = Time.time;
            _blinkEnd = Time.time + seconds;
            _blinkSpeed = speed;
        }

        private void Update()
        {
            if (_image == null) return;

            float now = Time.time;
            if (_pulseActive && now >= _pulseEnd) _pulseActive = false;
            if (_blinkActive && now >= _blinkEnd) _blinkActive = false;

            // The resting colour glides toward its goal so status changes still fade.
            _shownRest = Color.Lerp(_shownRest, _restColor, 1f - Mathf.Exp(-5f * Time.deltaTime / _restBlendSeconds));

            Color color;
            Material material = _restMaterial;

            if (_pulseActive)
            {
                float wobble = Mathf.PingPong((now - _pulseStart) * 3f, 1f);
                color = Color.Lerp(_pulseColor, Color.white, wobble * 0.3f);
                if (_pulseMaterial != null) material = _pulseMaterial;
            }
            else if (_blinkActive)
            {
                color = Color.Lerp(_blinkA, _blinkB, Mathf.PingPong((now - _blinkStart) * _blinkSpeed, 1f));
            }
            else
            {
                color = _shownRest;
            }

            Apply(color, material);
        }

        private void Apply(Color color, Material material)
        {
            if (_image.color != color) _image.color = color;

            Material wanted = material != null ? material : _defaultMaterial;
            if (_image.material != wanted) _image.material = wanted;
        }
    }
}
