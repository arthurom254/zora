using System;

namespace Slingtone
{
    /// <summary>Turns the raw wheel value a mouse driver reports into whole "notches".</summary>
    public static class MouseWheel
    {
        /// <summary>Windows reports one physical wheel click as 120 (WHEEL_DELTA).</summary>
        public const int WheelDelta = 120;

        /// <summary>
        /// Raw driver values come in two flavours: +-1 per click, or Windows' +-120 per click (smooth-scroll mice send
        /// fractions of that). Returns signed whole notches, always at least one in the direction of travel
        /// (positive = wheel rolled away from the user = up).
        /// </summary>
        public static int Notches(int rawValue)
        {
            if (rawValue == 0) return 0;
            int notches = Math.Abs(rawValue) >= WheelDelta ? rawValue / WheelDelta : Math.Sign(rawValue);
            return notches;
        }
    }
}
