using System;
using System.Globalization;
using System.Numerics;

namespace Casino.Client;

internal static class FortuneWheelPresentation
{
    internal const float SpinSeconds = 4.2f;
    internal const float SectorDegrees = 3.6f;
    internal static float LandingAngle(int sector) => (sector + .5f) * SectorDegrees;
    internal static int SectorAtPointer(float angle) => Math.Min(99, (int)(((angle % 360 + 360) % 360) / SectorDegrees));
    internal static float SpinProgress(float progress)
    {
        float p = Math.Clamp(progress, 0, 1);
        const float ramp = .12f;
        const float area = ramp / 2 + (1 - ramp) / 3;
        if (p < ramp) return p * p / (2 * ramp * area);
        float q = (p - ramp) / (1 - ramp);
        return (ramp / 2 + (1 - ramp) * (1 - MathF.Pow(1 - q, 3)) / 3) / area;
    }
    internal static string Multiplier(int twice) => (twice / 2d).ToString("0.#", CultureInfo.InvariantCulture) + "x";
    internal static string ResultTitle(int twice) => twice switch
    {
        0 => "NO RETURN", 1 => "HALF RETURN", 2 => "STAKE RETURNED", 2000 => "JACKPOT", >= 10 => "BIG WIN", _ => "WIN"
    };
    internal static Vector3 Palette(int twice) => twice switch
    {
        0 => new(.18f, .20f, .22f), 1 => new(.64f, .34f, .16f), 2 => new(.25f, .40f, .51f),
        3 => new(.19f, .53f, .31f), 4 => new(.12f, .53f, .51f), 6 => new(.23f, .39f, .74f),
        100 => new(.51f, .30f, .72f), 200 => new(.73f, .27f, .46f), 2000 => new(.91f, .68f, .25f), _ => Vector3.One
    };
}
