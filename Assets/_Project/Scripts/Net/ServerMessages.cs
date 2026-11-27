
namespace Slingtone
{
    /// <summary>"type" values of JSON messages the server sends.</summary>
    public static class ServerMessageType
    {
        public const string ActivationKey = "activationKey";
        public const string TokenUpdated = "tokenUpdated";
        public const string Refresh = "refresh";
        public const string Init = "init";
        public const string NewBalance = "newBalance";
        public const string Plinko = "plinko";
        public const string Message = "message";
        public const string Pong = "pong";
        public const string Jackpot = "jackpot";
        public const string BlackHole = "blackhole";
    }

    /// <summary>"source" values of a newBalance message - why the balance changed.</summary>
    public static class BalanceSource
    {
        public const string Betting = "BETTING";
        public const string LiveBetting = "LIVE_BETTING";
        public const string Won = "WON";
        public const string Cancel = "CANCEL";
        public const string CashIn = "CASHIN";
        public const string CashOut = "CASHOUT";
        public const string Bonus = "BONUS";
        public const string Jackpot = "JACKPOT";

        public static bool Is(string source, string expected) =>
            string.Equals(source, expected, System.StringComparison.OrdinalIgnoreCase);
    }
}
