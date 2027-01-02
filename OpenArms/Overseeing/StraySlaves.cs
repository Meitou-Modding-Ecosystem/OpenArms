using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace OpenArms.Overseeing;

/// <summary>
/// Slaves of the player's standing loose in the base with no pen to go home to (docs/open-arms.md "Stray slaves"): the nearest desk takes each into
/// one of its empty cages whose own slave is gone, and its overseer looks after it from then on, as for any let out slave.
/// </summary>
public static class StraySlaves
{
    /// <summary>
    /// Ticks between looks for strays.
    /// </summary>
    public const int EveryTicks = 60;

    /// <summary>
    /// Takes each stray slave into a pen of the nearest desk that has room (<see cref="Adopts"/>); writes a line to the log for each.
    /// </summary>
    public static void Step(World world, Meitou.Data.GameDatabase data, OverseerBoard board, Action<string>? log)
    {
        foreach (var (stray, lasting, at) in Strays(world, board))
        {
            if (Home(world, board, at) is not { } home) continue;

            TakeIn(home.Pen, lasting);
            log?.Invoke($"stray: {world.Characters.NameOf(stray)} had no cage to go home to; the desk by {PenSight.SiteName(world, data, home.Desk.Site)} takes it into its cage {home.Pen.Cage}");
        }
    }

    /// <summary>
    /// Makes the pen the stray's home: the stray stays at home (no caravan), so it is brought into its cage rather than taken on the trip its last
    /// slave was set for, a sale or a jail among them.
    /// </summary>
    public static void TakeIn(Pen pen, ulong stray)
    {
        pen.Slave = stray;
        pen.Caravan = CaravanKind.Home;
        pen.Away = false;
    }

    /// <summary>
    /// Whether a pen can take in a stray: its cage is empty and its own slave is gone (none, dead, or no longer a slave of the player's).
    /// </summary>
    public static bool Adopts(bool cageEmpty, bool slaveGone, bool onLoan) => cageEmpty && slaveGone && !onLoan;

    /// <summary>
    /// The player's slaves out of any cage, not carried and in no pen, with their lasting ids and positions.
    /// </summary>
    static IEnumerable<(CharacterId Who, ulong Lasting, Vector3 At)> Strays(World world, OverseerBoard board)
    {
        var table = world.Characters;
        var kept = board.AllPens.Select(p => p.Slave).Where(s => s != 0).ToHashSet();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsImprisoned: false } c || !c.CarriedBy.IsNone) continue;
            if (!PenSight.IsPlayersSlave(world, c)) continue;

            var id = table.IdOf(slot);
            ulong lasting = world.LastingIds.GetOrGive(id).Value;
            if (kept.Contains(lasting)) continue;

            yield return (id, lasting, table.Next[slot].Position);
        }
    }

    /// <summary>
    /// The pen that takes in a stray standing at <paramref name="at"/>: on the nearest desk whose base reaches it, the first pen that
    /// <see cref="Adopts"/>; null with none.
    /// </summary>
    static (Desk Desk, Pen Pen)? Home(World world, OverseerBoard board, Vector3 at)
    {
        var desks = board.Desks.Values
            .Select(d => (Desk: d, Site: world.Buildings.Find(d.Site)))
            .Where(d => d.Site is { Destroyed: false } site && Vector3.Distance(site.Position, at) <= OverseerSystem.BaseReach(world, site.Position))
            .OrderBy(d => Vector3.Distance(d.Site!.Position, at));
        foreach (var (desk, _) in desks)
        {
            var open = desk.Pens.Where(p => Takes(world, p)).ToList();
            if ((open.FirstOrDefault(p => !p.Follows) ?? open.FirstOrDefault()) is { } pen) return (desk, pen);
        }

        return null;
    }

    /// <summary>
    /// Whether the pen can take in a stray now (<see cref="Adopts"/>).
    /// </summary>
    static bool Takes(World world, Pen pen)
    {
        bool empty = world.Fixtures.Find(pen.Cage) is { } cage && cage.Occupant.IsNone && FixtureRegistry.IsFree(world.Characters, cage);
        return Adopts(empty, Gone(world, pen.Slave), pen.OnLoan);
    }

    /// <summary>
    /// Whether a pen's slave is gone: none, not in the world, dead, or no longer a slave of the player's.
    /// </summary>
    static bool Gone(World world, ulong slave)
    {
        if (slave == 0) return true;

        var who = world.LastingIds.Find(new LastingId(slave));
        var table = world.Characters;
        if (who.IsNone || !table.TryResolveNext(who, out int slot) || !table.Next[slot].Alive) return true;

        var c = table.Cold(slot);
        return !PenSight.IsPlayersSlave(world, c) && c?.SlaveState != 2;
    }
}
