using System;
using System.Numerics;

namespace Casino.Client;

// One orthographic mapping for both collider centers and the die surface.
// Per-die perspective or a different surface scale makes solid colliders appear to overlap.
internal static class DiceProjection
{
    internal const float TiltDegrees = 53;
    internal const float ScaleX = 48;
    internal const float ScaleY = 48;
    private static readonly float Sin = MathF.Sin(TiltDegrees * MathF.PI / 180);
    private static readonly float Cos = MathF.Cos(TiltDegrees * MathF.PI / 180);

    internal static Vector2 Camera(float x, float y) => new(x * ScaleX, y * ScaleY);
    internal static Vector2 World(float x, float y, float z) => Camera(x, Cos * y - Sin * z);
    internal static float Depth(float y, float z) => Sin * y + Cos * z;
    internal static Vector3 RestingPosition(float screenX, float screenY) => new(screenX / ScaleX, 1, (Cos - screenY / ScaleY) / Sin);
    internal static Quaternion RestingRotation(int value, float yawDegrees)
    {
        float halfPi = MathF.PI / 2;
        var face = value switch
        {
            1 => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -halfPi),
            6 => Quaternion.CreateFromAxisAngle(Vector3.UnitX, halfPi),
            3 => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, halfPi),
            4 => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -halfPi),
            5 => Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI),
            _ => Quaternion.Identity
        };
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, yawDegrees * MathF.PI / 180) * face;
    }
}
