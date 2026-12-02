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
      Auth/                 TokenVault -> DPAPI-encrypted token in Windows Credential Manager, login.txt logout switch, legacy migration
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

The device JWT is encrypted with Windows DPAPI and the encrypted bytes are stored in the Windows Credential Manager
(entry `Slingtone/DeviceToken`). No token file is written. The log directory
(`%LocalAppData%\..\LocalLow\atom\slingtone`) holds only:

- `login.txt` - the "logged in" switch. Its content is a random number 1-14000 (just to be non-empty).

Startup order:
1. A token in an old file (`log.txt` / `start.log`) is decrypted, moved into the Credential Manager, `login.txt` is created, and the
   old file is deleted (token-only file) or redacted (a log with other content). The user stays logged in.
2. Otherwise, if `login.txt` exists, the token is decrypted from the Credential Manager.
3. Otherwise the stored credential is wiped and the game connects without a token, so the server issues new credentials.

Every `tokenUpdated` event is encrypted into the Credential Manager and creates `login.txt` if missing.
**Log out by deleting `login.txt`.** Plain-text entries from the earlier Credential Manager build are re-encrypted automatically on first load.

## Animation architecture (why the old UI got stuck)

Old code tweened the same header / balance widgets from several places and "restored" them in completion callbacks, which
never run when a tween is cancelled. Now every visual is a pure function of (player data, time), recomputed each frame:
`HeaderAnimator` layers pulse > blink > resting colour, `AnimatedNumberText` chases a target, `FadeOverlay` / `WinChip`
chase a goal. Starting a new animation only changes a goal, so nothing can be left half-finished.

## Known behaviour kept as shipped

`AviatorWebSocketClient.TrackGameId`: `_stateChanged` is never cleared, so the "new game id without a state frame" recovery
(`ClearReceived`) cannot fire. Left unchanged on purpose; fix only after confirming the server protocol.

## Styling the live bet chip

The chip's whole look is data: `Assets/_Project/Resources/LiveBetPromptStyle.asset` (type `LiveBetPromptStyle`). It is
loaded automatically; to use a different one, create it via *Assets > Create > Slingtone > Live Bet Prompt Style* and drag it
onto `PlayerStatusUIGenerator > Live Bet Chip > Live Bet Style`.

Three faces - **Prompt** (join), **Pending** (joining...), **Live** (own multiplier) - each with:
`Background` sprite + tint + material, `Overlay` sprite (border / shine), `Icon`, and title / subtitle `Format`, font, TMP material
preset, size, style, colour and outline. Texts accept `{level}` `{odd}` `{stake}` `{multiplier}`. Shared settings: size, position,
padding, fade / colour-blend time, pop-in scale. The code that builds the chip is `PlayerPanelBuilder.BuildLivePrompt`; the behaviour
is `LiveBetPrompt`.

The chip is hidden (and a join is refused by `LiveBetRules`) when: the seat is not idle or already played this round (bet / win /
lose), a black hole is running, the round is not running, the odd is at `max_live_odd`, or the balance is below the play level.

## Planets

`PlanetParallax` (on the `planets` object) lists every planet as a layer. Per planet: **Allow Rotation** (untick = never rotates),
**Speed**, Depth, Run Direction / Distance, Pointer Shift, Bob, Spin Speed. Globals: Run Seconds, Return Seconds, **Speed Scale**,
Distance Scale, Bob Speed Scale. The plane hides while the betting counter shows (`PlaneCurveMover > Hide During Betting`).
