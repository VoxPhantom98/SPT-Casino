namespace Casino.Client;

internal static class ExtraGameCurrency
{
    internal static bool HoldsWallet(string viewGame, string seatGame, string phase, long stake)
        => viewGame == seatGame && stake > 0 && phase is "Point" or "Rolling";

    internal static bool CanChoose(string viewGame, string seatGame, string phase, long stake, bool busy, bool showingStats)
        => !busy && !showingStats && phase != "Pending" && !HoldsWallet(viewGame, seatGame, phase, stake);
}
