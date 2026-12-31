using System.Text.Json;
using Casino.Arcade;
using SlotMachine.Server;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;

namespace Casino.ExtraGames;

public sealed class Seat
{
    public int Revision { get; set; }
    public string Phase { get; set; } = "Ready";
    public string Wallet { get; set; } = "Roubles";
    public int Stake { get; set; }
    public int Point { get; set; }
    public int RollSeed { get; set; }
    public int Die1 { get; set; }
    public int Die2 { get; set; }
    public string Outcome { get; set; } = "";
    public int Sector { get; set; } = -1;
    public long Paid { get; set; }
    public string Game { get; set; } = "";
    public string PendingStage { get; set; } = "";
    public int BalanceBefore { get; set; }
    public Dictionary<string, ArcadeStatistics> Statistics { get; set; } = [];
    public string WheelDistributionId { get; set; } = "";
}

[Injectable(InjectionType.Singleton)]
public class ArcadeStore
{
    private readonly string _path;
    private readonly Dictionary<string, Seat> _seats;
    private readonly object _gate = new();
    public ArcadeStore() : this(Path.Combine(Path.GetDirectoryName(typeof(ArcadeStore).Assembly.Location)!, "data", "extra-games.json")) { }
    private ArcadeStore(string path)
    {
        _path = path;
        _seats = File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, Seat>>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Empty extra-games ledger") : [];
    }
    public static ArcadeStore ForTest(string path) => new(path);
    public Seat Get(string id) { lock (_gate) return _seats.TryGetValue(id, out var s) ? s : new Seat(); }
    public void Put(string id, Seat seat)
    {
        lock (_gate)
        {
            _seats[id] = seat;
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(_seats));
            File.Move(temporary, _path, true);
        }
    }
}

public interface IArcadeRandom { int Next(int max); }
[Injectable(InjectionType.Singleton)]
public class ArcadeRandom : IArcadeRandom
{
    public int Next(int max) => Random.Shared.Next(max);
}

public record ArcadeReply
{
    public bool Ok { get; init; } = true;
    public bool SupportsPhysicalDice { get; init; } = true;
    public bool SupportsStatistics { get; init; } = true;
    public bool SupportsUncappedCraps { get; init; } = true;
    public int PointReturnNumerator { get; init; } = 7;
    public int PointReturnDenominator { get; init; } = 2;
    public ArcadeStatistics Statistics { get; init; } = new();
    public string? Error { get; init; }
    public Seat State { get; init; } = new();
    public Dictionary<string, int> Balances { get; init; } = [];
    public double WheelRtp { get; init; } = FortuneWheel.ReturnToPlayer;
    public string WheelDistributionId { get; init; } = FortuneWheel.DistributionId;
    public static ArcadeReply Fail(string error, Seat state) => new() { Ok = false, Error = error, State = state };
}

[Injectable(InjectionType.Singleton)]
public class ArcadeService(IBank bank, IProfileGateway profiles, ArcadeStore store, IArcadeRandom random)
{
    public async Task<ArcadeReply> Handle(ArcadeRequest request, MongoId id, ItemEventRouterResponse output)
    {
        using var gate = await Casino.Server.SessionGate.EnterAsync(id);
        var seat = store.Get(id.ToString());
        if (!profiles.HasProfile(id)) return ArcadeReply.Fail("No PMC profile loaded.", seat);
        if (request.Action is "state" or "stats") return Reply(id, seat, request.Game);
        if (request.Action == "finish")
        {
            if (request.Game != "craps" || seat.Game != "craps" || seat.Phase != "Rolling" || request.Revision != seat.Revision)
                return ArcadeReply.Fail("No matching physical roll is awaiting settlement.", seat);
            if (request.Die1 is < 1 or > 6 || request.Die2 is < 1 or > 6)
                return ArcadeReply.Fail("Invalid resting dice faces.", seat);
            var dice = Craps.Resolve(seat.Point, request.Die1, request.Die2);
            var finished = new Seat { Revision = checked(seat.Revision + 1), Wallet = seat.Wallet, Stake = seat.Stake,
                Game = "craps", RollSeed = seat.RollSeed, Die1 = dice.Die1, Die2 = dice.Die2, Point = dice.Point,
                Outcome = dice.Outcome, Paid = Craps.Payout(seat.Stake, seat.Point, dice.Outcome == "Win"),
                Phase = "Pending", PendingStage = "PayoutIntent", BalanceBefore = seat.BalanceBefore, Statistics = seat.Statistics };
            store.Put(id.ToString(), finished);
            if (finished.Paid > 0) bank.Credit(id, Enum.Parse<Wallet>(finished.Wallet), checked((int)finished.Paid), output);
            await profiles.SaveAsync(id);
            finished.Phase = dice.Finished ? "Settled" : "Point"; finished.PendingStage = "";
            RecordStatistics(finished, dice.Finished);
            store.Put(id.ToString(), finished);
            return Reply(id, finished);
        }
        if (seat.Phase == "Rolling") return ArcadeReply.Fail("Resume your unfinished physical dice roll first.", seat);
        if (request.Action is not ("bet" or "roll")) return ArcadeReply.Fail("Unknown action.", seat);
        if (seat.Phase == "Pending") return ArcadeReply.Fail("An interrupted transaction needs administrator review before another bet.", seat);
        if (request.Revision != seat.Revision) return ArcadeReply.Fail("Table changed. Refresh before playing again.", seat);
        if (request.Game is not ("craps" or "wheel")) return ArcadeReply.Fail("Unknown table.", seat);
        if (request.Game == "wheel" && request.WheelDistributionId != FortuneWheel.DistributionId)
            return ArcadeReply.Fail("Update the Casino client to 1.6.4 before spinning the new wheel.", seat);
        bool continuing = request.Action == "roll";
        if (continuing && (seat.Phase != "Point" || request.Game != "craps"))
            return ArcadeReply.Fail("There is no point to roll for.", seat);
        if (!continuing && seat.Phase == "Point")
            return ArcadeReply.Fail("Finish your current craps point before placing another bet.", seat);

        Wallet wallet;
        int stake;
        if (continuing)
        {
            wallet = Enum.Parse<Wallet>(seat.Wallet);
            stake = seat.Stake;
        }
        else
        {
            if (!Enum.TryParse<Wallet>(request.Wallet, true, out wallet) || !Enum.IsDefined(wallet))
                return ArcadeReply.Fail("Choose a supported currency.", seat);
            int balance = bank.GetBalance(id, wallet);
            if (request.Game == "craps")
            {
                if (request.Stake < 2) return ArcadeReply.Fail("Enter an even wager of at least 2.", seat);
                if (request.Stake > ArcadeWagers.MaximumCrapsWager(balance))
                    return ArcadeReply.Fail("That wager could exceed the bank's supported payout or balance size.", seat);
            }
            else if (!WalletInfo.Allows(wallet, request.Stake) || request.Stake > int.MaxValue)
                return ArcadeReply.Fail("Wager is outside the table limits.", seat);
            if (request.Game == "wheel" && (long)balance + request.Stake * (FortuneWheel.TwiceMultipliers.Max() / 2 - 1) > int.MaxValue)
                return ArcadeReply.Fail("That wager could exceed the bank's supported balance size.", seat);
            stake = (int)request.Stake;
            if (stake % 2 != 0)
                return ArcadeReply.Fail(request.Game == "craps"
                    ? "Use an even wager so a point win pays exactly."
                    : "Use an even wager so 0.5x and 1.5x pay exactly.", seat);
            if (balance < stake) return ArcadeReply.Fail("Not enough currency.", seat);
        }

        int nextRevision = checked(seat.Revision + 1);
        // Mark each monetary transaction first. An ambiguous crash is locked for review,
        // rather than automatically paying/refunding twice across two independent save files.
        var pending = new Seat { Revision = nextRevision, Phase = "Pending", Wallet = wallet.ToString(),
            Stake = stake, Game = request.Game, Point = continuing ? seat.Point : 0,
            PendingStage = continuing ? "RollIntent" : "DebitIntent", BalanceBefore = bank.GetBalance(id, wallet), Statistics = seat.Statistics };
        store.Put(id.ToString(), pending);
        if (!continuing)
        {
            if (!bank.TryDebit(id, wallet, stake, output))
            {
                seat.Revision = nextRevision;
                store.Put(id.ToString(), seat);
                return ArcadeReply.Fail("Wager could not be taken.", seat);
            }
            await profiles.SaveAsync(id);
            pending.PendingStage = "Debited";
            store.Put(id.ToString(), pending);
        }

        if (request.Physical && request.Game == "craps")
        {
            pending.Phase = "Rolling"; pending.PendingStage = "";
            pending.RollSeed = random.Next(int.MaxValue);
            store.Put(id.ToString(), pending);
            return Reply(id, pending);
        }
        var result = new Seat { Revision = nextRevision, Wallet = wallet.ToString(), Stake = stake, Game = request.Game, Statistics = seat.Statistics,
            WheelDistributionId = request.Game == "wheel" ? FortuneWheel.DistributionId : "" };
        if (request.Game == "craps")
        {
            var dice = Craps.Resolve(continuing ? seat.Point : 0, random.Next(6) + 1, random.Next(6) + 1);
            result.Die1 = dice.Die1; result.Die2 = dice.Die2; result.Point = dice.Point;
            result.Outcome = dice.Outcome; result.Phase = dice.Finished ? "Settled" : "Point";
            result.Paid = Craps.Payout(stake, continuing ? seat.Point : 0, dice.Outcome == "Win");
        }
        else
        {
            result.Sector = random.Next(FortuneWheel.Spaces);
            result.Paid = FortuneWheel.Payout(stake, result.Sector);
            result.Outcome = (FortuneWheel.TwiceMultiplierAt(result.Sector) / 2d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "x";
            result.Phase = "Settled";
        }
        var finalPhase = result.Phase;
        result.Phase = "Pending";
        result.PendingStage = "PayoutIntent";
        result.BalanceBefore = pending.BalanceBefore;
        store.Put(id.ToString(), result);
        if (result.Paid > 0) bank.Credit(id, wallet, checked((int)result.Paid), output);
        await profiles.SaveAsync(id);
        result.Phase = finalPhase;
        result.PendingStage = "";
        RecordStatistics(result, finalPhase == "Settled");
        store.Put(id.ToString(), result);
        return Reply(id, result);
    }
    private static void RecordStatistics(Seat seat, bool completed)
    {
        if (!seat.Statistics.TryGetValue(seat.Game, out var statistics))
            seat.Statistics[seat.Game] = statistics = new ArcadeStatistics();
        statistics.Record(seat, completed);
    }
    private ArcadeReply Reply(MongoId id, Seat seat, string? game = null) => new() { State = seat,
        Statistics = seat.Statistics.TryGetValue(game ?? seat.Game, out var statistics) ? statistics : new(),
        Balances = Enum.GetValues<Wallet>().ToDictionary(w => w.ToString(), w => bank.GetBalance(id, w)) };
}
