using System;
using System.Collections.Generic;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Single source of truth for the player seats (one per connected mouse). Every mutation goes through
    /// here and raises an event, so views never poll and never write player data themselves.
    /// Round-level, server-driven values live in <see cref="GameConfig"/>.
    /// </summary>
    public static class StateManager
    {
        public const int MaxPlayers = 8;

        public static readonly List<Player> Players = new List<Player>(MaxPlayers);

        // ---- Events -----------------------------------------------------------------------------

        /// <summary>Raised after ANY change to a player. Views use this to refresh from the data.</summary>
        public static event Action<int, Player> OnPlayerChanged;

        public static event Action<Player> OnPlayerStatusChanged;       // bet status (idle / betting / win / lose)
        public static event Action<Player> OnPlayerCashStatusChanged;   // cash in / out / bonus ...
        public static event Action<Player> OnPlayerBalanceChanged;
        public static event Action<Player> OnPlayerPlayLevelChanged;
        public static event Action<Player, int> OnPlayLevelLimitReached; // wheel tried to go past the ends (+1 top, -1 bottom)
        public static event Action<Player> OnShowInsufficient;
        public static event Action<Player> OnPlayerAdded;
        public static event Action<Player> OnPlayerEnabled;             // mouse connected
        public static event Action<Player> OnPlayerDisabled;            // mouse disconnected
        public static event Action<Player> OnLiveBetChanged;
        public static event Action<Player> OnUpdateAutoBet;
        public static event Action<Player, int> OnLeftLongPressLoading;

        static StateManager()
        {
            InitSeats();
        }

        private static void InitSeats()
        {
            Players.Clear();
            for (int slot = 1; slot <= MaxPlayers; slot++)
                Players.Add(new Player { slot = slot });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            InitSeats();
            OnPlayerChanged = null;
            OnPlayerStatusChanged = null;
            OnPlayerCashStatusChanged = null;
            OnPlayerBalanceChanged = null;
            OnPlayerPlayLevelChanged = null;
            OnPlayLevelLimitReached = null;
            OnShowInsufficient = null;
            OnPlayerAdded = null;
            OnPlayerEnabled = null;
            OnPlayerDisabled = null;
            OnLiveBetChanged = null;
            OnUpdateAutoBet = null;
            OnLeftLongPressLoading = null;
        }

        // ---- Lookup -----------------------------------------------------------------------------

        public static bool IsValidSlot(int slot) => slot >= 1 && slot <= MaxPlayers;

        public static Player GetPlayer(int slot)
        {
            if (!IsValidSlot(slot)) return null;
            for (int i = 0; i < Players.Count; i++)
                if (Players[i].slot == slot) return Players[i];
            return null;
        }

        public static Player GetPlayerByDeviceId(int deviceId)
        {
            for (int i = 0; i < Players.Count; i++)
                if (Players[i].DeviceConnected && Players[i].DeviceId == deviceId) return Players[i];
            return null;
        }

        public static Player GetPlayerByLocation(string location)
        {
            if (string.IsNullOrWhiteSpace(location)) return null;
            for (int i = 0; i < Players.Count; i++)
                if (string.Equals(Players[i].DeviceLocation, location, StringComparison.OrdinalIgnoreCase)) return Players[i];
            return null;
        }

        public static Player GetPlayerByPlayerId(string playerId)
        {
            if (string.IsNullOrWhiteSpace(playerId)) return null;
            for (int i = 0; i < Players.Count; i++)
                if (string.Equals(Players[i].playerId, playerId, StringComparison.OrdinalIgnoreCase)) return Players[i];
            return null;
        }

        public static int FindSlotByLocation(string location) => GetPlayerByLocation(location)?.slot ?? -1;

        public static int GetConnectedDeviceCount()
        {
            int count = 0;
            for (int i = 0; i < Players.Count; i++)
                if (Players[i].DeviceConnected) count++;
            return count;
        }

        // ---- Devices ----------------------------------------------------------------------------

        /// <summary>Binds a mouse to a seat. A mouse that was seen before (same location) gets its old seat back.</summary>
        public static int ConnectDevice(int deviceId, string deviceLocation, string deviceName = null)
        {
            if (string.IsNullOrWhiteSpace(deviceLocation))
                throw new ArgumentException("Device location cannot be empty.", nameof(deviceLocation));

            Player player = GetPlayerByLocation(deviceLocation) ?? FirstFreeSeat();
            if (player == null) return -1;

            player.DeviceId = deviceId;
            player.DeviceLocation = deviceLocation;
            player.DeviceName = deviceName;
            player.DeviceConnected = true;

            Notify(player);
            OnPlayerEnabled?.Invoke(player);
            return player.slot;
        }

        public static bool DisconnectDevice(int deviceId)
        {
            Player player = GetPlayerByDeviceId(deviceId);
            if (player == null) return false;

            player.DeviceConnected = false;
            Notify(player);
            OnPlayerDisabled?.Invoke(player);
            return true;
        }

        private static Player FirstFreeSeat()
        {
            for (int i = 0; i < Players.Count; i++)
                if (!Players[i].DeviceConnected) return Players[i];
            return null;
        }

        // ---- Account ----------------------------------------------------------------------------

        public static bool AddPlayer(int slot, string playerId = null, float accountBalance = 0, bool bypass = false, float txn = 0f)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            player.playerId = playerId;
            if (player.accountBalance <= 0 || bypass)
                player.accountBalance = accountBalance;
            player.transaction = txn;

            Notify(player);
            OnPlayerAdded?.Invoke(player);
            return true;
        }

        public static bool SetBalance(int slot, float balance)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            player.accountBalance = balance;
            Notify(player);
            OnPlayerBalanceChanged?.Invoke(player);
            return true;
        }

        public static void ShowInsufficient(Player player)
        {
            if (player != null) OnShowInsufficient?.Invoke(player);
        }

        // ---- Play level -------------------------------------------------------------------------

        public static bool SetPlayLevel(int slot, float playLevel)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            player.playerPlayLevel = playLevel;
            Notify(player);
            OnPlayerPlayLevelChanged?.Invoke(player);
            return true;
        }

        /// <summary>Right click: next step up, wrapping from the top back to the lowest.</summary>
        public static float IncreasePlayLevel(string devicePath)
        {
            Player player = GetPlayerByLocation(devicePath);
            if (player == null) return PlayLevelLadder.Min;

            SetPlayLevel(player.slot, PlayLevelLadder.NextWrapping(player.playerPlayLevel));
            return player.playerPlayLevel;
        }

        /// <summary>Mouse wheel: <paramref name="steps"/> rungs up (+) or down (-), clamped at both ends.</summary>
        public static float StepPlayLevel(Player player, int steps)
        {
            if (player == null || steps == 0) return PlayLevelLadder.Min;

            float next = PlayLevelLadder.Step(player.playerPlayLevel, steps);
            if (Mathf.Approximately(next, player.playerPlayLevel))
            {
                OnPlayLevelLimitReached?.Invoke(player, steps > 0 ? 1 : -1);
                return next;
            }

            SetPlayLevel(player.slot, next);
            return next;
        }

        // ---- Bet / cash status ------------------------------------------------------------------

        public static bool SetCashStatus(int slot, PlayerCashStatusEnum status)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            player.cashStatus = status;
            Notify(player);
            OnPlayerCashStatusChanged?.Invoke(player);
            return true;
        }

        public static bool SetBetStatus(int slot, PlayerBetStatusEnum status)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            ApplyBetStatus(player, status);
            return true;
        }

        public static int SetAllUnwonBetsToLose()
        {
            int count = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].betStatus != PlayerBetStatusEnum.BETTING) continue;
                ApplyBetStatus(Players[i], PlayerBetStatusEnum.LOOSE);
                count++;
            }
            return count;
        }

        /// <summary>A new betting phase opened: every seat is a fresh participant again.</summary>
        public static void BeginRound()
        {
            for (int i = 0; i < Players.Count; i++) Players[i].playedThisRound = false;
        }

        public static int SetAllBetsToIdle()
        {
            for (int i = 0; i < Players.Count; i++)
                ApplyBetStatus(Players[i], PlayerBetStatusEnum.IDLE);
            return Players.Count;
        }

        private static void ApplyBetStatus(Player player, PlayerBetStatusEnum status)
        {
            bool hadLiveBet = player.liveBetActive || player.liveBetPending;
            player.betStatus = status;
            if (status != PlayerBetStatusEnum.IDLE) player.playedThisRound = true;

            // A live bet only exists while the player is BETTING: any other status ends it.
            if (status != PlayerBetStatusEnum.BETTING && hadLiveBet)
                player.ClearLiveBet();

            Notify(player);
            OnPlayerStatusChanged?.Invoke(player);
            if (hadLiveBet && !player.liveBetActive)
                OnLiveBetChanged?.Invoke(player);
        }

        // ---- Live bet ---------------------------------------------------------------------------

        /// <summary>Marks a live_bet request as in flight so it cannot be sent twice.</summary>
        public static bool BeginLiveBet(int slot)
        {
            Player player = GetPlayer(slot);
            if (player == null || player.liveBetPending) return false;

            player.liveBetPending = true;
            Notify(player);
            OnLiveBetChanged?.Invoke(player);
            return true;
        }

        /// <summary>The server accepted the live bet: remember where the player joined and how much they staked.</summary>
        public static bool ConfirmLiveBet(int slot, float startOdd, float stake)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            player.liveBetPending = false;
            player.liveBetActive = true;
            player.liveStartOdd = startOdd;
            player.liveStake = stake;
            Notify(player);
            OnLiveBetChanged?.Invoke(player);
            return true;
        }

        /// <summary>Drops a pending / active live bet (request failed, timed out or the round ended).</summary>
        public static bool ClearLiveBet(int slot)
        {
            Player player = GetPlayer(slot);
            if (player == null || (!player.liveBetPending && !player.liveBetActive)) return false;

            player.ClearLiveBet();
            Notify(player);
            OnLiveBetChanged?.Invoke(player);
            return true;
        }

        // ---- Auto bet (UI hooks; feature currently dormant) -------------------------------------

        public static bool SetAutoEnabled(int slot, bool enabled)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            player.autoenabled = enabled;
            Notify(player);
            OnUpdateAutoBet?.Invoke(player);
            return true;
        }

        public static bool LeftLongPressLoading(int slot, bool enabled, float duration)
        {
            Player player = GetPlayer(slot);
            if (player == null) return false;

            OnLeftLongPressLoading?.Invoke(player, (int)duration);
            return SetAutoEnabled(slot, enabled);
        }

        private static void Notify(Player player)
        {
            OnPlayerChanged?.Invoke(player.slot, player);
        }
    }
}
