namespace Casino.ExtraGames;

public sealed class ArcadeMoneyStatistics
{
    public long Staked { get; set; }
    public long Returned { get; set; }
    public long Net => Returned - Staked;
}

public sealed class ArcadeStatistics
{
    public long RoundsPlayed { get; set; }
    public long Rolls { get; set; }
    public long Wins { get; set; }
    public long Losses { get; set; }
    public long Pushes { get; set; }
    public Dictionary<string, ArcadeMoneyStatistics> ByCurrency { get; set; } = [];

    public void Record(Seat result, bool completed)
    {
        if (result.Game == "craps") Rolls++;
        if (!completed) return;
        RoundsPlayed++;
        if (result.Paid > result.Stake) Wins++;
        else if (result.Paid < result.Stake) Losses++;
        else Pushes++;
        if (!ByCurrency.TryGetValue(result.Wallet, out var money))
            ByCurrency[result.Wallet] = money = new ArcadeMoneyStatistics();
        money.Staked += result.Stake;
        money.Returned += result.Paid;
    }
}
