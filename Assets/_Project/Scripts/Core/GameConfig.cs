using System;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Live, server-driven game configuration and round state shared across the whole game.
    /// Everything here is written by the network layer and read by gameplay / UI code.
    /// </summary>
    public static class GameConfig
    {
        /// <summary>Debug builds are blocked by the CI build script.</summary>
        public static bool DebugMode = true;

        public static string DeviceId = "";
        public static string CurrentGameId = "";
        public static float GameSpeed = 3.5f;
        public static GameStatusEnum Status = GameStatusEnum.Running;

        /// <summary>Latest multiplier ("odd") broadcast by the server for the running round.</summary>
        public static float CurrentMultiplier { get; private set; } = 1f;

        /// <summary>
        /// Highest multiplier at which a player may still join a round that is already running
        /// (server key <c>max_live_odd</c> in the "init" message). 0 = not configured, live betting is off.
        /// </summary>
        public static float MaxLiveOdd { get; private set; }

        public static bool LiveBettingConfigured => MaxLiveOdd > 0f;

        /// <summary>True while a black hole event is running. Joining a live bet is disabled during it.</summary>
        public static bool BlackHoleActive { get; private set; }

        public static void SetBlackHole(bool active) => BlackHoleActive = active;

        public static event Action<float> MultiplierChanged;
        public static event Action<float> MaxLiveOddChanged;

        public static void SetMultiplier(float multiplier)
        {
            CurrentMultiplier = multiplier;
            MultiplierChanged?.Invoke(multiplier);
        }

        public static void SetMaxLiveOdd(float maxLiveOdd)
        {
            MaxLiveOdd = Mathf.Max(0f, maxLiveOdd);
            MaxLiveOddChanged?.Invoke(MaxLiveOdd);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            // Keeps "Enter Play Mode without domain reload" honest: statics must not leak between sessions.
            DeviceId = "";
            CurrentGameId = "";
            GameSpeed = 3.5f;
            Status = GameStatusEnum.Running;
            CurrentMultiplier = 1f;
            MaxLiveOdd = 0f;
            BlackHoleActive = false;
            MultiplierChanged = null;
            MaxLiveOddChanged = null;
        }
    }
}
