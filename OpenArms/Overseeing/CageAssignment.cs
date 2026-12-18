using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace OpenArms.Overseeing;

/// <summary>
/// Who one of the player's cages or poles is assigned to (docs/open-arms.md "Overseer desk"), as its building panel shows it: the desk that runs
/// it (null: none), that desk's overseer (null: none), the slave it belongs to (null: none) and where that slave is when not inside.
/// </summary>
/// <param name="Desk">The name of the overseer desk running it, or null.</param>
/// <param name="Overseer">The name of that desk's overseer, or null.</param>
/// <param name="Slave">The name of the slave it belongs to, or null.</param>
/// <param name="Away">Where that slave is when it is not inside: on loan, with the caravan or out working; null when inside or none.</param>
public sealed record CageAssignment(string? Desk, string? Overseer, string? Slave, string? Away)
{
    /// <summary>
    /// Where a pen's slave is when not inside its cage.
    /// </summary>
    public const string OnLoan = "on loan", WithCaravan = "with the caravan", OutWorking = "out working";

    /// <summary>
    /// The bars' names and tooltips: the desk, its overseer once it has a desk, and the slave it belongs to.
    /// </summary>
    public IEnumerable<(string Name, string Tooltip)> Rows()
    {
        yield return Desk is { } desk
            ? (ModText.Format("Desk: {1}", desk), ModText.Get("The overseer desk that runs this cage. Choose cages on the desk to change it."))
            : (ModText.Get("Desk: none"), ModText.Get("No overseer desk runs this cage. Add it with Choose cages on a desk."));
        if (Desk is not null)
        {
            string name = Overseer is { } overseer ? ModText.Format("Overseer: {1}", overseer) : ModText.Get("Overseer: none");
            yield return (name, ModText.Get("Who works the desk this cage belongs to."));
        }

        if (Slave is { } slave)
        {
            string name = Away is { } away ? ModText.Format("Belongs to: {1} ({2})", slave, ModText.Get(away)) : ModText.Format("Belongs to: {1}", slave);
            yield return (name, ModText.Get("The slave this cage is kept for. The overseer puts it back only here."));
        }
    }

    /// <summary>
    /// Each of the player's cages and poles by building site id: those the desks run, then the rest with none.
    /// </summary>
    public static Dictionary<string, CageAssignment> Of(World world, GameDatabase data, OverseerBoard board)
    {
        var all = new Dictionary<string, CageAssignment>(StringComparer.Ordinal);
        foreach (var desk in board.Desks.Values)
        {
            var overseer = Caravan.OverseerOf(world, desk.Site);
            string? overseerName = overseer.IsNone ? null : world.Characters.NameOf(overseer);
            string deskName = PenSight.SiteName(world, data, desk.Site);
            foreach (var pen in desk.Pens)
            {
                if (world.Fixtures.Find(pen.Cage) is not { } cage) continue;

                var (slave, away) = SlaveOf(world, pen, cage);
                all[cage.Building] = new CageAssignment(deskName.Length > 0 ? deskName : ModText.Get("Overseer desk"), overseerName, slave, away);
            }
        }

        foreach (var cage in world.Fixtures.All.Where(f => f.Kind == FixtureKind.Cage && f.Owner >= 0 && f.Owner == world.Player.Faction))
            all.TryAdd(cage.Building, new CageAssignment(null, null, null, null));

        return all;
    }

    /// <summary>
    /// The name of a pen's slave and where it is when not in the cage; nulls for a pen with none, or one whose slave is gone.
    /// </summary>
    static (string? Slave, string? Away) SlaveOf(World world, Pen pen, Fixture cage)
    {
        if (pen.Slave == 0) return (null, null);

        var who = world.LastingIds.Find(new LastingId(pen.Slave));
        if (who.IsNone || !world.Characters.IsAlive(who)) return (null, null);

        string? away = cage.Occupant == who ? null : pen.OnLoan ? OnLoan : pen.Away ? WithCaravan : OutWorking;
        return (world.Characters.NameOf(who), away);
    }
}
