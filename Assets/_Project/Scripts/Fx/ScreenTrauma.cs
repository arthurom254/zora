using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Shared "camera shake" budget for the 2D scene. Anything dramatic (crash, big multiplier, black hole) calls
    /// <see cref="Add"/>; the shake decays on its own. Scene objects read <see cref="Offset"/> and add it to their
    /// position - nothing owns the shake, so it can never get stuck.
    /// </summary>
    public static class ScreenTrauma
    {
        private static float _trauma;
        private static float _lastDecayFrame = -1;

        /// <summary>Current trauma 0..1 (shake strength is trauma squared).</summary>
        public static float Level
        {
            get { Decay(); return _trauma; }
        }

        public static void Add(float amount) => _trauma = Mathf.Clamp01(Level + amount);

        /// <summary>Shake displacement in UI pixels for this frame, with <paramref name="seed"/> decorrelating different users.</summary>
        public static Vector2 Offset(float maxPixels, float seed = 0f)
        {
            float shake = Level * Level;
            if (shake <= 0.0001f) return Vector2.zero;

            float t = Time.time * 25f;
            return new Vector2(
                (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f,
                (Mathf.PerlinNoise(seed + 31.7f, t) - 0.5f) * 2f) * (maxPixels * shake);
        }

        private static void Decay()
        {
            if (Time.frameCount == _lastDecayFrame) return;
            _lastDecayFrame = Time.frameCount;
            _trauma = Mathf.Max(0f, _trauma - Time.unscaledDeltaTime * 1.3f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _trauma = 0f;
            _lastDecayFrame = -1;
        }
    }
}
