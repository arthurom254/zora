
namespace Slingtone
{
    public enum PlayerCashStatusEnum
    {
        CASHIN,
        CASHOUT,
        WIN,
        CANCEL,
        BET,
        BONUS,
        JACKPOT
    }

    public enum PlayerBetStatusEnum
    {
        IDLE,
        BETTING,
        WIN,
        LOOSE
    }

    /// <summary>One seat at the machine: a mouse (device) bound to a player account.</summary>
    public class Player
    {
        public int slot;
        public string playerId;
        public float playerPlayLevel = 10;
        public float accountBalance;
        public PlayerCashStatusEnum cashStatus;
        public PlayerBetStatusEnum betStatus;
        public float newBalance;
        public float transaction;
        public bool newBalanceUpdated;
        public bool autoenabled;
        public int DeviceId;

        public string DeviceLocation;
        public string DeviceName;

        public bool DeviceConnected;

        /// <summary>
        /// True once this seat has bet, won or lost in the current round. Cleared when the next betting phase opens
        /// (<see cref="StateManager.BeginRound"/>). Keeps a seat that already won from being offered a live bet.
        /// </summary>
        public bool playedThisRound;

        // ---- Live bet (joining a round that is already running) ----

        /// <summary>A live_bet request was sent and the server has not answered yet.</summary>
        public bool liveBetPending;

        /// <summary>The player's current bet was placed live, so liveStartOdd / liveStake are valid.</summary>
        public bool liveBetActive;

        /// <summary>Multiplier the plane was at when the live bet was accepted.</summary>
        public float liveStartOdd;

        public float liveStake;

        /// <summary>The player's own multiplier for a live bet: current odd minus the odd they joined at.</summary>
        public float LiveMultiplier(float currentMultiplier) =>
            LiveBetRules.PlayerMultiplier(currentMultiplier, liveStartOdd);

        public void ClearLiveBet()
        {
            liveBetPending = false;
            liveBetActive = false;
            liveStartOdd = 0f;
            liveStake = 0f;
        }

        public override string ToString()
        {
            return $"Player[slot={slot}, playerId={playerId}, playLevel={playerPlayLevel}, " +
                   $"balance={accountBalance}, cash={cashStatus}, bet={betStatus}, " +
                   $"live={(liveBetActive ? $"{liveStake}@{liveStartOdd}" : liveBetPending ? "pending" : "-")}, " +
                   $"device={DeviceId}/{DeviceName}/{DeviceLocation}/connected={DeviceConnected}]";
        }
    }
}
