using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Hooks game events up to the shared scene effects (shake, pointer steering) without any scene wiring:
    /// it creates itself after the first scene loads.
    /// </summary>
    public class SceneEventFeeder : MonoBehaviour
    {
        private AviatorWebSocketClient _server;
        private ManyMouseManager _mice;
        private float _lastMilestone = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Spawn()
        {
            var go = new GameObject("SceneEventFeeder");
            DontDestroyOnLoad(go);
            go.AddComponent<SceneEventFeeder>();
        }

        private void Start()
        {
            _server = MonoSingleton<AviatorWebSocketClient>.instance;
            _mice = MonoSingleton<ManyMouseManager>.instance;

            _server.GameStateReceived += OnGameState;
            _server.OddsReceived += OnOdds;
            _server.LiveBetJoined += OnLiveBetJoined;
            _mice.OnMouseMove.AddListener(OnMouseMove);
        }

        private void OnDestroy()
        {
            if (_server != null)
            {
                _server.GameStateReceived -= OnGameState;
                _server.OddsReceived -= OnOdds;
                _server.LiveBetJoined -= OnLiveBetJoined;
            }
            if (_mice != null) _mice.OnMouseMove.RemoveListener(OnMouseMove);
        }

        private void OnMouseMove(int device, int type, int item, int value) => PointerSteer.AddDelta(item, value);

        private void OnGameState(GameStatusEnum state)
        {
            if (state == GameStatusEnum.Crash) ScreenTrauma.Add(0.7f);
            if (state == GameStatusEnum.Running || state == GameStatusEnum.Betting) _lastMilestone = 1f;
        }

        private void OnLiveBetJoined(string playerId, float startOdd, float stake) => ScreenTrauma.Add(0.15f);

        private void OnOdds(string odds)
        {
            // A small jolt every time the multiplier crosses 2x, 3x, 5x, 10x, 15x, 30x
            if (!Numeric.TryParse(odds, out float m)) return;

            float[] milestones = { 2f, 3f, 5f, 10f, 15f, 30f };
            foreach (float milestone in milestones)
            {
                if (_lastMilestone < milestone && m >= milestone)
                {
                    ScreenTrauma.Add(0.25f);
                    break;
                }
            }
            _lastMilestone = Mathf.Max(_lastMilestone, m);
        }
    }
}
