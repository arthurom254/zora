using System.Collections;
using TMPro;
using UnityEngine;

namespace Slingtone
{
    /// <summary>
    /// Round-level coordinator: reacts to server game states (betting countdown UI), applies balance changes to
    /// the seats, and wires mouse input to the game.
    /// </summary>
    public class GameManager : MonoSingleton<GameManager>
    {
        [SerializeField] private GameObject receiving_bets;
        [SerializeField] private GameObject receiving_bets_group;
        [SerializeField] private TextMeshProUGUI counter_tmp;
        [SerializeField] private float bettingCountdown = 4.80f;
        [SerializeField] private float scaleDuration = 0.2f;

        private AviatorWebSocketClient _server;
        private MouseCommandHandler _mouseCommands;
        private Coroutine _countdown;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            _server = MonoSingleton<AviatorWebSocketClient>.instance;
            _server.GameStateReceived += OnGameState;
            _server.BalanceChanged += OnBalanceChanged;

            _mouseCommands = new MouseCommandHandler(MonoSingleton<ManyMouseManager>.instance, _server);
        }

        private void OnDestroy()
        {
            if (_server != null)
            {
                _server.GameStateReceived -= OnGameState;
                _server.BalanceChanged -= OnBalanceChanged;
            }

            _mouseCommands?.Dispose();
            StopBettingCountdown();

            if (receiving_bets_group != null)
                LeanTween.cancel(receiving_bets_group);
        }

        // ---- Server events ----------------------------------------------------------------------

        private void OnGameState(GameStatusEnum state)
        {
            switch (state)
            {
                case GameStatusEnum.Betting:
                    StateManager.BeginRound();
                    StateManager.SetAllBetsToIdle();
                    ShowBettingUI();
                    StartBettingCountdown();
                    break;

                case GameStatusEnum.Crash:
                case GameStatusEnum.Next:
                    StateManager.SetAllUnwonBetsToLose();
                    break;

                default: // Running
                    HideBettingUI();
                    StopBettingCountdown();
                    break;
            }
        }

        private void OnBalanceChanged(string playerId, string balance, string source, bool success, string transactionAmount)
        {
            if (!success) return;

            Player player = StateManager.GetPlayerByPlayerId(playerId);
            if (player == null) return;

            float newBalance = Numeric.ParseOr(balance, 0f);
            float amount = Numeric.ParseOr(transactionAmount, 0f);
            StateManager.AddPlayer(player.slot, playerId, newBalance, bypass: true, txn: amount);

            int slot = player.slot;

            // A live bet is a normal bet that started late; the live details were stored by the client already.
            if (BalanceSource.Is(source, BalanceSource.Betting) || BalanceSource.Is(source, BalanceSource.LiveBetting))
            {
                StateManager.SetBetStatus(slot, PlayerBetStatusEnum.BETTING);
                StateManager.SetCashStatus(slot, PlayerCashStatusEnum.BET);
            }
            else if (BalanceSource.Is(source, BalanceSource.Won))
            {
                StateManager.SetBetStatus(slot, PlayerBetStatusEnum.WIN);
                StateManager.SetCashStatus(slot, PlayerCashStatusEnum.WIN);
            }
            else if (BalanceSource.Is(source, BalanceSource.Cancel))
            {
                StateManager.SetCashStatus(slot, PlayerCashStatusEnum.CANCEL);
                StateManager.SetBetStatus(slot, PlayerBetStatusEnum.IDLE);
            }
            else if (BalanceSource.Is(source, BalanceSource.CashIn))
            {
                StateManager.SetCashStatus(slot, PlayerCashStatusEnum.CASHIN);
            }
            else if (BalanceSource.Is(source, BalanceSource.CashOut))
            {
                StateManager.SetCashStatus(slot, PlayerCashStatusEnum.CASHOUT);
            }
            else if (BalanceSource.Is(source, BalanceSource.Jackpot))
            {
                StateManager.SetCashStatus(slot, PlayerCashStatusEnum.JACKPOT);
            }
            else if (BalanceSource.Is(source, BalanceSource.Bonus))
            {
                StateManager.SetCashStatus(slot, PlayerCashStatusEnum.BONUS);
            }
        }

        // ---- "Receiving bets" banner ------------------------------------------------------------

        private void ShowBettingUI()
        {
            if (receiving_bets == null || receiving_bets_group == null) return;

            if (!receiving_bets.activeSelf)
                receiving_bets.SetActive(true);

            LeanTween.cancel(receiving_bets_group);
            receiving_bets_group.transform.localScale = Vector3.zero;
            LeanTween.scale(receiving_bets_group, Vector3.one, scaleDuration).setEaseOutBack();
        }

        private void HideBettingUI()
        {
            if (receiving_bets == null || receiving_bets_group == null || !receiving_bets.activeSelf) return;

            LeanTween.cancel(receiving_bets_group);
            LeanTween.scale(receiving_bets_group, Vector3.zero, scaleDuration)
                .setEaseInBack()
                .setOnComplete(() => receiving_bets.SetActive(false));
        }

        private void StartBettingCountdown()
        {
            StopBettingCountdown();
            _countdown = StartCoroutine(BettingCountdown());
        }

        private void StopBettingCountdown()
        {
            if (_countdown != null)
            {
                StopCoroutine(_countdown);
                _countdown = null;
            }

            SetCounterText("0.00s");
        }

        private IEnumerator BettingCountdown()
        {
            float remaining = bettingCountdown;
            while (remaining > 0f)
            {
                SetCounterText($"<mspace=0.6em>{Numeric.Format(remaining)}s</mspace>");
                remaining -= Time.deltaTime;
                yield return null;
            }

            SetCounterText("0.00s");
            _countdown = null;
        }

        private void SetCounterText(string text)
        {
            if (counter_tmp != null) counter_tmp.text = text;
        }
    }
}
