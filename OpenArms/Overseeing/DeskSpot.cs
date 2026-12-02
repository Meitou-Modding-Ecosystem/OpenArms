using System.Numerics;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// Where the overseer stands at its desk (docs/open-arms.md "Overseer desk"): behind it, on the side of the ledger (the model's flat back, its -Z
/// side), facing the desk.
/// </summary>
public static class DeskSpot
{
    /// <summary>
    /// How far behind the desk's middle the overseer stands: the model's back edge (0.85 m) and half a metre more, 1.35 m.
    /// </summary>
    public const float Behind = 13.5f;

    /// <summary>
    /// The point behind a desk standing at <paramref name="desk"/>, turned by <paramref name="rotation"/>.
    /// </summary>
    public static Vector3 Stand(Vector3 desk, Quaternion rotation) => desk + Vector3.Transform(new Vector3(0, 0, -Behind), rotation);

    /// <summary>
    /// The point behind a desk of the world, or the origin when it is gone.
    /// </summary>
    public static Vector3 Of(World world, string site) => world.Buildings.Find(site) is { } desk ? Stand(desk.Position, desk.Rotation) : Vector3.Zero;

    /// <summary>
    /// The yaw that faces <paramref name="desk"/> from <paramref name="from"/> (the engine's: atan2 of the X and Z offsets).
    /// </summary>
    public static float Facing(Vector3 from, Vector3 desk) => MathF.Atan2(desk.X - from.X, desk.Z - from.Z);
}
