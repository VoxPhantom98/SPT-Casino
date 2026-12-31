using Casino.Arcade;
using Casino.ExtraGames;
using SlotMachine.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;

int checks = 0;
void Check(bool condition, string text) { if (!condition) throw new Exception(text); checks++; }
int wins = 0, losses = 0, points = 0;
for (int a = 1; a <= 6; a++) for (int b = 1; b <= 6; b++)
{
    var r = Craps.Resolve(0, a, b);
    if (r.Outcome == "Win") wins++; else if (r.Outcome == "Lose") losses++; else points++;
    Check(r.Total == a + b, "Dice total");
    foreach (int point in new[] { 4, 5, 6, 8, 9, 10 })
    {
        var pr = Craps.Resolve(point, a, b);
        Check(pr.Outcome == (a + b == point ? "Win" : a + b == 7 ? "Lose" : "Point"), "Point resolution");
    }
}
Check(wins == 8 && losses == 4 && points == 24, "Come-out distribution");
Check(Craps.Resolve(6, 5, 6).Outcome == "Point", "11 must not lose after point");
var sectors = Enumerable.Range(0, 100).ToArray();
Check(sectors.Count(s => FortuneWheel.TwiceMultiplierAt(s) == 40) == 1, "Single jackpot");
Check(sectors.Count(s => FortuneWheel.TwiceMultiplierAt(s) == 0) == 44, "44 zeroes");
Check(sectors.Count(s => FortuneWheel.TwiceMultiplierAt(s) == 1) == 16, "16 half returns");
Check(sectors.Count(s => FortuneWheel.TwiceMultiplierAt(s) > 2) == 20, "20 percent profitable spins");
Check(sectors.Count(s => FortuneWheel.TwiceMultiplierAt(s) == 2) == 20, "20 percent stake returned");
Check(sectors.Count(s => FortuneWheel.TwiceMultiplierAt(s) < 2) == 60, "60 percent losing spins");
Check(Math.Abs(FortuneWheel.ReturnToPlayer - 0.95) < 1e-12, "Exact balanced theoretical RTP");
Check(sectors.Sum(s => FortuneWheel.Payout(5000, s)) == 475000, "Exact total payout over wheel");
Check(FortuneWheel.Weights.SequenceEqual(new[] { 44, 16, 20, 10, 4, 3, 1, 1, 1 }) && FortuneWheel.TwiceMultipliers.SequenceEqual(new[] { 0, 1, 2, 3, 4, 6, 10, 20, 40 }), "Exact requested counts and prizes");
Check(FortuneWheel.Payout(100000, sectors.Single(s => FortuneWheel.TwiceMultiplierAt(s) == 40)) == 2000000, "Maximum wager jackpot pays two million");
try { FortuneWheel.Payout(5001, 0); throw new Exception("Odd wager accepted"); } catch (ArgumentOutOfRangeException) { checks++; }

var dir = Path.Combine(Path.GetTempPath(), "casino-extra-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
var ledgerPath = Path.Combine(dir, "ledger.json");
var store = ArcadeStore.ForTest(ledgerPath);
var bank = new BankFake(); var profiles = new ProfilesFake(); var random = new RandomFake();
var service = new ArcadeService(bank, profiles, store, random);
MongoId id = new("68341eb25619c8e2a9031501");
var output = new ItemEventRouterResponse();
Task<ArcadeReply> Send(string action, string game = "craps", int revision = 0, long stake = 5000, string wallet = "Roubles")
    => service.Handle(new ArcadeRequest { Action = action, Game = game, Revision = revision, Stake = stake, Wallet = wallet, WheelDistributionId = FortuneWheel.DistributionId }, id, output);
var wheelOverflowBank = new BankFake { Balance = int.MaxValue - 100 };
var wheelOverflowService = new ArcadeService(wheelOverflowBank, new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "wheel-overflow.json")), new RandomFake());
var wheelOverflow = await wheelOverflowService.Handle(new ArcadeRequest { Action = "bet", Game = "wheel", Stake = 5000, WheelDistributionId = FortuneWheel.DistributionId }, id, output);
Check(!wheelOverflow.Ok && wheelOverflowBank.Debits == 0 && wheelOverflow.State.Revision == 0, "Oversized jackpot balance rejected before debit or ledger change");
Check(FortuneWheel.AllowsWager(true, 100000) && !FortuneWheel.AllowsWager(true, 100002), "Wheel RUB limit is 100000");
Check(FortuneWheel.AllowsWager(false, 500) && !FortuneWheel.AllowsWager(false, 502), "Dollar and euro limits stay 500");
var capBank = new BankFake(); var capRandom = new RandomFake(); capRandom.Values.Enqueue(jackpotSector());
int jackpotSector() => sectors.Single(s => FortuneWheel.TwiceMultiplierAt(s) == 40);
var capService = new ArcadeService(capBank, new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "wheel-cap.json")), capRandom);
var capWin = await capService.Handle(new ArcadeRequest { Action = "bet", Game = "wheel", Stake = 100000, WheelDistributionId = FortuneWheel.DistributionId }, id, output);
Check(capWin.Ok && capWin.State.Paid == 2000000 && capBank.Balance == 2900000, "100000 RUB wager accepted and jackpot credited exactly once");
var before = bank.Balance;
Check(!(await Send("bet", stake: 1)).Ok && bank.Balance == before, "Minimum bet validation");
Check(!(await Send("bet", wallet: "999")).Ok && bank.Balance == before, "Numeric enum refusal");
Check(!(await Send("bet", game: "wheel", stake: 5001)).Ok && bank.Balance == before, "Odd wager rejection");
random.Values.Enqueue(2); random.Values.Enqueue(2); // 3 + 3 = point 6
var initial = await Send("bet");
Check(initial.Ok && initial.State.Point == 6 && bank.Balance == before - 5000, "Debit once and establish point");
Check(!(await Send("bet", revision: 1)).Ok, "No second bet during point");
Check(!(await Send("bet", game: "wheel", revision: 1)).Ok, "Cannot switch table to evade point");
Check(!(await Send("roll", revision: 0)).Ok, "Stale request refused");
random.Values.Enqueue(4); random.Values.Enqueue(5); // 11 rolls again, no new debit
var again = await Send("roll", revision: 1);
Check(again.State.Phase == "Point" && bank.Balance == before - 5000 && bank.Debits == 1, "11 rolls again without debit");
// Reopen the ledger as if the server restarted. The point and original stake survive.
store = ArcadeStore.ForTest(ledgerPath); service = new ArcadeService(bank, profiles, store, random);
Check((await Send("state")).State.Point == 6, "Persisted point recovery");
random.Values.Enqueue(1); random.Values.Enqueue(3); // 2 + 4 = point hit
var won = await Send("roll", revision: 2);
Check(won.State.Paid == 17500 && bank.Balance == before + 12500 && bank.Debits == 1, "Winning point returns stake plus 2.5x profit once");
Check(!(await Send("roll", revision: 2)).Ok && bank.Credits == 1, "No replay payout");
int jackpot = sectors.Single(s => FortuneWheel.TwiceMultiplierAt(s) == 40);
random.Values.Enqueue(jackpot);
var spin = await Send("bet", "wheel", 3);
Check(spin.State.Paid == 100000 && bank.Balance == before + 107500, "20x jackpot accounting");
var stale = await Send("bet", "wheel", 3);
Check(!stale.Ok && bank.Debits == 2, "Duplicate spin refusal");
// Two requests with the same revision cannot debit twice.
random.Values.Enqueue(sectors.First(s => FortuneWheel.TwiceMultiplierAt(s) == 0));
var concurrent = await Task.WhenAll(Send("bet", "wheel", 4), Send("bet", "wheel", 4));
Check(concurrent.Count(x => x.Ok) == 1 && bank.Debits == 3, "Concurrent request serialization");
// Fail between debit and completion. The persistent marker prevents automatic duplicate payments.
profiles.FailSave = true;
try { await Send("bet", "wheel", 5); throw new Exception("Expected save failure"); } catch (IOException) { checks++; }
profiles.FailSave = false;
store = ArcadeStore.ForTest(ledgerPath); service = new ArcadeService(bank, profiles, store, random);
Check((await Send("state")).State.Phase == "Pending", "Interrupted transaction remains locked");
int debits = bank.Debits;
Check(!(await Send("bet", "wheel", 6)).Ok && bank.Debits == debits, "Locked transaction cannot debit again");

// Physical protocol uses resting faces, never chooses a face before launch.
var physicalStore = ArcadeStore.ForTest(Path.Combine(dir, "physical.json"));
var physicalBank = new BankFake(); var physicalRandom = new RandomFake();
var physicalService = new ArcadeService(physicalBank, new ProfilesFake(), physicalStore, physicalRandom);
Task<ArcadeReply> Physical(string action, int revision, int a = 0, int b = 0, string game = "craps", string wallet = "Roubles", long stake = 5000)
    => physicalService.Handle(new ArcadeRequest { Action = action, Game = game, Physical = true,
        Revision = revision, Stake = stake, Wallet = wallet, Die1 = a, Die2 = b, WheelDistributionId = FortuneWheel.DistributionId }, id, output);
physicalRandom.Values.Enqueue(12345);
var launched = await Physical("bet", 0);
Check(launched.SupportsStatistics && launched.PointReturnNumerator == 7 && launched.PointReturnDenominator == 2, "Client can verify the matching point payout contract");
Check(launched.State.Phase == "Rolling" && launched.State.Die1 == 0 && launched.State.Die2 == 0 && launched.State.RollSeed == 12345, "Physical launch has seed, no predetermined faces");
Check(physicalBank.Debits == 1 && physicalBank.Credits == 0, "Physical stake held until landing");
Check(!(await Physical("bet", 1)).Ok && !(await Physical("bet", 1, game: "wheel")).Ok, "No new wagers during flight");
Check(!(await Physical("finish", 0, 3, 4)).Ok && !(await Physical("finish", 1, 0, 7)).Ok, "Reject stale or invalid dice");
physicalService = new ArcadeService(physicalBank, new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "physical.json")), physicalRandom);
Check((await Physical("state", 0)).State.RollSeed == 12345, "Unfinished launch survives restart with same seed");
var landing = await Physical("finish", 1, 3, 4);
Check(landing.State.Outcome == "Win" && landing.State.Paid == 10000 && physicalBank.Balance == 1005000, "Resting dice determine win and payout");
Check(!(await Physical("finish", 1, 3, 4)).Ok && physicalBank.Credits == 1, "Landing cannot pay twice");
physicalRandom.Values.Enqueue(54321);
var pointLaunch = await Physical("bet", 2);
var pointLanding = await Physical("finish", 3, 3, 3);
Check(pointLanding.State.Phase == "Point" && pointLanding.State.Point == 6, "Physical point establishment");
physicalRandom.Values.Enqueue(777);
var continueLaunch = await Physical("roll", 4);
Check(continueLaunch.State.Phase == "Rolling" && continueLaunch.State.Point == 6 && physicalBank.Debits == 2, "Physical point launch retains stake without debit");
var elevenLanding = await Physical("finish", 5, 5, 6);
Check(elevenLanding.State.Phase == "Point", "Physical eleven does not lose on point");
physicalRandom.Values.Enqueue(778);
await Physical("roll", 6);
var sevenLanding = await Physical("finish", 7, 3, 4);
Check(sevenLanding.State.Outcome == "Lose" && physicalBank.Credits == 1, "Physical seven loses after point");

Check(!(await Physical("bet", 8, stake: 5001)).Ok && physicalBank.Debits == 2, "Odd craps wagers cannot debit");
physicalRandom.Values.Enqueue(779);
await Physical("bet", 8);
var openPoint = await Physical("finish", 9, 2, 2);
Check(openPoint.Statistics.RoundsPlayed == 2 && openPoint.Statistics.Rolls == 5, "An active point counts rolls, not a completed wager");
physicalRandom.Values.Enqueue(780);
await Physical("roll", 10, wallet: "Dollars", stake: 50);
var pointWin = await Physical("finish", 11, 2, 2);
Check(pointWin.State.Paid == 17500 && physicalBank.Balance == 1012500, "Physical point win returns 3.5x including stake");
Check(pointWin.State.Wallet == "Roubles" && pointWin.State.Stake == 5000, "Point roll cannot switch held currency or stake");
Check(pointWin.Statistics.RoundsPlayed == 3 && pointWin.Statistics.Wins == 2 && pointWin.Statistics.Losses == 1 && pointWin.Statistics.Rolls == 6, "Statistics count each completed wager exactly once");
Check(pointWin.Statistics.ByCurrency["Roubles"].Staked == 15000 && pointWin.Statistics.ByCurrency["Roubles"].Returned == 27500
    && pointWin.Statistics.ByCurrency["Roubles"].Net == 12500, "Statistics count held point stake once and include full payouts");
Check(!(await Physical("finish", 11, 2, 2)).Ok && pointWin.Statistics.RoundsPlayed == 3, "Settlement replay cannot change stats");
physicalService = new ArcadeService(physicalBank, new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "physical.json")), physicalRandom);
var savedStats = await Physical("stats", 0);
Check(savedStats.Statistics.RoundsPlayed == 3 && savedStats.Statistics.ByCurrency["Roubles"].Net == 12500, "Stats survive server restart");
Check(savedStats.State.Revision == 12 && physicalBank.Debits == 3 && physicalBank.Credits == 2, "Reading stats does not change wager, revision or bank");
physicalRandom.Values.Enqueue(781);
await Physical("bet", 12, wallet: "Dollars", stake: 50);
var dollarWin = await Physical("finish", 13, 3, 4);
Check(dollarWin.State.Wallet == "Dollars" && physicalBank.GetBalance(id, Wallet.Dollars) == 1000050 && physicalBank.Balance == 1012500,
    "New currency selection debits and credits that currency without touching roubles");
Check(dollarWin.Statistics.ByCurrency["Dollars"].Staked == 50 && dollarWin.Statistics.ByCurrency["Dollars"].Returned == 100,
    "Statistics keep currencies separate");
var legacyPath = Path.Combine(dir, "legacy.json");
File.WriteAllText(legacyPath, System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { [id.ToString()] = new { Revision = 0, Phase = "Ready" } }));
var legacy = new ArcadeService(new BankFake(), new ProfilesFake(), ArcadeStore.ForTest(legacyPath), new RandomFake());
Check((await legacy.Handle(new ArcadeRequest { Action = "stats" }, id, output)).Statistics.RoundsPlayed == 0, "Old ledgers load without fabricated history");
Check(ArcadeWagers.AllIn(5142534, 50000) == 50000 && ArcadeWagers.AllIn(7501, 50000) == 7500
    && ArcadeWagers.AllIn(49, 500) == 48 && ArcadeWagers.AllIn(0, 500) == 0, "All-in respects limits and exact even settlement");
foreach (int p in new[] { 4, 5, 6, 8, 9, 10 }) Check(Craps.Payout(50, p, true) == 175, "Point payout in dollars/euros");
Check(Craps.Payout(5000, 0, true) == 10000 && Craps.Payout(5000, 6, false) == 0, "Come-out and losing payouts remain unchanged");

var allInBank = new BankFake { Balance = 5142534 };
var allInRandom = new RandomFake(); allInRandom.Values.Enqueue(101); allInRandom.Values.Enqueue(102);
var allInService = new ArcadeService(allInBank, new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "all-in.json")), allInRandom);
Task<ArcadeReply> AllInRequest(string action, int revision, int a = 0, int b = 0, long stake = 5142534)
    => allInService.Handle(new ArcadeRequest { Action = action, Game = "craps", Physical = true, Stake = stake, Revision = revision, Die1 = a, Die2 = b }, id, output);
var allInLaunch = await AllInRequest("bet", 0);
Check(allInLaunch.Ok && allInLaunch.SupportsUncappedCraps && allInLaunch.State.Stake == 5142534 && allInBank.Balance == 0, "ALL IN takes the full balance above the former table cap");
await AllInRequest("finish", 1, 3, 3);
await AllInRequest("roll", 2);
var allInWin = await AllInRequest("finish", 3, 3, 3);
Check(allInWin.State.Paid == 17998869 && allInBank.Balance == 17998869 && allInBank.Debits == 1, "Full-balance point win pays 3.5x once");
Check(ArcadeWagers.AllIn(5142534, ArcadeWagers.MaximumCrapsWager(5142534)) == 5142534, "Client ALL IN no longer applies the old cap");
var smallRandom = new RandomFake(); smallRandom.Values.Enqueue(2); smallRandom.Values.Enqueue(3);
var small = new ArcadeService(new BankFake(), new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "small.json")), smallRandom);
var smallBet = await small.Handle(new ArcadeRequest { Action = "bet", Game = "craps", Wallet = "Dollars", Stake = 2 }, id, output);
Check(smallBet.Ok && smallBet.State.Paid == 4, "Craps accepts even stakes below the old minimum");
var overflowBank = new BankFake { Balance = int.MaxValue - 1 };
var overflowService = new ArcadeService(overflowBank, new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "overflow.json")), new RandomFake());
Check(!(await overflowService.Handle(new ArcadeRequest { Action = "bet", Stake = 2 }, id, output)).Ok && overflowBank.Debits == 0, "Unrepresentable winnings are rejected before debit");
foreach (long balance in new long[] { 0, 1000000, 600000000, 1000000000, int.MaxValue - 4, int.MaxValue })
{
    long maximum = ArcadeWagers.MaximumCrapsWager(balance);
    Check(maximum >= 0 && maximum % 2 == 0 && maximum * 7 / 2 <= int.MaxValue
        && balance + maximum * 5 / 2 <= int.MaxValue, "Uncapped wager arithmetic stays within the existing bank representation");
}
Check(!(await Physical("bet", 14, game: "wheel", stake: 100002)).Ok, "Wheel refuses wagers above 100000 RUB");
var oldClientBank = new BankFake();
var oldClientService = new ArcadeService(oldClientBank, new ProfilesFake(), ArcadeStore.ForTest(Path.Combine(dir, "old-wheel-client.json")), new RandomFake());
var refusedOld = await oldClientService.Handle(new ArcadeRequest { Action = "bet", Game = "wheel", Stake = 5000 }, id, output);
Check(!refusedOld.Ok && oldClientBank.Debits == 0 && refusedOld.State.Revision == 0, "Old wheel clients cannot debit against a different displayed distribution");
var wrongClient = await oldClientService.Handle(new ArcadeRequest { Action = "bet", Game = "wheel", Stake = 5000, WheelDistributionId = "old-90-percent" }, id, output);
Check(!wrongClient.Ok && oldClientBank.Debits == 0, "Mismatched wheel rules cannot debit");
Check(spin.State.WheelDistributionId == FortuneWheel.DistributionId && spin.WheelDistributionId == FortuneWheel.DistributionId, "Wheel seats and replies identify their distribution");
Console.WriteLine($"PASS {checks} checks: balanced wheel, payouts, currencies, saved stats, version compatibility and replay protection.");

class RandomFake : IArcadeRandom
{
    public Queue<int> Values = new();
    public int Next(int max) { int n = Values.Dequeue(); if (n < 0 || n >= max) throw new Exception("Bad test random"); return n; }
}
class ProfilesFake : IProfileGateway
{
    public bool FailSave;
    public bool HasProfile(MongoId id) => true;
    public Task SaveAsync(MongoId id) => FailSave ? Task.FromException(new IOException("Simulated save failure")) : Task.CompletedTask;
}
class BankFake : IBank
{
    private readonly Dictionary<Wallet, int> _balances = Enum.GetValues<Wallet>().ToDictionary(w => w, _ => 1000000);
    public int Balance { get => _balances[Wallet.Roubles]; set => _balances[Wallet.Roubles] = value; }
    public int Debits, Credits;
    public int GetBalance(MongoId id, Wallet wallet) => _balances[wallet];
    public int MaxStackSize(Wallet wallet) => 1000000;
    public bool TryDebit(MongoId id, Wallet wallet, int amount, ItemEventRouterResponse output)
    { if (_balances[wallet] < amount) return false; _balances[wallet] -= amount; Debits++; return true; }
    public void Credit(MongoId id, Wallet wallet, int amount, ItemEventRouterResponse output) { _balances[wallet] += amount; Credits++; }
}
