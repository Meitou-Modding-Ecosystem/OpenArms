using System.Numerics;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Player;

namespace OpenArms;

/// <summary>
/// The engine's own sight, as its crime witnesses see (docs/game/perception.md "Sight"): the view factor within range (<see cref="SightMap.Sees"/>),
/// with the light of both and the target's stealth while it sneaks, then the engine's sight ray (<c>SightRay.Clear</c>, found by reflection: the
/// engine keeps it internal), so walls, floors and the terrain block it, but not the bars of the target's own cage. A character's senses are no
/// substitute: they hold only the characters its look gathered (enemies, kin, fighters, a quota of strangers), so a watcher had no entry on its
/// own slaves and never saw one.
/// </summary>
public static class EngineSight
{
    /// <summary>
    /// <c>SightRay.Clear(World, IRagdollEnvironment?, int looker, Vector3 eye, Vector3 target)</c>, or null.
    /// </summary>
    static readonly MethodInfo? Line = typeof(World).Assembly.GetType("Meitou.Simulation.Perception.SightRay")?.GetMethods(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
        .FirstOrDefault(m => m.Name == "Clear" && m.GetParameters() is { Length: 5 } p && p[0].ParameterType == typeof(World));

    /// <summary>
    /// Whether the engine's sight ray was found.
    /// </summary>
    public static bool Found => Line is not null;

    /// <summary>
    /// The view factor of the character in <paramref name="looker"/> on the one in <paramref name="target"/> (0: unseen), as a crime witness
    /// sees: the looker's sight range by its race and the weather, the target's stealth while it sneaks.
    /// </summary>
    public static float Sees(World world, int looker, int target)
    {
        var table = world.Characters;
        if (table.Cold(looker) is not { } eyes || table.Cold(target) is not { } seen) return 0;

        var eye = table.Next[looker].Position;
        var at = table.Next[target].Position;
        float range = AggroSystem.RangeOf(eyes, AggroSystem.OutdoorSight);
        float stealth = (seen.Orders & CharacterOrders.Sneak) != 0 ? Orders.Stealth(seen) : -1;
        float v = world.Sight.Sees(looker, target, eye, at, range, stealth);
        if (!(v > 0)) return 0;

        return Clear(world, looker, target) ? v : 0;
    }

    /// <summary>
    /// How far short of a caged target the ray ends: 1.5 m, the cage's own bars round it. The engine's ray forgives a hit only 0.2 m short of
    /// its target, so a cage's bars hid everyone held in it from every look.
    /// </summary>
    public const float CageSlack = 15;

    /// <summary>
    /// Whether nothing solid stands between the character in <paramref name="looker"/> and the one in <paramref name="target"/> (the engine's
    /// sight ray: the terrain and the buildings' collision), the ray ending <see cref="CageSlack"/> short of a caged target; true without the
    /// engine's ray.
    /// </summary>
    public static bool Clear(World world, int looker, int target)
    {
        if (Line is null) return true;

        var table = world.Characters;
        var eye = table.Next[looker].Position;
        var at = RayEnd(eye, table.Next[target].Position, table.Cold(target)?.IsImprisoned == true);
        var buildings = world.SystemOf<Meitou.Simulation.Combat.CombatSystem>()?.Buildings;
        return Line.Invoke(null, [world, buildings, looker, eye, at]) is true;
    }

    /// <summary>
    /// Where the ray to a target at <paramref name="at"/> ends: at it, or <see cref="CageSlack"/> short of it toward the eye when it is caged (at the
    /// eye when nearer than that).
    /// </summary>
    public static Vector3 RayEnd(Vector3 eye, Vector3 at, bool caged)
    {
        if (!caged) return at;

        float distance = Vector3.Distance(eye, at);
        if (distance <= CageSlack) return eye;

        return at + (eye - at) * (CageSlack / distance);
    }
}
