using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NativeWebSocket;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Slingtone
{
    /// <summary>
    /// Owns the websocket connection to the game server: connecting / reconnecting, decoding incoming frames into
    /// C# events, and sending bets. Other systems subscribe to the events and never touch the socket directly.
    /// </summary>
    public class AviatorWebSocketClient : MonoSingleton<AviatorWebSocketClient>
    {
        public float GAME_VERSION = 2.00f;

        [Tooltip("How long to wait for the server to answer a live_bet before the seat is released again.")]
        [SerializeField] private float liveBetTimeoutSeconds = 4f;

        public string goldJP;
        public string silverJP;
        public string platinumJP;
        public string platinumJP2;

        // ---- Events -----------------------------------------------------------------------------
        public delegate void OnActivationKeyReceived(string activationKey, string uuid);
        public event OnActivationKeyReceived ActivationKeyReceived;

        public delegate void OnOddsReceived(string odds);
        public event OnOddsReceived OddsReceived;

        public delegate void OnHistoryReceived(List<float> odds);
        public event OnHistoryReceived HistoryReceived;

        public delegate void OnGameStateReceived(GameStatusEnum gameState);
        public event OnGameStateReceived GameStateReceived;

        public delegate void OnPlayersRefreshed(List<RefreshPlayer> players);
        public event OnPlayersRefreshed PlayersRefreshed;

        public delegate void OnBalanceChanged(string playerId, string balance, string source, bool success, string transaction_amount);
        public event OnBalanceChanged BalanceChanged;

        public delegate void OnNotifyPlayer(string playerId, string left, string right);
        public event OnNotifyPlayer NotifyPlayer;

        /// <summary>The server accepted a live bet: the player joined a running round at <c>startOdd</c> with <c>stake</c>.</summary>
        public delegate void OnLiveBetJoined(string playerId, float startOdd, float stake);
        public event OnLiveBetJoined LiveBetJoined;

        public delegate void OnJackpotReceived(string jackpotType, string jackpotValue, float duration, string message = null);
        public event OnJackpotReceived JackpotReceived;

        public delegate void OnJackpotConfigReceived(string jackpotType, string jackpotValue);
        public event OnJackpotConfigReceived JackpotConfigReceived;

        public delegate void OnPongReceived(long clientTime, long serverTime);
        public event OnPongReceived PongReceived;

        public delegate void OnConnectionStatusChanged(ConnectionStatus status);
        public event OnConnectionStatusChanged ConnectionStatusChanged;

        public delegate void OnTokenUpdated(string token, string uuid, List<RefreshPlayer> players);
        public event OnTokenUpdated TokenUpdated;

        public delegate void OnMessageReceived(string message, string timetolive);
        public event OnMessageReceived MessageReceived;

        public delegate void OnClearReceived(string gameIdClient);
        public event OnClearReceived ClearReceived;

        public delegate void OnBlackHoleReceived(string status, float game_speed, float duration);
        public event OnBlackHoleReceived BlackHoleReceived;

        public delegate void OnJSONReceived(string status);
        public event OnJSONReceived JSONReceived;

        public enum ConnectionStatus { Disconnected, Connecting, Connected, Error }

        [Serializable]
        public class PingMessage
        {
            public string type;
            public long timestamp;
            public float version;
        }

        private const float PingInterval = 60f;

        private WebSocket _websocket;
        private string _jwtToken = "";
        private string _deviceId = "";
        private bool _isConnecting;
        private bool _shouldReconnect = true;
        private float _reconnectDelay = 1f;
        private float _lastPingTime;
        private bool _stateChanged = true;
        private Coroutine _simulateRoutine;

        private ConnectionStatus _status = ConnectionStatus.Disconnected;
        public ConnectionStatus Status
        {
            get => _status;
            private set
            {
                if (_status == value) return;
                _status = value;
                ConnectionStatusChanged?.Invoke(_status);
            }
        }

        // ---- Lifecycle --------------------------------------------------------------------------

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        public void Start()
        {
            LoadToken();
            ConnectToWebSocket();
            StartCoroutine(PingRoutine());
            Debug.Log(ServerConfig.WebSocketUrl);
        }

        private void Update()
        {
            _websocket?.DispatchMessageQueue();

            if (!GameConfig.DebugMode) return;

            if (Input.GetKeyDown(KeyCode.S) && _simulateRoutine == null)
                _simulateRoutine = StartCoroutine(Simulate());

            if (Input.GetKeyDown(KeyCode.L))
                SimulateLiveBetAccepted();

            if (Input.GetKeyDown(KeyCode.C))
            {
                if (_simulateRoutine != null) StopCoroutine(_simulateRoutine);
                _simulateRoutine = null;
                CloseConnection();
            }
        }

        private void OnApplicationQuit() => Shutdown();
        private void OnDestroy() => Shutdown();

        private async void Shutdown()
        {
            _shouldReconnect = false;
            if (_websocket != null &&
                (_websocket.State == WebSocketState.Open || _websocket.State == WebSocketState.Connecting))
            {
                await _websocket.Close();
            }
        }

        private async void CloseConnection()
        {
            _shouldReconnect = true;
            if (_websocket != null &&
                (_websocket.State == WebSocketState.Open || _websocket.State == WebSocketState.Connecting))
            {
                await _websocket.Close();
            }
        }

        // ---- Token ------------------------------------------------------------------------------

        private void LoadToken()
        {
            if (!TokenVault.TryLoad(out string token))
            {
                Debug.Log("[Auth] No saved token. Will connect without one for new device registration.");
                return;
            }

            _jwtToken = token;
            JwtPayload payload = JwtDecoder.GetPayload(token);
            GameConfig.DeviceId = payload?.device_id ?? "";
            Debug.Log($"[Auth] Token loaded from {TokenVault.Store.Description}, device {GameConfig.DeviceId}");
        }

        // ---- Connection -------------------------------------------------------------------------

        public async void ConnectToWebSocket()
        {
            if (_isConnecting || (_websocket != null && _websocket.State == WebSocketState.Open))
                return;

            _isConnecting = true;
            Status = ConnectionStatus.Connecting;

            try
            {
                string url = string.IsNullOrEmpty(_jwtToken)
                    ? ServerConfig.WebSocketUrl
                    : $"{ServerConfig.WebSocketUrl}?token={_jwtToken}&version={GAME_VERSION}";

                var headers = new Dictionary<string, string> { { "Origin", ServerConfig.HttpBaseUrl } };

                _websocket = new WebSocket(url, headers);
                _websocket.OnOpen += HandleOpen;
                _websocket.OnError += HandleError;
                _websocket.OnClose += HandleClose;
                _websocket.OnMessage += bytes => ProcessMessage(Encoding.UTF8.GetString(bytes));

                await _websocket.Connect();
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to connect: {e.Message}");
                Status = ConnectionStatus.Error;
                _isConnecting = false;
                if (_shouldReconnect) StartCoroutine(ReconnectAfterDelay());
            }
        }

        private void HandleOpen()
        {
            Debug.Log("Connection open!");
            Status = ConnectionStatus.Connected;
            _isConnecting = false;
            _reconnectDelay = 1f;
        }

        private void HandleError(string error)
        {
            Debug.LogError($"Error! {error}");
            Status = ConnectionStatus.Error;
            _isConnecting = false;
        }

        private void HandleClose(WebSocketCloseCode code)
        {
            Debug.Log($"Connection closed! Code: {code}");
            Status = ConnectionStatus.Disconnected;
            _isConnecting = false;

            // Any live_bet still waiting for an answer will never get one on this connection.
            foreach (Player player in StateManager.Players)
                if (player.liveBetPending) StateManager.ClearLiveBet(player.slot);

            if (_shouldReconnect) StartCoroutine(ReconnectAfterDelay());
        }

        private IEnumerator ReconnectAfterDelay()
        {
            yield return new WaitForSeconds(_reconnectDelay);
            _reconnectDelay = Mathf.Min(_reconnectDelay * 1.5f, 30f);
            Debug.Log($"Attempting to reconnect in {_reconnectDelay} seconds...");
            ConnectToWebSocket();
        }

        private IEnumerator PingRoutine()
        {
            var wait = new WaitForSeconds(1f);
            while (true)
            {
                if (Status == ConnectionStatus.Connected && Time.time - _lastPingTime > PingInterval)
                {
                    SendPing();
                    _lastPingTime = Time.time;
                }
                yield return wait;
            }
        }

        // ---- Incoming ---------------------------------------------------------------------------

        private void ProcessMessage(string message)
        {
            try
            {
                if (PlainMessage.TryParse(message, out PlainMessage plain))
                {
                    HandlePlainMessage(plain);
                    return;
                }

                JObject data = JObject.Parse(message);
                string messageType = data["type"]?.ToString();

                // Some frames wrap the real payload: { "type": "message", "message": { "type": ..., "value": ... } }
                if (messageType == ServerMessageType.Message && data["message"] != null)
                {
                    data = (JObject)data["message"];
                    messageType = data["type"]?.ToString();
                }

                if (GameConfig.DebugMode)
                    JSONReceived?.Invoke(message);

                JToken value = data["value"];

                switch (messageType)
                {
                    case ServerMessageType.ActivationKey: HandleActivationKey(value); break;
                    case ServerMessageType.TokenUpdated: HandleTokenUpdated(value); break;
                    case ServerMessageType.Refresh: HandleRefresh(value); break;
                    case ServerMessageType.Init: HandleInit(value); break;
                    case ServerMessageType.NewBalance: HandleNewBalance(value); break;
                    case ServerMessageType.Message: HandleServerMessage(value); break;
                    case ServerMessageType.Jackpot: HandleJackpot(value); break;
                    case ServerMessageType.BlackHole: HandleBlackHole(value); break;
                    case ServerMessageType.Pong:
                        PongReceived?.Invoke(value["clientTime"].Value<long>(), value["serverTime"].Value<long>());
                        break;
                    case ServerMessageType.Plinko:
                        break; // not used by this client
                    default:
                        Debug.Log($"Unhandled message type: {messageType}\nMessage content: {message}");
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Error processing message: {e.Message}\nMessage content: {message}");
            }
        }

        private void HandlePlainMessage(PlainMessage plain)
        {
            switch (plain.Type)
            {
                case PlainMessage.Kind.State:
                    if (PlainMessage.TryMapState(plain.Code, out GameStatusEnum status))
                    {
                        GameConfig.Status = status; // before the event, so handlers see the new state
                        GameConfig.SetBlackHole(false); // a black hole never outlives the round state it happened in
                        if (status == GameStatusEnum.Betting) GameConfig.SetMultiplier(1f); // new round starts from 1.00x
                        _stateChanged = true;
                        GameStateReceived?.Invoke(status);
                    }
                    break;

                case PlainMessage.Kind.Multiplier:
                    PublishOdd(plain.Odd);
                    break;

                case PlainMessage.Kind.MultiplierWithGame:
                    PublishOdd(plain.Odd);
                    TrackGameId(plain.GameId);
                    break;
            }
        }

        private void PublishOdd(string odd)
        {
            // Config first so every OddsReceived listener already sees the new GameConfig.CurrentMultiplier.
            if (Numeric.TryParse(odd, out float value))
                GameConfig.SetMultiplier(value);
            OddsReceived?.Invoke(odd);
        }

        private void TrackGameId(string gameId)
        {
            // NOTE: _stateChanged is only ever cleared inside the branch below, which needs it to be false
            // already, so as written this "new game id without a state frame" recovery cannot fire. Behaviour
            // is kept exactly as shipped; see the README notes before changing it.
            bool gameIdChanged = GameConfig.CurrentGameId != "" && GameConfig.CurrentGameId != gameId;

            if (GameConfig.CurrentGameId != "" && !_stateChanged)
            {
                if (gameIdChanged)
                {
                    _stateChanged = false;
                    ClearReceived?.Invoke(gameId);
                    GameConfig.CurrentGameId = gameId;
                    StateManager.SetAllBetsToIdle();
                }
            }
            else
            {
                GameConfig.CurrentGameId = gameId;
            }
        }

        private void HandleActivationKey(JToken value)
        {
            string activationKey = value["activationKey"].ToString();
            string uuid = value["uuid"].ToString();
            _deviceId = uuid;
            Debug.Log($"Activation Key received: {activationKey} for device: {uuid}");
            ActivationKeyReceived?.Invoke(activationKey, uuid);
        }

        private void HandleTokenUpdated(JToken value)
        {
            string newToken = value["jwt_token"].ToString();
            _deviceId = value["uuid"].ToString();
            _jwtToken = newToken;

            TokenVault.TrySave(newToken);
            LoadToken();
            CloseConnection(); // reconnect with the new token
        }

        private void HandleRefresh(JToken value)
        {
            if (value["players"] == null) return;

            var players = JsonConvert.DeserializeObject<List<RefreshPlayer>>(value["players"].ToString());
            for (int i = 1; i <= players.Count; i++)
                StateManager.AddPlayer(i, players[i - 1].PlayerId, players[i - 1].AccountBalance);

            PlayersRefreshed?.Invoke(players);
        }

        private void HandleInit(JToken value)
        {
            // Live betting: highest multiplier at which a player may still join a running round.
            JToken maxLiveOdd = value["max_live_odd"] ?? value["maxLiveOdd"];
            if (maxLiveOdd != null && Numeric.TryParse(maxLiveOdd.ToString(), out float maxLive))
                GameConfig.SetMaxLiveOdd(maxLive);
            else if (!GameConfig.LiveBettingConfigured){
                GameConfig.SetMaxLiveOdd(10);
                Debug.LogWarning("[LiveBet] 'init' carried no max_live_odd - joining a running round stays disabled.");
            }
            if (value["history"] == null) return;

            var history = JsonConvert.DeserializeObject<List<float>>(value["history"].ToString());

            goldJP = (value["bonanza"] ?? value["gold"])?.ToString() ?? "0";
            JackpotConfigReceived?.Invoke("gold", goldJP);

            silverJP = (value["splash"] ?? value["silver"])?.ToString() ?? "0";
            JackpotConfigReceived?.Invoke("silver", silverJP);

            platinumJP = (value["glamorous"] ?? value["platinum"])?.ToString() ?? "0";
            JackpotConfigReceived?.Invoke("platinum", platinumJP);

            platinumJP2 = (value["bombastic"] ?? value["bronze"])?.ToString() ?? "0";
            JackpotConfigReceived?.Invoke("bronze", platinumJP2);

            GameConfig.GameSpeed = Numeric.ParseOr(value["speed"]?.ToString(), GameConfig.GameSpeed);
            HistoryReceived?.Invoke(history);
        }

        private void HandleNewBalance(JToken value)
        {
            string playerId = value["player_id"].ToString();
            string balance = value["balance"].ToString();
            string transactionAmount = value["transaction_amount"].ToString();
            // The reason for the change. LIVE_BETTING is reported as the source; fall back to "type" in case the
            // server names it that way.
            string source = value["source"]?.ToString() ?? value["type"]?.ToString() ?? "";
            if (!BalanceSource.Is(source, BalanceSource.LiveBetting) && BalanceSource.Is(value["type"]?.ToString(), BalanceSource.LiveBetting))
                source = BalanceSource.LiveBetting;
            bool success = value["success"].Value<bool>();

            List<string> meta = value["meta"]?.ToObject<List<string>>() ?? new List<string>();

            if (BalanceSource.Is(source, BalanceSource.LiveBetting))
            {
                HandleLiveBetAccepted(playerId, success, meta);
            }
            else if (meta.Count >= 2)
            {
                NotifyPlayer?.Invoke(playerId, meta[0], meta[1]);
            }

            BalanceChanged?.Invoke(playerId, balance, source, success, transactionAmount);
        }

        /// <summary>
        /// LIVE_BETTING meta is [start_odd, stake]. This is NOT a win/lose popup, so it deliberately does not go through
        /// NotifyPlayer. The live info is stored before BalanceChanged fires so UI refreshed by that event already has it.
        /// </summary>
        private void HandleLiveBetAccepted(string playerId, bool success, List<string> meta)
        {
            Player player = StateManager.GetPlayerByPlayerId(playerId);

            if (!success)
            {
                if (player != null) StateManager.ClearLiveBet(player.slot);
                return;
            }

            if (meta.Count < 2 || !Numeric.TryParse(meta[0], out float startOdd) || !Numeric.TryParse(meta[1], out float stake))
            {
                Debug.LogError($"[LiveBet] LIVE_BETTING without a usable [start_odd, stake] meta: [{string.Join(", ", meta)}]");
                if (player != null) StateManager.ClearLiveBet(player.slot);
                return;
            }

            if (player != null)
                StateManager.ConfirmLiveBet(player.slot, startOdd, stake);

            LiveBetJoined?.Invoke(playerId, startOdd, stake);
        }

        private void HandleServerMessage(JToken value)
        {
            MessageReceived?.Invoke(value["message"].ToString(), value["time"].ToString());
        }

        private void HandleJackpot(JToken value)
        {
            JackpotReceived?.Invoke(
                value["type"].ToString(),
                value["value"].ToString(),
                Numeric.ParseOr(value["duration"].ToString(), 0f),
                value["message"]?.ToString());
        }

        private void HandleBlackHole(JToken value)
        {
            float duration = value["duration"].Value<float>();
            string status = value["status"].Value<string>();
            float gameSpeed = value["game_speed"].Value<float>();

            Debug.Log($"{status}, {gameSpeed}, {duration}");
            RaiseBlackHole(status, gameSpeed, duration);
        }

        private void RaiseBlackHole(string status, float gameSpeed, float duration)
        {
            GameConfig.SetBlackHole(status == "start");
            BlackHoleReceived?.Invoke(status, gameSpeed, duration);
        }

        // ---- Outgoing ---------------------------------------------------------------------------

        private async void Send(string json, string what)
        {
            if (Status != ConnectionStatus.Connected || _websocket == null) return;

            try
            {
                await _websocket.SendText(json);
            }
            catch (Exception e)
            {
                Debug.LogError($"Error sending {what}: {e.Message}");
            }
        }

        public async void SubmitActivationKey(string activationKey)
        {
            try
            {
                string jsonBody = JsonConvert.SerializeObject(new { activation_key = activationKey, device_id = _deviceId });

                using (var request = new UnityWebRequest($"{ServerConfig.HttpBaseUrl}/api/activate-device/", "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("Origin", ServerConfig.HttpBaseUrl);

                    await request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                        Debug.Log("Activation key submitted successfully");
                    else
                        Debug.LogError($"Failed to submit activation key: {request.error}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Error submitting activation key: {e.Message}");
            }
        }

        public async void SendPing()
        {
            if (Status != ConnectionStatus.Connected) return;

            try
            {
                string message = JsonUtility.ToJson(new PingMessage
                {
                    type = "ping",
                    timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    version = GAME_VERSION
                });

                Debug.Log("sending ping... " + message);
                await _websocket.SendText(message);
            }
            catch (Exception e)
            {
                Debug.LogError($"Error sending ping: {e.Message}");
            }
        }

        public void CashIn(string playerId, string amount)
        {
            if (!Numeric.TryParse(amount, out float value)) return;
            Send(OutgoingMessages.CashIn(playerId, value), "cash in");
        }

        /// <summary>
        /// Left click on a seat. What it does depends on the round: place a bet while betting is open, cancel it,
        /// cash out while the plane is flying, or - for a seat that is not in the round - join live.
        /// </summary>
        public void Bet(Player player)
        {
            if (Status != ConnectionStatus.Connected || player == null) return;

            GameStatusEnum round = GameConfig.Status;

            if (player.betStatus == PlayerBetStatusEnum.BETTING && round == GameStatusEnum.Betting)
            {
                CancelBet(player);
            }
            else if (player.betStatus == PlayerBetStatusEnum.IDLE && round == GameStatusEnum.Betting)
            {
                if (player.accountBalance < player.playerPlayLevel)
                    StateManager.ShowInsufficient(player);

                Send(OutgoingMessages.CashIn(player.playerId, player.playerPlayLevel), "bet");
            }
            else if (player.betStatus == PlayerBetStatusEnum.BETTING && round == GameStatusEnum.Running)
            {
                CashOut(player);
            }
            else if (player.betStatus == PlayerBetStatusEnum.IDLE && round == GameStatusEnum.Running)
            {
                LiveBet(player);
            }
        }

        /// <summary>
        /// Joins the round that is already running (event type "live_bet"). Only sent when
        /// <see cref="LiveBetRules"/> allows it: the plane is below max_live_odd, the balance covers the play level,
        /// and the seat is not already in the round. The server answers with a newBalance / LIVE_BETTING event.
        /// </summary>
        public void LiveBet(Player player)
        {
            if (Status != ConnectionStatus.Connected || player == null) return;

            LiveBetRules.Eligibility eligibility = LiveBetRules.Evaluate(
                player, GameConfig.Status, GameConfig.CurrentMultiplier, GameConfig.MaxLiveOdd, GameConfig.BlackHoleActive);

            if (eligibility != LiveBetRules.Eligibility.Eligible)
            {
                if (eligibility == LiveBetRules.Eligibility.InsufficientBalance)
                    StateManager.ShowInsufficient(player);
                Debug.Log($"[LiveBet] slot {player.slot} not sent: {eligibility}");
                return;
            }

            if (!StateManager.BeginLiveBet(player.slot)) return;

            StartCoroutine(ReleaseLiveBetIfUnanswered(player.slot));
            Send(OutgoingMessages.CashIn(player.playerId, player.playerPlayLevel), "bet");
            // Send(OutgoingMessages.LiveBet(player.playerId, player.playerPlayLevel), "live bet");
        }

        private IEnumerator ReleaseLiveBetIfUnanswered(int slot)
        {
            yield return new WaitForSeconds(liveBetTimeoutSeconds);

            Player player = StateManager.GetPlayer(slot);
            if (player != null && player.liveBetPending)
            {
                Debug.LogWarning($"[LiveBet] slot {slot}: no answer from the server, releasing the seat.");
                StateManager.ClearLiveBet(slot);
            }
        }

        public void CashOut(Player player) => Send(OutgoingMessages.CashOut(player.playerId, player.playerPlayLevel), "cash out");

        public void CancelBet(Player player) => Send(OutgoingMessages.Cancel(player.playerId, player.playerPlayLevel), "cancel");

        public void RequestJackpot() => Send(OutgoingMessages.Jackpot(), "jackpot request");

        // ---- Debug simulation (S / L keys, debug builds only) -----------------------------------

        private IEnumerator Simulate()
        {
            BalanceChanged?.Invoke("071105e4-b321-4f27-8437-99a3d994071d", "100.00", "CASHIN", true, "100.00");
            BalanceChanged?.Invoke("9d7f52f3-f58d-40b7-bcc7-78e9f161a177", "100.00", "CASHOUT", true, "100.00");
            BalanceChanged?.Invoke("cad540fc-6fd2-4183-935c-70e04854a565", "50.00", "BETTING", true, "50.00");
            yield return new WaitForSeconds(3);
            NotifyPlayer?.Invoke("cad540fc-6fd2-4183-935c-70e04854a565", "WON", "100.00");
            BalanceChanged?.Invoke("cad540fc-6fd2-4183-935c-70e04854a565", "150", "WON", true, "100.00");
            yield return new WaitForSeconds(3);
            RaiseBlackHole("start", 1, 10);
            yield return new WaitForSeconds(9);
            NotifyPlayer?.Invoke("071105e4-b321-4f27-8437-99a3d994071d", "Bonanza", "5000.00");
            JackpotReceived?.Invoke("Bonanza", "KES.5000", 8, "Test Shop 2 Just Won Bonanza of KES.5000");
        }

        /// <summary>Feeds a fake LIVE_BETTING newBalance frame for the first seat that has an account (press L).</summary>
        private void SimulateLiveBetAccepted()
        {
            Player player = StateManager.Players.Find(p => p.DeviceConnected && !string.IsNullOrEmpty(p.playerId));
            if (player == null)
            {
                Debug.Log("[LiveBet] simulate: no connected seat with a player id.");
                return;
            }

            float startOdd = Mathf.Max(1f, GameConfig.CurrentMultiplier);
            float stake = player.playerPlayLevel;
            var frame = new JObject
            {
                ["type"] = ServerMessageType.NewBalance,
                ["value"] = new JObject
                {
                    ["player_id"] = player.playerId,
                    ["balance"] = Numeric.Format(player.accountBalance - stake),
                    ["transaction_amount"] = Numeric.Format(stake),
                    ["source"] = BalanceSource.LiveBetting,
                    ["success"] = true,
                    ["meta"] = new JArray(Numeric.Format(startOdd), Numeric.Format(stake))
                }
            };

            ProcessMessage(frame.ToString());
        }
    }
}
