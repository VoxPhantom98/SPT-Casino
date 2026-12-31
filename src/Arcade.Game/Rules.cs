using System;
using System.Linq;

namespace Casino.Arcade;

public static class ArcadeWagers
{
    public static long AllIn(long balance, long maximum) => Math.Max(0, Math.Min(balance, maximum)) / 2 * 2;
    public static long MaximumCrapsWager(long balance)
    {
        // The existing bank represents balances and each credit with signed 32-bit integers.
        // Leave room for the full 3.5x return; this is an arithmetic boundary, not a table cap.
        long creditBound = (long)int.MaxValue * 2 / 7;
        long balanceBound = Math.Max(0, int.MaxValue - balance) * 2 / 5;
        return Math.Min(creditBound, balanceBound) / 2 * 2;
    }
}

public record DiceResult(int Die1, int Die2, int Point, string Outcome)
{
    public int Total => Die1 + Die2;
    public bool Finished => Outcome != "Point";
}

public static class Craps
{
    public static long Payout(int stake, int previousPoint, bool won)
    {
        if (stake <= 0) throw new ArgumentOutOfRangeException(nameof(stake));
        if (!won) return 0;
        // Come-out returns 2x; hitting a point returns the stake plus 2.5x profit.
        // New wagers are even. An older held odd wager rounds only its half-unit down.
        return previousPoint == 0 ? checked(stake * 2L) : checked(stake * 7L / 2);
    }
    public static DiceResult Resolve(int point, int a, int b)
    {
        if (a is < 1 or > 6 || b is < 1 or > 6) throw new ArgumentOutOfRangeException(nameof(a));
        if (point != 0 && point is not (4 or 5 or 6 or 8 or 9 or 10)) throw new ArgumentOutOfRangeException(nameof(point));
        int total = a + b;
        if (point == 0)
            return new(a, b, total is 7 or 11 or 2 or 3 or 12 ? 0 : total,
                total is 7 or 11 ? "Win" : total is 2 or 3 or 12 ? "Lose" : "Point");
        return new(a, b, point, total == point ? "Win" : total == 7 ? "Lose" : "Point");
    }
}

public static class FortuneWheel
{
    // Twice the multiplier. Integer arithmetic avoids floating point payout drift.
    public const string DistributionId = "balanced-wheel-95-v1";
    public static readonly int[] Weights = [44, 16, 20, 10, 4, 3, 1, 1, 1];
    public static readonly int[] TwiceMultipliers = [0, 1, 2, 3, 4, 6, 10, 20, 40];
    public const int Spaces = 100;
    public static int MaximumWager(bool roubles) => roubles ? 100_000 : 500;
    public static bool AllowsWager(bool roubles, long stake) =>
        stake >= (roubles ? 5_000 : 50) && stake <= MaximumWager(roubles) && stake % 2 == 0;
    public static double ReturnToPlayer => Weights.Zip(TwiceMultipliers, (w, m) => w * m).Sum() / 200d;
    public static int TwiceMultiplierAt(int sector)
    {
        if (sector is < 0 or >= Spaces) throw new ArgumentOutOfRangeException(nameof(sector));
        // Disperse jackpots and low returns around the wheel; 37 and 100 are coprime.
        int index = (sector * 37) % Spaces;
        for (int i = 0; i < Weights.Length; i++)
        {
            if (index < Weights[i]) return TwiceMultipliers[i];
            index -= Weights[i];
        }
        throw new InvalidOperationException("Invalid wheel layout");
    }
    public static long Payout(int stake, int sector)
    {
        if (stake <= 0 || stake % 2 != 0) throw new ArgumentOutOfRangeException(nameof(stake), "Use an even wager for exact half-bet payouts.");
        return checked((long)stake * TwiceMultiplierAt(sector) / 2);
    }
}
