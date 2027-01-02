using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using OpenArms.Slavery;

namespace OpenArms.Warden;

/// <summary>
/// How many men a raid leader's band brings (docs/open-arms.md "Raid leaders"): at least its own men, and for a band that grows with the outpost
/// (<see cref="RaidLeader.BandShare"/>) that share of the fighters at the outpost it raids, counted as its band sets out, up to <see cref="Most"/>.
/// </summary>
public static class BandSize
{
    /// <summary>
    /// The most men a growing band brings, its leader and fellows included.
    /// </summary>
    public const int Most = 60;

    /// <summary>
    /// The room a growing band's template keeps for more recruits past its own men, before the squad size setting: <see cref="Most"/> less its
    /// leader, his fellows and the fewest of its recruits.
    /// </summary>
    public static int Room(RaidLeader leader) => Most - 1 - leader.Fellows.Length - (leader.Recruits?.Sum(r => r.Min) ?? 0);

    /// <summary>
    /// The fewest men the band has: its leader, his fellows and the fewest of each of its recruits under the squad size setting
    /// <paramref name="squadMultiplier"/> (the game's rule: times it, rounded down, at least 1).
    /// </summary>
    public static int Own(RaidLeader leader, float squadMultiplier) =>
        1 + leader.Fellows.Length + (leader.Recruits?.Sum(r => Scaled(r.Min, squadMultiplier)) ?? 0);

    /// <summary>
    /// The men the band brings against <paramref name="fighters"/> at the outpost: its own men, or the leader's share of the fighters when that is
    /// more, never more than <see cref="Most"/> nor more than its template makes; 0 for a band that doesn't grow (its template decides).
    /// </summary>
    public static int Of(RaidLeader leader, int fighters, float squadMultiplier)
    {
        if (leader.BandShare is not { } share || leader.Recruits is not [_, ..]) return 0;

        int own = Own(leader, squadMultiplier);
        int room = Room(leader), made = 1 + leader.Fellows.Length;
        for (int i = 0; i < leader.Recruits.Length; i++) made += Scaled(leader.Recruits[i].Min + (i == 0 ? Math.Max(0, room) : 0), squadMultiplier);
        int most = Math.Min(Most, made);
        return Math.Clamp((int)Math.Ceiling(Math.Max(0, fighters) * share), own, Math.Max(own, most));
    }

    /// <summary>
    /// A member list's count under the squad size setting (<c>SquadFactory</c>'s rule).
    /// </summary>
    static int Scaled(int n, float multiplier) => n > 0 && multiplier != 1 ? Math.Max((int)(n * multiplier), 1) : n;

    /// <summary>
    /// The fighters at outpost <paramref name="town"/> against a raid of <paramref name="raiders"/> on <paramref name="holder"/>: the living,
    /// standing characters within its edge, neither carried, held, caged nor a slave, of a played faction or of one hostile to the raiders and not to
    /// the holder (allies, guards, a lord's people). Animals that fight count as anyone does.
    /// </summary>
    public static int Fighters(World world, int town, int holder, int raiders, FactionRelations relations)
    {
        if (world.Buildings.FindTown(town) is not { } outpost) return 0;

        var centre = new Vector2(outpost.Position.X, outpost.Position.Z);
        float reach = outpost.Radius * outpost.Radius;
        int count = 0;
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { } c) continue;

            var at = table.Next[s].Position;
            if (Vector2.DistanceSquared(new Vector2(at.X, at.Z), centre) > reach) continue;
            if (Fights(world, c, holder, raiders, relations)) count++;
        }

        return count;
    }

    /// <summary>
    /// Whether <paramref name="c"/> stands with <paramref name="holder"/> against a raid of <paramref name="raiders"/> (<see cref="Fighters"/>).
    /// </summary>
    public static bool Fights(World world, CharacterCold c, int holder, int raiders, FactionRelations relations)
    {
        if (c.Medical is { Dead: true } or { Incapacitated: true } || !c.CarriedBy.IsNone || c.IsImprisoned) return false;
        if (c.SlaveState != 0 || CaptiveSystem.HolderOf(world, c) >= 0 || c.Faction < 0 || c.Faction == raiders) return false;
        if (c.Faction == holder || Played.Faction(world, c.Faction)) return true;

        return raiders >= 0 && relations.IsHostile(c.Faction, raiders) && (holder < 0 || !relations.IsHostile(c.Faction, holder));
    }
}
