using System.Numerics;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// An overseer leading its caravan walks at its slowest slave's pace (docs/open-arms.md "Caravan pace", after Close Ranks' leader pace): no faster
/// than the top speed of the slowest slave walking with it (or another mod's speed cap on that slave), and slower while one falls behind, through
/// the engine's speed caps under the mod's key, whatever walk, run or group speed the overseer is set to. Slaves who are down or carried don't
/// count. The caps are not saved: they are worked out again every step, and a new world starts with none.
/// </summary>
public sealed class CaravanPace
{
    #region Rules

    /// <summary>
    /// The key of the mod's cap.
    /// </summary>
    public const string Key = "open.arms.caravan-pace";

    /// <summary>
    /// How far a slave may be from the overseer and still count as with it: 5 m. Past it the overseer starts to slow so the slave catches up.
    /// </summary>
    public const float Near = 50;

    /// <summary>
    /// The distance from the overseer at which a slave slows it the most (<see cref="CatchUp"/>): where a leading overseer stops to wait
    /// (<see cref="Missions.WaitDistance"/>).
    /// </summary>
    public const float Far = Missions.WaitDistance;

    /// <summary>
    /// The share of a far slave's pace its overseer walks at, so the slave gains on it.
    /// </summary>
    public const float CatchUp = 0.75f;

    /// <summary>
    /// The share of a slave's pace its overseer walks at for a slave <paramref name="away"/> from it: all of it within <see cref="Near"/>, falling
    /// evenly to <see cref="CatchUp"/> at <see cref="Far"/> and beyond.
    /// </summary>
    public static float Behind(float away)
    {
        float t = Math.Clamp((away - Near) / (Far - Near), 0, 1);
        return 1 - t * (1 - CatchUp);
    }

    /// <summary>
    /// A slave's pace: its top speed, or another mod's speed cap on it when lower (the engine holds its walk to that).
    /// </summary>
    public static float PaceOf(float topSpeed, float? otherCap) => otherCap is { } cap ? MathF.Min(topSpeed, cap) : topSpeed;

    /// <summary>
    /// The overseer's cap from its slaves' paces and how far each is from it: the lowest of each pace times <see cref="Behind"/>; null with none.
    /// </summary>
    public static float? Slowest(IEnumerable<(float Pace, float Away)> slaves)
    {
        float? slowest = null;
        foreach (var (pace, away) in slaves)
        {
            float speed = pace * Behind(away);
            if (slowest is not { } s || speed < s) slowest = speed;
        }

        return slowest;
    }

    #endregion

    #region World

    /// <summary>
    /// The overseers capped now.
    /// </summary>
    readonly HashSet<CharacterId> _capped = [];

    /// <summary>
    /// Caps each overseer leading a caravan at its slowest walking slave's pace; lifts the cap of every overseer no longer leading. Serial phases.
    /// </summary>
    public void Apply(World world, IEnumerable<(CharacterId Overseer, IReadOnlyList<CharacterId> Slaves)> leading)
    {
        var now = new HashSet<CharacterId>();
        foreach (var (overseer, slaves) in leading)
        {
            if (!world.Characters.TryResolveNext(overseer, out int lead) || world.Characters.Cold(lead) is not { } cold) continue;
            if (Slowest(Walking(world, lead, slaves)) is not { } cap) continue;

            cold.SpeedCaps.Set(Key, cap);
            now.Add(overseer);
        }

        foreach (var overseer in _capped.Except(now))
            if (world.Characters.TryResolveNext(overseer, out int slot) && world.Characters.Cold(slot) is { } cold) cold.SpeedCaps.Remove(Key);

        _capped.Clear();
        _capped.UnionWith(now);
    }

    /// <summary>
    /// The pace of each slave walking with the overseer in <paramref name="lead"/>, and how far from it on the ground: alive, awake, not crawling
    /// and not carried.
    /// </summary>
    static IEnumerable<(float Pace, float Away)> Walking(World world, int lead, IReadOnlyList<CharacterId> slaves)
    {
        var table = world.Characters;
        var at = table.Next[lead].Position;
        foreach (var slave in slaves)
        {
            if (!table.TryResolveNext(slave, out int slot) || !table.Next[slot].Alive || table.Cold(slot) is not { } cold) continue;
            if (cold.Medical is { } medical && SlaveCarry.Downed(medical) || !cold.CarriedBy.IsNone) continue;

            var hot = table.Next[slot];
            yield return (PaceOf(hot.MaxSpeed, cold.SpeedCaps.Lowest), Flat(hot.Position - at));
        }
    }

    /// <summary>
    /// The length of <paramref name="v"/> on the ground (heights ignored).
    /// </summary>
    static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);

    #endregion
}
