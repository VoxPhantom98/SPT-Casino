# SPT Casino

A casino for **SPT 5.0.x**. One CASINO tab opens a lobby with eight tables.

| Table | How it plays |
| --- | --- |
| **Blackjack** | Twenty-one against the dealer. |
| **Poker** | No-limit hold'em against bots with names from the game's PMC nickname list. |
| **Roulette** | A single-zero European wheel and a full betting cloth. |
| **Slots** | Five reels, 243 ways, AUTO and SPEED. Roubles, dollars or euros. |
| **Horse Racing** | Eight runners over three distances. Win, place, show, exacta and quinella bets. Roubles, dollars or euros. |
| **Casino War** | High card wins; on a tie, go to war or surrender. Optional tie bet, AUTO and SPEED. |
| **Craps** | Physical dice on a distressed felt tray. Set a point and hit it before a seven. ALL IN and saved statistics. |
| **Fortune Wheel** | A large color-coded wheel with prizes up to 20x, a clickable center and spin sound. |

Wagers use currency from your **stash**, not your equipped gear. Winnings return to
the stash, or arrive by message when the stash cannot hold them. There is no separate
chip balance to cash out.

The original tables retain their rules. Roulette has a 2.70% house edge, Slots returns
92.51%, and Horse Racing has a 6% house edge. The new tables use custom payouts:
a craps point win returns 3.5x including the stake, and the Fortune Wheel's theoretical
return is 95%. See the [1.6.5 changelog](releases/casino/CHANGELOG-1.6.5.md) for
the wheel distribution and wager limits. Craps rules are in the [1.6.4 changelog](releases/casino/CHANGELOG-1.6.4.md).

## Installing

Download **SPT_CasinoV1.6.5.zip** from [Releases](https://github.com/VoxPhantom98/SPT-Casino/releases/latest).
Close the game and stop the server, then extract into your SPT folder and overwrite
the mod files. Keep your existing casino configuration and `data` folder.

For **Fika**, install `BepInEx/plugins/Casino` on every playing client and
`SPT_Runtime/user/mods/Casino` on the server. Update both sides together. The wheel
refuses mismatched client/server rules before taking a wager.

If you still have the old standalone Blackjack, Poker, Roulette or Slots mods,
remove those duplicate installations. They are included in Casino now.

The client logs `[Casino] client loaded` in `BepInEx/LogOutput.log`; the server
prints the Casino version at startup. This release targets SPT 5.0.x. Older SPT
4.1.x downloads remain on their original releases.

## Playing

Click **CASINO** on the out-of-raid menu bar. Escape leaves a table and returns to
the lobby; Escape again closes the casino. The first visit shows a welcome card.

Craps and Fortune Wheel take roubles, dollars or euros. Choose the currency before
placing a wager. An active craps point retains its original stake and currency until
the round finishes. Closing the table does not discard the saved point.

Craps, Blackjack, Slots and Casino War have statistics buttons. The wheel shows
the last five spins from the current visit, including the amount returned and net gain.

### Settings

F12 opens BepInEx's configuration manager. Menu placement, Poker buy-in and the
existing tables' maximum-wager options remain available. Per-table server logging
is configured in the JSON files beside the server DLLs.

## Known issues

The new tables and SPT 5.0 port need more live client/server and Fika testing.
Automated payout, saved-state, currency and replay checks pass, and the client's
static IL2CPP scan is clean. Please report problems with the relevant client and
server logs.

Craps dice are simulated by the playing client; the server does not independently
verify their physical result. The wheel's 100 equally likely outcomes are selected
on the server.

## Building

Requires the **.NET 10 SDK** and a local **SPT 5.0** installation for its assemblies.
Use the existing casino packaging entry point:

```powershell
./scripts/casino/pack.ps1 -SPTPath 'C:\path\to\SPT' -Zip
```

The script builds the client and every server assembly, checks the artwork and
settings, and writes `releases/casino/SPT_CasinoV1.6.5.zip`. ZIPs are attached to
GitHub releases and are not committed to the repository.

To run the new table checks:

```powershell
$env:SPT5_DIR = 'C:\path\to\SPT'
dotnet run --project tests/Arcade.Server.Checks/Tests.csproj -c Release
dotnet run --project tests/WheelPresentationChecks/WheelPresentationChecks.csproj -c Release
```

## How it is laid out

One client plugin compiles the table panels and shared drawing code. One server mod
folder holds the metadata, the original tables' game/server assemblies and
`Casino.ExtraGames.Server.dll` for Craps and Fortune Wheel.

Rules live under `src/<Table>.Game`, server routes under `src/<Table>.Server`, and
panels under `src/<Table>.Client`. The two new tables share `src/Arcade.Game` and
`src/Arcade.Server`; their client views live in `src/Casino.Client`.

## Credits and licence

Original SPT Casino by **JoelHauser**. Maintained and updated by **VoxPhantom98**.
Licensed under [MIT](LICENSE).
