using System;

namespace Slingtone
{
    /// <summary>
    /// The fixed stake steps a player can pick (10, 20, 50 ...). Right click cycles with wrap-around,
    /// the mouse wheel steps up/down and stops at the ends.
    /// </summary>
    public static class PlayLevelLadder
    {
        private static readonly float[] Steps = { 10f, 20f, 50f, 100f, 200f, 500f };

        public static float Min => Steps[0];
        public static float Max => Steps[Steps.Length - 1];

        /// <summary>Next step above <paramref name="current"/>, wrapping from the top back to the bottom.</summary>
        public static float NextWrapping(float current)
        {
            int index = Array.BinarySearch(Steps, current);
            index = index < 0 ? ~index : index + 1;
            return Steps[index % Steps.Length];
        }

        /// <summary>
        /// Moves <paramref name="steps"/> rungs up (positive) or down (negative) and clamps at the ends.
        /// A value that is not on the ladder (e.g. 0 after a reset, or 30) snaps to the nearest rung in the
        /// direction of travel, so one wheel notch always changes the level.
        /// </summary>
        public static float Step(float current, int steps)
        {
            if (steps == 0) return Clamp(current);

            int index;
            int exact = Array.IndexOf(Steps, current);
            if (exact >= 0)
            {
                index = exact + steps;
            }
            else if (steps > 0)
            {
                int firstAbove = Array.FindIndex(Steps, s => s > current);
                index = firstAbove < 0 ? Steps.Length - 1 : firstAbove + (steps - 1);
            }
            else
            {
                int lastBelow = Array.FindLastIndex(Steps, s => s < current);
                index = lastBelow < 0 ? 0 : lastBelow + (steps + 1);
            }

            return Steps[Math.Max(0, Math.Min(Steps.Length - 1, index))];
        }

        private static float Clamp(float v) => Math.Max(Min, Math.Min(Max, v));
    }
}
