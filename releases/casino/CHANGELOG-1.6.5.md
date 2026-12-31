# SPT Casino 1.6.5

Rebalances **Fortune Wheel** and raises its rouble maximum to **100,000**.

## Fortune Wheel

The 50x, 100x and 1,000x prizes in 1.6.4 made the wheel pay far too much. They are
now **5x, 10x and 20x**, with the same number of spaces and the same chance of a
small win. Theoretical return is **95%**, down from 1,210%.

| Return | Spaces |
| --- | ---: |
| 0x | 44 |
| 0.5x | 16 |
| 1x | 20 |
| 1.5x | 10 |
| 2x | 4 |
| 3x | 3 |
| 5x | 1 |
| 10x | 1 |
| 20x | 1 |

All 100 spaces are equally likely. Returns include the stake. Twenty percent of
spins make a profit, twenty percent return the stake, and sixty percent lose some
or all of it. Results vary by session; the 95% return is a long-term average.

Roubles: **5,000-100,000** per spin. Dollars and euros remain **50-500**. MAX BET
uses the new rouble limit. A 100,000-rouble jackpot returns **2,000,000 total**.

The wheel, legend, lobby description and server payouts use the same prizes. Old
clients cannot wager against the changed rules. Saved balances and statistics are
retained; previous results are not displayed against the new wheel.

## Installing

Close the game and stop the server. Extract `SPT_CasinoV1.6.5.zip` into your SPT
folder and overwrite the mod files. For Fika, update **BepInEx** on every playing
client and **SPT_Runtime** on the server. Both sides need this update.

Keep your existing configuration and `data` folder. This is the complete package
for **SPT 5.0.x**. Craps and the original games retain their existing rules.

## Validation

Payout, currency, saved-state, replay, version compatibility and maximum-wager
checks pass, including a 100,000-rouble spin returning a 2,000,000 jackpot. All 100
landing positions, prize colors and legend entries match the server distribution.
Live client/server and Fika testing is still required.
