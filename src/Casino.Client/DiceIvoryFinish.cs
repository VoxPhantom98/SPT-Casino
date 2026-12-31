using System;
using System.Numerics;

namespace Casino.Client;

// A small, cached albedo map. Dirt follows each face as the die turns.
internal static class DiceIvoryFinish
{
    internal const int Size = 256;
    internal static readonly Vector3[] Pixels = Create();

    private static float Hash(int x, int y, uint seed)
    {
        uint h = unchecked((uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u);
        h = unchecked((h ^ (h >> 13)) * 1274126177u);
        return (h ^ (h >> 16)) / (float)uint.MaxValue;
    }
    private static float Noise(float x, float y, uint seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed);
        float c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
        return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
    }
    private static Vector3[] Create()
    {
        var pixels = new Vector3[Size * Size];
        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
        {
            float u = (x + .5f) / Size, v = (y + .5f) / Size;
            float nearEdge = MathF.Min(MathF.Min(u, 1 - u), MathF.Min(v, 1 - v));
            float fade = Math.Clamp(nearEdge * 18, 0, 1);
            float clouds = .60f * Noise(u * 5, v * 5, 11) + .28f * Noise(u * 15, v * 15, 83)
                + .12f * Noise(u * 47, v * 47, 3);
            float dirt = Math.Clamp((clouds - .29f) * .65f, 0, .31f);
            dirt += Hash(x, y, 47) < .008f ? .18f : 0;
            dirt = (dirt + (Hash(x, y, 71) - .5f) * .025f) * fade;
            pixels[y * Size + x] = new Vector3(.995f - dirt * .34f, .99f - dirt * .44f, .98f - dirt * .59f);
        }
        return pixels;
    }
    internal static Vector3 Sample(Vector2 uv)
    {
        float x = Math.Clamp(uv.X * Size - .5f, 0, Size - 1), y = Math.Clamp(uv.Y * Size - .5f, 0, Size - 1);
        int ix = (int)x, iy = (int)y, bx = Math.Min(ix + 1, Size - 1), by = Math.Min(iy + 1, Size - 1);
        return Vector3.Lerp(Vector3.Lerp(Pixels[iy * Size + ix], Pixels[iy * Size + bx], x - ix),
            Vector3.Lerp(Pixels[by * Size + ix], Pixels[by * Size + bx], x - ix), y - iy);
    }
}
