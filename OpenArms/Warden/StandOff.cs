using System.Numerics;

namespace OpenArms.Warden;

/// <summary>
/// Where a staged raid stops to talk (docs/open-arms.md "Raid leaders"): the nearest walkable spot toward where it comes from that lies past every
/// turret's reach and the outpost's edge by a margin, so the player can see and hear it without its men being shot at once.
/// </summary>
public static class StandOff
{
    /// <summary>
    /// How far past the turrets' reach and the outpost's edge the spot lies, in world units (20 m).
    /// </summary>
    public const float Margin = 200;

    /// <summary>
    /// How far a turret shoots at most for its range: the game's test is distance squared under range squared times a height factor of up to 1.5
    /// for a turret above its target.
    /// </summary>
    public static readonly float ReachFactor = MathF.Sqrt(1.5f);

    /// <summary>
    /// The steps of the search along a line, and how far past the edge it looks, in world units.
    /// </summary>
    const float Step = 50, Depth = 4000;

    /// <summary>
    /// The turns of the line tried in order when the straight one finds no spot, in degrees.
    /// </summary>
    static readonly int[] Turns = [0, 20, -20, 40, -40, 60, -60, 90, -90, 120, -120, 150, -150, 180];

    /// <summary>
    /// The spot for an outpost at <paramref name="centre"/> of <paramref name="radius"/> with turrets at <paramref name="turrets"/> (each with its
    /// range), on the line toward <paramref name="toward"/> or the nearest turn of it; null when no line has one.
    /// </summary>
    public static Vector2? Find(Vector2 centre, float radius, IReadOnlyList<(Vector2 At, float Range)> turrets, Vector2 toward,
        Func<Vector2, bool> walkable)
    {
        var way = toward - centre;
        way = way.LengthSquared() < 1 ? Vector2.UnitX : Vector2.Normalize(way);
        foreach (int turn in Turns)
            if (Along(centre, radius, turrets, Turned(way, turn), walkable) is { } spot) return spot;

        return null;
    }

    /// <summary>
    /// Whether <paramref name="at"/> lies past every turret's reach and the outpost's edge by the margin.
    /// </summary>
    public static bool Clear(Vector2 at, Vector2 centre, float radius, IReadOnlyList<(Vector2 At, float Range)> turrets) =>
        Vector2.Distance(at, centre) >= radius + Margin && turrets.All(t => Vector2.Distance(at, t.At) >= t.Range * ReachFactor + Margin);

    /// <summary>
    /// The first clear and walkable spot on the line from the outpost's edge along <paramref name="way"/>.
    /// </summary>
    static Vector2? Along(Vector2 centre, float radius, IReadOnlyList<(Vector2 At, float Range)> turrets, Vector2 way, Func<Vector2, bool> walkable)
    {
        for (float d = radius + Margin; d <= radius + Margin + Depth; d += Step)
        {
            var at = centre + way * d;
            if (Clear(at, centre, radius, turrets) && walkable(at)) return at;
        }

        return null;
    }

    /// <summary>
    /// <paramref name="way"/> turned by <paramref name="degrees"/>.
    /// </summary>
    static Vector2 Turned(Vector2 way, int degrees)
    {
        float a = degrees * MathF.PI / 180;
        return new Vector2(way.X * MathF.Cos(a) - way.Y * MathF.Sin(a), way.X * MathF.Sin(a) + way.Y * MathF.Cos(a));
    }
}
