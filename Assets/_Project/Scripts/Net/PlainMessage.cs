using System.Text.RegularExpressions;

namespace Slingtone
{
    /// <summary>
    /// The server's non-JSON frames: a game state code ("0", "00", "1", "2"), a bare multiplier ("1.25"),
    /// or multiplier:status:gameId ("1.25:1:9e107d9d372bb6826bd81d3542a419d6").
    /// </summary>
    public struct PlainMessage
    {
        public enum Kind { None, State, Multiplier, MultiplierWithGame }

        private static readonly Regex StatePattern = new Regex(@"^\d+$", RegexOptions.Compiled);
        private static readonly Regex MultiplierPattern = new Regex(@"^\d+\.\d{2}$", RegexOptions.Compiled);
        private static readonly Regex GamePattern = new Regex(@"^\d+\.\d{2}:\d+:[a-fA-F0-9]+$", RegexOptions.Compiled);

        public readonly Kind Type;
        public readonly string Code;       // State
        public readonly string Odd;        // Multiplier / MultiplierWithGame
        public readonly string GameId;     // MultiplierWithGame

        private PlainMessage(Kind type, string code = null, string odd = null, string gameId = null)
        {
            Type = type;
            Code = code;
            Odd = odd;
            GameId = gameId;
        }

        public static bool TryParse(string raw, out PlainMessage message)
        {
            message = default(PlainMessage);
            if (raw == null) return false;

            string text = raw.Trim();

            if (StatePattern.IsMatch(text)) { message = new PlainMessage(Kind.State, code: text); return true; }
            if (MultiplierPattern.IsMatch(text)) { message = new PlainMessage(Kind.Multiplier, odd: text); return true; }
            if (GamePattern.IsMatch(text))
            {
                string[] parts = text.Split(':');
                message = new PlainMessage(Kind.MultiplierWithGame, odd: parts[0], gameId: parts[2]);
                return true;
            }

            return false;
        }

        public static bool TryMapState(string code, out GameStatusEnum status)
        {
            switch (code)
            {
                case "0": status = GameStatusEnum.Crash; return true;
                case "00": status = GameStatusEnum.Betting; return true;
                case "1": status = GameStatusEnum.Running; return true;
                case "2": status = GameStatusEnum.Next; return true;
                default: status = GameStatusEnum.Crash; return false;
            }
        }
    }
}
