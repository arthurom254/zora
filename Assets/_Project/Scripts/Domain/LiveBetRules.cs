using System;

namespace Slingtone
{
    /// <summary>
    /// Pure rules for the "join a running round" (live bet) feature. No Unity dependencies, so it is
    /// trivially unit-testable and shared by the network layer (guard before sending) and the UI
    /// (decide whether to show the prompt).
    /// </summary>
    public static class LiveBetRules
    {
        public enum Eligibility
        {
            Eligible,
            NotConfigured,      // server never sent max_live_odd
            DeviceOffline,
            NoAccount,          // no player_id has been assigned to this seat yet
            GameNotRunning,
            TooLate,            // multiplier already at / above max_live_odd
            InsufficientBalance,
            AlreadyInRound,
            RequestPending,
            BlackHoleActive     // a black hole event is running
        }

        /// <summary>
        /// Evaluates whether <paramref name="player"/> may join the running round right now.
        /// Balance rule matches the normal bet path: the balance must cover the play level
        /// (balance == play level is enough).
        /// </summary>
        public static Eligibility Evaluate(Player player, GameStatusEnum status, float currentMultiplier, float maxLiveOdd, bool blackHoleActive = false)
        {
            if (player == null || !player.DeviceConnected) return Eligibility.DeviceOffline;
            if (maxLiveOdd <= 0f) return Eligibility.NotConfigured;
            if (string.IsNullOrEmpty(player.playerId)) return Eligibility.NoAccount;
            if (status != GameStatusEnum.Running) return Eligibility.GameNotRunning;
            if (blackHoleActive) return Eligibility.BlackHoleActive;
            if (player.liveBetPending) return Eligibility.RequestPending;
            // Only a seat that is idle AND has not played yet this round may join. playedThisRound also covers a seat that
            // already won / lost and was reset to IDLE mid-round.
            if (player.betStatus != PlayerBetStatusEnum.IDLE || player.liveBetActive || player.playedThisRound) return Eligibility.AlreadyInRound;
            if (currentMultiplier >= maxLiveOdd) return Eligibility.TooLate;
            if (player.playerPlayLevel <= 0f || player.accountBalance < player.playerPlayLevel) return Eligibility.InsufficientBalance;
            return Eligibility.Eligible;
        }

        public static bool CanJoin(Player player, GameStatusEnum status, float currentMultiplier, float maxLiveOdd, bool blackHoleActive = false) =>
            Evaluate(player, status, currentMultiplier, maxLiveOdd, blackHoleActive) == Eligibility.Eligible;

        /// <summary>The multiplier shown to a live bettor: current multiplier minus the start point (never negative).</summary>
        public static float PlayerMultiplier(float currentMultiplier, float startOdd) =>
            Math.Max(0f, currentMultiplier - startOdd);
    }
}
