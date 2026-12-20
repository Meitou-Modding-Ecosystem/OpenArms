using System.Numerics;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation.Population;

namespace OpenArms.Overseeing;

/// <summary>
/// A town a market or rental trip walks to when no slaver or borrower is in the world near enough to be loaded (docs/open-arms.md "Missions"): its
/// name, where it stands and how near counts as being there.
/// </summary>
/// <param name="Name">The town's name.</param>
/// <param name="At">Where the town stands.</param>
/// <param name="Reach">How near its middle the overseer counts as there: its radius, at least <see cref="DealerTowns.MinReach"/>.</param>
/// <param name="Id">The placed town's lasting key (<see cref="DealerTowns.KeyOf"/>), as a desk's picked town names it.</param>
public sealed record DealerTown(string Name, Vector3 At, float Reach, string Id = "")
{
    /// <summary>
    /// Whether a point stands in the town.
    /// </summary>
    public bool Holds(Vector3 at) => Vector3.Distance(At, at) <= Reach;
}

/// <summary>
/// The towns whose people can deal with a caravan, read from the game data: a town keeps a slaver (or a borrower) when a squad it houses (its
/// residents, bar squads or default residents) has a member whose dialogue carries Open Arms' sale (or loan) effect. Only characters near the
/// player's are loaded, so a trip finds the dealers of a far town only by walking there.
/// </summary>
public sealed class DealerTowns
{
    #region Choosing

    /// <summary>
    /// The least distance that counts as being in a town, so a small one is still reached: 50 m.
    /// </summary>
    public const float MinReach = 500;

    /// <summary>
    /// Whether a town's people can deal by an effect, by town record and effect.
    /// </summary>
    readonly Dictionary<(string Town, int Effect), bool> _keeps = [];

    /// <summary>
    /// Every placed town of a faction other than the player's and not hostile to it whose people deal by <paramref name="effect"/>.
    /// </summary>
    public List<DealerTown> Of(GameDatabase data, PopulationData pop, int player, int effect)
    {
        var towns = new List<DealerTown>();
        foreach (var site in pop.Sites)
        {
            int faction = site.Index < pop.SiteFactions.Count ? pop.SiteFactions[site.Index] : -1;
            if (!Open(faction, player, pop.Relations.IsHostile) || !Keeps(data, pop.Dialogue, site.Town, effect)) continue;

            towns.Add(new DealerTown(site.Town.ShownName(), site.Position, Math.Max(MinReach, site.Town.Radius), KeyOf(site)));
        }

        return towns;
    }

    /// <summary>
    /// Whether a town of <paramref name="faction"/> may be dealt with: it has a faction, not the player's, not hostile to it.
    /// </summary>
    public static bool Open(int faction, int player, Func<int, int, bool> hostile) =>
        faction >= 0 && faction != player && (player < 0 || !hostile(faction, player));

    /// <summary>
    /// The town to walk to: the nearest to <paramref name="from"/>; for a loan (<paramref name="within"/> set), one drawn among those within that
    /// distance of it, the nearest with none there. Null with none.
    /// </summary>
    public static DealerTown? Choose(IReadOnlyList<DealerTown> towns, Vector3 from, float? within, Random random)
    {
        if (towns.Count == 0) return null;

        var byDistance = towns.OrderBy(t => Vector3.Distance(t.At, from)).ToList();
        if (within is not { } range) return byDistance[0];

        var near = byDistance.Where(t => Vector3.Distance(t.At, from) <= range).ToList();
        return near.Count > 0 ? near[random.Next(near.Count)] : byDistance[0];
    }

    /// <summary>
    /// Every placed town, whoever holds it.
    /// </summary>
    public static IEnumerable<DealerTown> All(PopulationData pop) =>
        pop.Sites.Select(site => new DealerTown(site.Town.ShownName(), site.Position, Math.Max(MinReach, site.Town.Radius), KeyOf(site)));

    /// <summary>
    /// A placed town's lasting key: its own town record (not a replacement's) and its place in the world's list of sites.
    /// </summary>
    public static string KeyOf(TownSite site) => $"{site.Record.Id}@{site.Index}";

    /// <summary>
    /// The towns a desk's player may pick for a trip, nearest first: those within <paramref name="range"/> of <paramref name="from"/>, and the
    /// nearest always, at most <paramref name="most"/>.
    /// </summary>
    public static List<DealerTown> InRange(IEnumerable<DealerTown> towns, Vector3 from, float range, int most)
    {
        var byDistance = towns.OrderBy(t => Vector3.Distance(t.At, from)).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
        return [.. byDistance.Where((t, i) => i == 0 || Vector3.Distance(t.At, from) <= range).Take(most)];
    }

    /// <summary>
    /// The name of the nearest of <paramref name="towns"/> whose reach holds <paramref name="at"/>, or null when it stands in none.
    /// </summary>
    public static string? At(IEnumerable<DealerTown> towns, Vector3 at) => towns
        .Where(t => Vector3.Distance(t.At, at) <= t.Reach)
        .OrderBy(t => Vector3.Distance(t.At, at))
        .FirstOrDefault()?.Name;

    #endregion

    #region Reading

    /// <summary>
    /// Whether some squad the town houses has a member whose dialogue carries the effect, remembered per town.
    /// </summary>
    bool Keeps(GameDatabase data, DialogueDatabase dialogue, TownData town, int effect)
    {
        if (_keeps.TryGetValue((town.Id, effect), out bool known)) return known;

        bool keeps = Squads(town)
            .Select(data.Find)
            .OfType<GameRecord>()
            .Select(SquadTemplate.From)
            .Any(t => Members(t).Any(m => dialogue.SetFor(m.Character, t.Id, m.Leader, player: false, animal: false).HasEffect(effect)));
        return _keeps[(town.Id, effect)] = keeps;
    }

    /// <summary>
    /// The squads a town houses: its residents, bar squads and default residents.
    /// </summary>
    public static IEnumerable<string> Squads(TownData town) =>
        town.Residents.Concat(town.BarSquads).Concat(town.DefaultResident).Select(l => l.Id).Distinct(StringComparer.Ordinal);

    /// <summary>
    /// A squad's people: its leader, then the others.
    /// </summary>
    public static IEnumerable<(string Character, bool Leader)> Members(SquadTemplate squad)
    {
        if (squad.Leader is { } leader) yield return (leader.Id, true);
        foreach (var member in squad.Squad.Concat(squad.Squad2)) yield return (member.Id, false);
    }

    #endregion
}
