using System.Numerics;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Player;

namespace OpenArms;

/// <summary>
/// The engine's own sight test, the one its crime witnesses use (engine <c>SightRay.Sees</c>, docs/game/perception.md "Sight"): the view factor
/// within range, with the light of both and the target's stealth while it sneaks, then the ray, so walls, floors and the terrain block it. Found
/// by reflection (the engine keeps it internal); without it, the view factor alone (<see cref="SightMap.Sees"/>). A character's senses are no
/// substitute: they hold only the characters its look gathered (enemies, kin, fighters, a quota of strangers), so a watcher had no entry on its
/// own slaves and never saw one.
/// </summary>
public static class EngineSight
{
    /// <summary>
    /// <c>SightRay.Sees(World, int looker, int target, Vector3 eye, Vector3 at, float outdoor, float stealth)</c>, or null.
    /// </summary>
    static readonly MethodInfo? Ray = typeof(World).Assembly.GetType("Meitou.Simulation.Perception.SightRay")?.GetMethod("Sees",
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
        [typeof(World), typeof(int), typeof(int), typeof(Vector3), typeof(Vector3), typeof(float), typeof(float)]);

    /// <summary>
    /// <c>SightRay.Clear(World, IRagdollEnvironment?, int looker, Vector3 eye, Vector3 target)</c>, or null.
    /// </summary>
    static readonly MethodInfo? Line = typeof(World).Assembly.GetType("Meitou.Simulation.Perception.SightRay")?.GetMethods(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
        .FirstOrDefault(m => m.Name == "Clear" && m.GetParameters() is { Length: 5 } p && p[0].ParameterType == typeof(World));

    /// <summary>
    /// Whether both of the engine's sight methods were found.
    /// </summary>
    public static bool Found => Ray is not null && Line is not null;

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
        if (Ray?.Invoke(null, [world, looker, target, eye, at, range, stealth]) is float v) return v;

        return world.Sight.Sees(looker, target, eye, at, range, stealth);
    }

    /// <summary>
    /// Whether nothing solid stands between the character in <paramref name="looker"/> and the one in <paramref name="target"/> (the engine's
    /// sight ray: the terrain and the buildings' collision); true without the engine's ray.
    /// </summary>
    public static bool Clear(World world, int looker, int target)
    {
        if (Line is null) return true;

        var table = world.Characters;
        var buildings = world.SystemOf<Meitou.Simulation.Combat.CombatSystem>()?.Buildings;
        return Line.Invoke(null, [world, buildings, looker, table.Next[looker].Position, table.Next[target].Position]) is true;
    }
}
