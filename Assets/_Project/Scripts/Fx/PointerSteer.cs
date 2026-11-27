using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Smoothed -1..1 "where are the players pointing" vector, built from every connected mouse's movement. The
    /// background parallax leans toward it so the scene reacts to the people at the machine.
    /// </summary>
    public static class PointerSteer
    {
        private static Vector2 _raw;       // decaying accumulator of recent mouse deltas
        private static Vector2 _smoothed;
        private static int _lastFrame = -1;

        /// <summary>Feed a relative movement event from any mouse.</summary>
        public static void AddDelta(int axis, int value)
        {
            const float perCount = 0.002f;
            if (axis == 0) _raw.x += value * perCount;
            else if (axis == 1) _raw.y -= value * perCount; // mouse Y grows downward; screen Y grows upward
            _raw = Vector2.ClampMagnitude(_raw, 1f);
        }

        public static Vector2 Value
        {
            get
            {
                if (Time.frameCount != _lastFrame)
                {
                    _lastFrame = Time.frameCount;
                    float dt = Time.unscaledDeltaTime;
                    _smoothed = Vector2.Lerp(_smoothed, _raw, 1f - Mathf.Exp(-4f * dt));
                    _raw = Vector2.Lerp(_raw, Vector2.zero, 1f - Mathf.Exp(-1.5f * dt)); // relax toward centre
                }
                return _smoothed;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _raw = _smoothed = Vector2.zero;
            _lastFrame = -1;
        }
    }
}
