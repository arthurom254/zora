using System.Globalization;

namespace Slingtone
{
    /// <summary>Number parsing / formatting that never depends on the machine's regional settings.</summary>
    public static class Numeric
    {
        public static bool TryParse(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        public static float ParseOr(string text, float fallback) =>
            TryParse(text, out float value) ? value : fallback;

        public static string Format(float value, string format = "0.00") =>
            value.ToString(format, CultureInfo.InvariantCulture);
    }
}
