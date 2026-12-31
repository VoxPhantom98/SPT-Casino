using System;
using System.Collections.Generic;
using System.Numerics;

namespace Casino.Client;

// Unit dice geometry shared by the UI renderer and the geometry checks.
// Pips are recessed bowls cut into each face, rather than circles pasted on top.
internal sealed class DiceSurfaceMesh
{
    internal static readonly DiceSurfaceMesh Instance = Build();
    internal Vector3[] Positions;
    internal Vector3[] Normals;
    internal Vector3[] Colors;
    internal Vector2[] TextureCoordinates;
    internal int[] Triangles;
    private static readonly Vector3 KeyLight = Vector3.Normalize(new Vector3(-.45f, .65f, 1));
    private static readonly Vector3 FillLight = Vector3.Normalize(new Vector3(.8f, .15f, .3f));
    private static readonly Vector3 HalfLight = Vector3.Normalize(KeyLight + Vector3.UnitZ);

    internal static Vector3 Shade(Vector3 color, Vector3 normal)
    {
        float diffuse = .38f + .50f * MathF.Max(0, Vector3.Dot(normal, KeyLight))
            + .09f * MathF.Max(0, Vector3.Dot(normal, FillLight));
        float gloss = MathF.Pow(MathF.Max(0, Vector3.Dot(normal, HalfLight)), 48) * .13f;
        return Vector3.Clamp(color * diffuse + new Vector3(gloss), Vector3.Zero, Vector3.One);
    }

    private static DiceSurfaceMesh Build()
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Vector3>();
        var textureCoordinates = new List<Vector2>();
        var triangles = new List<int>();
        var ivory = new Vector3(.91f, .87f, .76f);
        const float bevel = .19f, flat = 1 - bevel;
        var faceU = Vector3.UnitX; var faceV = Vector3.UnitY;

        int Vertex(Vector3 p, Vector3 normal, Vector3 color)
        {
            positions.Add(p); normals.Add(normal);
            textureCoordinates.Add(new Vector2(Vector3.Dot(p, faceU), Vector3.Dot(p, faceV)) * .5f + new Vector2(.5f));
            // Broad, faint discoloration, continuous across face and edge seams.
            float patina = .985f + .009f * MathF.Sin(p.X * 3.1f + p.Z * 2.7f)
                + .006f * MathF.Sin(p.Y * 5.3f - p.X * 2.1f);
            var abs = Vector3.Abs(p);
            float middle = abs.X + abs.Y + abs.Z - MathF.Max(abs.X, MathF.Max(abs.Y, abs.Z)) - MathF.Min(abs.X, MathF.Min(abs.Y, abs.Z));
            float edgeDirt = Math.Clamp((middle - .60f) / .40f, 0, 1) * .075f;
            colors.Add(color * patina * new Vector3(1 - edgeDirt * .55f, 1 - edgeDirt * .75f, 1 - edgeDirt));
            return positions.Count - 1;
        }
        void Triangle(int a, int b, int c) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
        void Quad(int a, int b, int c, int d) { Triangle(a, b, c); Triangle(a, c, d); }

        Vector3[] directions = { Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY };
        int[] values = { 1, 6, 3, 4, 2, 5 };
        // Edge samples concentrate where the surface actually curves.
        float[] edge = { -1, -.97f, -.93f, -.88f, -flat, flat, .88f, .93f, .97f, 1 };
        float[] cells = { -flat, -.25f, .25f, flat };
        float[] centers = { -.5f, 0, .5f };
        for (int face = 0; face < directions.Length; face++)
        {
            var n = directions[face];
            var u = MathF.Abs(n.Y) > .5f ? Vector3.UnitX : Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));
            var v = Vector3.Cross(n, u);
            faceU = u; faceV = v;
            var grid = new int[edge.Length, edge.Length];
            for (int y = 0; y < edge.Length; y++) for (int x = 0; x < edge.Length; x++)
            {
                var cube = n + u * edge[x] + v * edge[y];
                var core = Vector3.Clamp(cube, new Vector3(-flat), new Vector3(flat));
                var normal = Vector3.Normalize(cube - core);
                grid[x, y] = Vertex(core + normal * bevel, normal, ivory);
            }
            for (int y = 0; y < edge.Length - 1; y++) for (int x = 0; x < edge.Length - 1; x++)
            {
                if (x == 4 && y == 4) continue; // Flat center is tiled around pip openings below.
                Quad(grid[x, y], grid[x + 1, y], grid[x + 1, y + 1], grid[x, y + 1]);
            }

            var pips = PipPositions(values[face]);
            for (int row = 0; row < 3; row++) for (int col = 0; col < 3; col++)
            {
                float cx = centers[col], cy = centers[row];
                bool pip = pips.Contains(new Vector2(cx, cy));
                float left = cells[col], right = cells[col + 1], bottom = cells[row], top = cells[row + 1];
                if (!pip)
                {
                    Quad(Vertex(n + u * left + v * bottom, n, ivory),
                        Vertex(n + u * right + v * bottom, n, ivory),
                        Vertex(n + u * right + v * top, n, ivory),
                        Vertex(n + u * left + v * top, n, ivory));
                    continue;
                }

                var angles = new List<float>();
                for (int i = 0; i < 32; i++) angles.Add(i * MathF.PI * 2 / 32);
                foreach (float x in new[] { left, right }) foreach (float y in new[] { bottom, top })
                {
                    float angle = MathF.Atan2(y - cy, x - cx);
                    if (angle < 0) angle += MathF.PI * 2;
                    if (!angles.Exists(a => MathF.Abs(a - angle) < .00001f)) angles.Add(angle);
                }
                angles.Sort();
                int count = angles.Count;
                var outside = new int[count];
                var lip = new int[count];
                for (int i = 0; i < count; i++)
                {
                    float dx = MathF.Cos(angles[i]), dy = MathF.Sin(angles[i]);
                    float tx = MathF.Abs(dx) < .00001f ? float.PositiveInfinity : ((dx > 0 ? right : left) - cx) / dx;
                    float ty = MathF.Abs(dy) < .00001f ? float.PositiveInfinity : ((dy > 0 ? top : bottom) - cy) / dy;
                    float reach = MathF.Min(tx, ty);
                    outside[i] = Vertex(n + u * (cx + dx * reach) + v * (cy + dy * reach), n, ivory);
                    lip[i] = Vertex(n + u * (cx + dx * .15f) + v * (cy + dy * .15f), n, ivory);
                }
                for (int i = 0; i < count; i++)
                {
                    int j = (i + 1) % count;
                    Quad(outside[i], outside[j], lip[j], lip[i]);
                }

                // A narrow worn lip, sloping dark wall and shallow concave bottom.
                float[] radii = { .15f, .139f, .121f, .085f };
                float[] depths = { 1, .994f, .963f, .944f };
                Vector3[] paint = { ivory, new(.31f, .29f, .24f), new(.045f, .049f, .044f), new(.026f, .030f, .027f) };
                var last = lip;
                for (int ring = 1; ring < radii.Length; ring++)
                {
                    var current = new int[count];
                    float slope = (depths[ring - 1] - depths[ring]) / (radii[ring - 1] - radii[ring]);
                    for (int i = 0; i < count; i++)
                    {
                        var radial = u * MathF.Cos(angles[i]) + v * MathF.Sin(angles[i]);
                        current[i] = Vertex(n * depths[ring] + u * cx + v * cy + radial * radii[ring],
                            Vector3.Normalize(n - radial * slope), paint[ring]);
                    }
                    for (int i = 0; i < count; i++)
                    {
                        int j = (i + 1) % count;
                        Quad(last[i], last[j], current[j], current[i]);
                    }
                    last = current;
                }
                int center = Vertex(n * .94f + u * cx + v * cy, n, new Vector3(.025f, .029f, .026f));
                for (int i = 0; i < count; i++) Triangle(last[i], last[(i + 1) % count], center);
            }
        }
        return new DiceSurfaceMesh { Positions = positions.ToArray(), Normals = normals.ToArray(), Colors = colors.ToArray(), TextureCoordinates = textureCoordinates.ToArray(), Triangles = triangles.ToArray() };
    }

    private static HashSet<Vector2> PipPositions(int value)
    {
        var pips = new HashSet<Vector2>();
        if (value % 2 == 1) pips.Add(Vector2.Zero);
        if (value >= 2) { pips.Add(new(-.5f, .5f)); pips.Add(new(.5f, -.5f)); }
        if (value >= 4) { pips.Add(new(.5f, .5f)); pips.Add(new(-.5f, -.5f)); }
        if (value == 6) { pips.Add(new(-.5f, 0)); pips.Add(new(.5f, 0)); }
        return pips;
    }
}
