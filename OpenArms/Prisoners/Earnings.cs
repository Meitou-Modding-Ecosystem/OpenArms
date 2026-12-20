using System.Runtime.CompilerServices;
using Meitou.Simulation;

namespace OpenArms.Prisoners;

/// <summary>
/// Where a played faction's money from its slaves came from (docs/open-arms.md "Prisoners window").
/// </summary>
public enum Income : byte
{
    /// <summary>
    /// A borrower paid for slaves on loan.
    /// </summary>
    Rent,

    /// <summary>
    /// A slaver bought slaves.
    /// </summary>
    Sale,

    /// <summary>
    /// A jail paid the bounties on slaves handed in.
    /// </summary>
    Bounty,
}

/// <summary>
/// The payments for slaves made in a world since <see cref="PrisonerSystem"/> last took them: the sale, the loan and the jail add one as they pay,
/// wherever they run, and the system books them by day.
/// </summary>
public static class Earnings
{
    /// <summary>
    /// The payments not yet taken, per world.
    /// </summary>
    static readonly ConditionalWeakTable<World, List<(int Faction, Income Kind, long Cats)>> Pending = [];

    /// <summary>
    /// Notes that <paramref name="faction"/> was paid <paramref name="cats"/> for slaves; nothing for no faction or no money.
    /// </summary>
    public static void Add(World world, int faction, Income kind, long cats)
    {
        if (faction < 0 || cats <= 0) return;

        var list = Pending.GetOrCreateValue(world);
        lock (list) list.Add((faction, kind, cats));
    }

    /// <summary>
    /// The payments noted in <paramref name="world"/> since the last take, oldest first; they are forgotten here.
    /// </summary>
    public static List<(int Faction, Income Kind, long Cats)> Take(World world)
    {
        if (!Pending.TryGetValue(world, out var list)) return [];

        lock (list)
        {
            var taken = list.ToList();
            list.Clear();
            return taken;
        }
    }
}
