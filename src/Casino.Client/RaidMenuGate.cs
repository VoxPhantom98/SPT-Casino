namespace Casino.Client;

// A stopped raid can leave a valid world object behind. Remember that this world
// actually ran before treating its stopped/menu state as a completed raid.
internal sealed class RaidMenuGate
{
    private int _world;
    private bool _sawRunningGame;

    internal bool InRaid(int world, bool active, bool nonRaidWorld, bool gameExists, bool gameStopped, bool menuVisible)
    {
        if (world == 0 || !active || nonRaidWorld) { _world = 0; _sawRunningGame = false; return false; }
        if (_world != world) { _world = world; _sawRunningGame = false; }
        if (gameExists && !gameStopped) _sawRunningGame = true;
        if (_sawRunningGame && menuVisible && (!gameExists || gameStopped)) return false;
        return true; // A new/loading world still locks the casino immediately.
    }
}
