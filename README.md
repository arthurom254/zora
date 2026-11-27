C:\ProgramData\Unity\Unity_lic.ulf
https://game.ci/docs/github/activation/

# Slingtone

## Project layout

```
Assets/
  _Project/                 everything we wrote
    Art/  Prefabs/  Resources/  Scenes/  Settings/
    Scripts/                (all runtime code is in namespace `Slingtone`)
      Core/                 MonoSingleton, GameConfig (live server config + round state), ServerConfig, Numeric
      Domain/               Player, enums, LiveBetRules, PlayLevelLadder   (no Unity dependencies)
      State/                StateManager - the seats, one event per change
      Auth/                 TokenVault -> Windows DPAPI-encrypted token.dat, login.txt logout switch, legacy migration
      Net/                  AviatorWebSocketClient, OutgoingMessages (wire format), PlainMessage, ServerMessages
      Mouse/                ManyMouseManager (native DLL), MouseCommandHandler (click / wheel -> commands)
      Ui/Panels/            per-seat panels: PlayerStatusUIGenerator, PlayerPanelView/Builder, HeaderAnimator,
                            AnimatedNumberText, FadeOverlay, LiveBetPrompt, WinOverlayController, WinChip
      Ui/Hud/               multiplier, history, jackpots, activity feed ...
      Gameplay/             GameManager, PlaneCurveMover, comets, ...
      Fx/                   space parallax, black hole, fireworks, ScreenTrauma, PointerSteer, SceneEventFeeder
      Platform/ Diagnostics/ Editor/
  ThirdParty/               LeanTween, Sprite Shaders Ultimate
  Plugins/                  manymouse.dll  (Git LFS - run `git lfs pull`)
```

## Live betting

* Server `init` message may carry `max_live_odd`. While a round is **running**, the multiplier is **below** it, and a
  seat has an account with balance >= play level, that seat's panel shows "JOIN LIVE BET - click to join".
* Left click sends `{"type":"live_bet","value":{"user_id":<player_id>,"amount":<play level>}}`
  (`OutgoingMessages.LiveBet`, `AviatorWebSocketClient.LiveBet`).
* The server answers with `newBalance` / `LIVE_BETTING`, `meta = [start_odd, stake]`. The panel then shows the seat's own
  multiplier = current multiplier - start_odd (`LiveBetRules.PlayerMultiplier`), and left click cashes out as usual.
* Debug builds: press **L** to feed a fake LIVE_BETTING frame for the first seat with an account.

## Mouse

Left click: bet / cancel / cash out / join live. Right click: next play level (wraps). **Wheel: play level up / down one
step (10, 20, 50, 100, 200, 500), stops at the ends.**

## Token storage and login

Files live in the log directory (`%LocalAppData%\..\LocalLow\atom\slingtone`):

- `token.dat` - the device JWT, encrypted with Windows DPAPI (current Windows user only).
- `login.txt` - the "logged in" switch. Its content is a random number 1-14000 (just to be non-empty).

Startup order:
1. A token in an old file (`log.txt` / `start.log`) is decrypted, moved into `token.dat`, `login.txt` is created, and the
   old file is deleted (token-only file) or redacted (a log with other content). The user stays logged in.
2. Otherwise, if `login.txt` exists, the token is decrypted from `token.dat`.
3. Otherwise the stored token is wiped and the game connects without a token, so the server issues new credentials.

Every `tokenUpdated` event is encrypted into `token.dat` and creates `login.txt` if missing.
**Log out by deleting `login.txt`.** Tokens from the earlier Credential Manager build are imported once automatically.

## Animation architecture (why the old UI got stuck)

Old code tweened the same header / balance widgets from several places and "restored" them in completion callbacks, which
never run when a tween is cancelled. Now every visual is a pure function of (player data, time), recomputed each frame:
`HeaderAnimator` layers pulse > blink > resting colour, `AnimatedNumberText` chases a target, `FadeOverlay` / `WinChip`
chase a goal. Starting a new animation only changes a goal, so nothing can be left half-finished.

## Known behaviour kept as shipped

`AviatorWebSocketClient.TrackGameId`: `_stateChanged` is never cleared, so the "new game id without a state frame" recovery
(`ClearReceived`) cannot fire. Left unchanged on purpose; fix only after confirming the server protocol.
