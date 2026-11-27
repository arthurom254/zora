using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// A full-box overlay that fades toward "shown" or "hidden". Show / Hide only change the goal; the alpha chases it
    /// every frame, so overlapping show/hide requests (insufficient balance flashing while the mouse unplugs, say)
    /// resolve to the latest request instead of fighting.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class FadeOverlay : MonoBehaviour
    {
        private CanvasGroup _group;
        private float _fadeSeconds = 0.25f;
        private float _goal;
        private float _hideAtTime = -1f;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        public void Configure(float fadeSeconds) => _fadeSeconds = Mathf.Max(0.01f, fadeSeconds);

        /// <summary>Fade in; stay until <see cref="Hide"/>, or hide by itself after <paramref name="holdSeconds"/> if &gt;= 0.</summary>
        public void Show(float holdSeconds = -1f)
        {
            _goal = 1f;
            _hideAtTime = holdSeconds >= 0f ? Time.time + holdSeconds : -1f;
        }

        public void Hide()
        {
            _goal = 0f;
            _hideAtTime = -1f;
        }

        public bool IsVisible => _group != null && _group.alpha > 0.01f;

        private void Update()
        {
            if (_hideAtTime >= 0f && Time.time >= _hideAtTime)
                Hide();

            if (!Mathf.Approximately(_group.alpha, _goal))
                _group.alpha = Mathf.MoveTowards(_group.alpha, _goal, Time.deltaTime / _fadeSeconds);

            // Only swallow clicks while actually visible.
            _group.blocksRaycasts = _group.alpha > 0.01f;
        }
    }
}
