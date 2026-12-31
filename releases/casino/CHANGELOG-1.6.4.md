# SPT Casino 1.6.4

SPT 5.0 support and two new tables: **Craps** and **Fortune Wheel**.

## Craps

Roll two physical dice across a worn olive felt tray. Dice collide with each other and
the tray; their resting faces determine the result. The dice have a distressed ivory
finish and use a recorded roll sound with subtle variation.

Come-out 7 or 11 pays 2x including your wager; 2, 3 or 12 loses. Any other total sets
the point. Hit that point before a 7 to receive 3.5x including your wager. An 11 after
the point keeps the round going.

Roubles, dollars and euros, an ALL IN button, and saved per-currency statistics.
The normal table maximum is removed; wagers still respect your balance, even-number
settlement and the bank's supported balance size. A saved point retains its original
currency and stake when you leave the table.

## Fortune Wheel

A larger wheel with color-coded prizes, smooth slowdown, a landing highlight and a
display of both the amount returned and the net result. Click **SPIN** or the center
hub. Pointer clicks follow the wheel as it slows. The lobby uses a matching distressed
wheel icon, and the last five spins remain visible during your visit.

The wheel has 100 equally likely spaces:

| Return | Spaces |
| --- | ---: |
| 0x | 44 |
| 0.5x | 16 |
| 1x | 20 |
| 1.5x | 10 |
| 2x | 4 |
| 3x | 3 |
| 50x | 1 |
| 100x | 1 |
| 1,000x | 1 |

Returns include the original wager. This custom paytable returns **1,210%** in
theory. Twenty percent of spins make a profit, twenty percent return the original
stake, and sixty percent lose some or all of the stake. The rare jackpots account
for most of the theoretical return; a single session can vary substantially.

Roubles: 5,000-50,000 per spin. Dollars and euros: 50-500. Use even wagers for exact
half-stake returns. The client and server must use matching wheel rules; incompatible
versions are refused before a wager is taken.

## Also

- Updated the casino for the SPT 5.0 IL2CPP client and server.
- Reworked recovery of the CASINO tab after returning from a raid.
- Fixed initial currency selection on the two new tables.
- Included the complete table, card, chip and lobby artwork.
- Preserved saved balances, statistics and active craps points when updating.

## Installing

Close the game and stop the server. Extract `SPT_CasinoV1.6.4.zip` into your SPT
folder and overwrite the mod files. The ZIP contains the complete client and server.
For Fika, put **BepInEx** on every playing client and **SPT_Runtime** on the server.
Update both sides together. Keep your existing casino configuration and `data`
folder; do not delete the ledgers or reset your profile.

This release targets **SPT 5.0.x**. The older 4.1.x releases remain available.

## Validation

The new table payout, currency, saved-state, statistics, version compatibility and
replay checks pass, including maximum-jackpot and balance-overflow cases. All 100
wheel landing positions and the legend match the server paytable. The client static
IL2CPP scan is clean. Full live client/server and Fika testing is still required.
