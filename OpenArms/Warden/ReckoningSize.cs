using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;
using OpenArms.Captivity;

namespace OpenArms.Warden;

/// <summary>
/// How many men a leader's staged band brings (docs/open-arms.md "Reckoning size"): at least <see cref="Share"/> of the outpost's defenders, times
/// the squad size setting, and never fewer than the band as made. Each reckoning logs the sum it came to.
/// </summary>
public static class ReckoningSize
{
    /// <summary>
    /// The share of the outpost's defenders the band comes up to (the owner's number).
    /// </summary>
    public const double Share = 0.65;

    /// <summary>
    /// The recruit count of each entry of a scaled band (<see cref="RaidLeader.ScaledBand"/>), which the spawn's member cap cuts down: more than
    /// any outpost holds.
    /// </summary>
    public const int Recruits = 1000;

    /// <summary>
    /// The men the band brings: <see cref="Share"/> of <paramref name="defenders"/> times <paramref name="squadSize"/>, rounded up, or
    /// <paramref name="asMade"/> when that is more.
    /// </summary>
    public static int Men(int defenders, float squadSize, int asMade) => Math.Max(asMade, (int)Math.Ceiling(defenders * Share * squadSize - 1e-9));

    /// <summary>
    /// The fewest men the band as made brings at <paramref name="squadSize"/>: its leader, one of each fellow and the low end of each recruit range,
    /// scaled as the game scales a squad template's entries.
    /// </summary>
    public static int AsMade(RaidLeader leader, float squadSize) =>
        1 + leader.Fellows.Length * SquadFactory.Count(1, 1, squadSize, false, 0)
        + (leader.Recruits ?? []).Sum(r => SquadFactory.Count(r.Min, r.Min, squadSize, false, 0));

    /// <summary>
    /// Whether a character counts as one of the outpost's defenders: standing (not down or a prisoner), and of a played faction or of one allied to
    /// <paramref name="holder"/> and hostile to the raiders.
    /// </summary>
    public static bool Defends(bool down, bool imprisoned, bool player, bool ally, bool hostileToRaiders) =>
        !down && !imprisoned && (player || ally && hostileToRaiders);

    /// <summary>
    /// The outpost's defenders: every character within <paramref name="radius"/> of <paramref name="centre"/> who <see cref="Defends"/>.
    /// </summary>
    public static int Defenders(World world, PopulationData data, int holder, int raiders, Vector2 centre, float radius)
    {
        int count = 0;
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { } c) continue;

            var at = table.Next[s].Position;
            if (Vector2.Distance(new Vector2(at.X, at.Z), centre) > radius) continue;

            bool ally = data.Relations.IsAlly(c.Faction, holder);
            if (Defends(CaptiveWorld.Down(c), c.IsImprisoned, c.IsPlayer, ally, data.Relations.IsHostile(c.Faction, raiders))) count++;
        }

        return count;
    }

    /// <summary>
    /// The log line of a scaled band's sum.
    /// </summary>
    public static string Sum(string leader, string town, int defenders, float squadSize, int asMade, int men)
    {
        double wanted = Math.Ceiling(defenders * Share * squadSize - 1e-9);
        return FormattableString.Invariant(
            $"reckoning size, {leader} at {town}: {defenders} defenders x {Share} x squad size {squadSize} = {wanted}, band as made {asMade}, brings {men}");
    }
}
