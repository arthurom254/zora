using Newtonsoft.Json.Linq;

namespace Slingtone
{
    /// <summary>Builds the JSON the game sends over the websocket. Kept apart from the client so the wire format is in one place.</summary>
    public static class OutgoingMessages
    {
        public const string CashInType = "cashin";
        public const string CashOutType = "cashout";
        public const string CancelType = "cancel";
        public const string LiveBetType = "live_bet";
        public const string JackpotType = "jackpot";

        public static string CashIn(string userId, float amount) => Money(CashInType, userId, amount);
        public static string CashOut(string userId, float amount) => Money(CashOutType, userId, amount);
        public static string Cancel(string userId, float amount) => Money(CancelType, userId, amount);

        /// <summary>Join the round that is already running, staking <paramref name="amount"/> (the player's play level).</summary>
        public static string LiveBet(string userId, float amount) => Money(LiveBetType, userId, amount);

        public static string Jackpot() => new JObject { ["type"] = JackpotType }.ToString();

        private static string Money(string type, string userId, float amount) =>
            new JObject
            {
                ["type"] = type,
                ["value"] = new JObject
                {
                    ["user_id"] = userId,
                    ["amount"] = amount
                }
            }.ToString();
    }
}
