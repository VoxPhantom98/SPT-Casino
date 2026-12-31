using Casino.Arcade;
using Casino.Client;

for (int sector = 0; sector < FortuneWheel.Spaces; sector++)
{
    float landing = FortuneWheelPresentation.LandingAngle(sector);
    foreach (float turns in new[] { -720f, 0, 360, 1800 })
        if (FortuneWheelPresentation.SectorAtPointer(landing + turns) != sector)
            throw new Exception("Visual landing does not match the server-selected sector");
    int multiplier = FortuneWheel.TwiceMultiplierAt(sector);
    if (!FortuneWheel.TwiceMultipliers.Contains(multiplier)) throw new Exception("Unsupported visual payout category");
}
float previous = 0;
for (int i = 0; i <= 10000; i++)
{
    float value = FortuneWheelPresentation.SpinProgress(i / 10000f);
    if (value < previous - .000001f || value < 0 || value > 1.000001f) throw new Exception("Spin reverses or overshoots");
    previous = value;
}
if (Math.Abs(previous - 1) > .000001f || FortuneWheelPresentation.SpinProgress(0) != 0) throw new Exception("Invalid spin endpoints");
if (FortuneWheelPresentation.Palette(0) == FortuneWheelPresentation.Palette(3)) throw new Exception("No-return category looks like a winning category");
if (FortuneWheel.TwiceMultipliers.Select(FortuneWheelPresentation.Palette).Distinct().Count() != 9) throw new Exception("Payout colors are not distinct");
foreach (int twice in FortuneWheel.TwiceMultipliers)
{
    int count = Enumerable.Range(0, 100).Count(s => FortuneWheel.TwiceMultiplierAt(s) == twice);
    int expected = FortuneWheel.Weights[Array.IndexOf(FortuneWheel.TwiceMultipliers, twice)];
    if (count != expected) throw new Exception("Legend disagrees with wheel odds");
}
if (FortuneWheelPresentation.ResultTitle(1) != "HALF RETURN" || FortuneWheelPresentation.ResultTitle(2) != "STAKE RETURNED")
    throw new Exception("Non-profitable outcomes are labeled as wins");
if (FortuneWheelPresentation.ResultTitle(2000) != "JACKPOT" || Math.Abs(FortuneWheel.ReturnToPlayer - 12.1) > 1e-12)
    throw new Exception("Jackpot or return rate changed");
Console.WriteLine("PASS: all 100 landing positions, smooth monotone spin, nine distinct payout tiers, accurate legend and 1210% RTP.");
