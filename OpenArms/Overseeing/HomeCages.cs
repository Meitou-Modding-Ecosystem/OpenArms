using Meitou.Data;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using OpenArms.Capturing;

namespace OpenArms.Overseeing;

/// <summary>
/// The selection puts a slave of the player's back in its own cage (docs/open-arms.md "Put back in cage"): <paramref name="Characters"/> are the
/// selection, <paramref name="Slave"/> the slave right-clicked; <paramref name="Shift"/> puts it behind the orders the carrier has.
/// </summary>
public sealed record ReturnToCageCommand(IReadOnlyList<CharacterId> Characters, CharacterId Slave, bool Shift = false) : SimCommand;

/// <summary>
/// A slave's own cage as its right-click row shows it: the cage's fixture id, its shown name, and whether the slave can go in now (nobody else in
/// it).
/// </summary>
public sealed record HomeCage(string Cage, string Name, bool Free);

/// <summary>
/// Put back in cage (docs/open-arms.md "Put back in cage"): a slave of the player's out of its cage, awake or not, can be put back in exactly the
/// cage that owns it (<see cref="Pen.Slave"/>) by any character of the player's, as when its overseer is down and nobody knows its cage. The
/// nearest selected character that can carry lifts it with the game's lift order and puts it in that cage with the game's put in cage order.
/// </summary>
public static class HomeCages
{
    /// <summary>
    /// The row's caption: the cage's name goes in it.
    /// </summary>
    public const string Caption = "Put Back in Cage ({1})";

    /// <summary>
    /// The own cage of every slave of the player's who is out of a cage and not on loan, by character.
    /// </summary>
    public static Dictionary<CharacterId, HomeCage> Of(World world, GameDatabase data, OverseerBoard board)
    {
        var homes = new Dictionary<CharacterId, HomeCage>();
        foreach (var pen in board.AllPens)
        {
            if (Home(world, pen) is not { } home) continue;

            homes[home.Slave] = new HomeCage(home.Cage.Id, DeskViews.CageName(world, data, home.Cage.Id), home.Free);
        }

        return homes;
    }

    /// <summary>
    /// Sends the nearest selected character that can carry to lift the slave and put it in its own cage; false when the slave has no cage to go
    /// back to, its cage holds someone else, the slave is not the sender's, or nobody selected can carry.
    /// </summary>
    public static bool Return(World world, OverseerBoard board, ReturnToCageCommand command)
    {
        if (world.Characters.TryResolveNext(command.Slave, out int slot) is false || world.Characters.Cold(slot) is not { LastingId.IsNone: false } c)
            return false;
        if (board.AllPens.FirstOrDefault(p => p.Slave == c.LastingId.Value) is not { } pen) return false;
        if (Home(world, pen) is not { Free: true } home || !Sender(world, command, c.SlaveOwner)) return false;
        if (TakeOut.Carrier(world, command.Characters, world.Characters.Next[slot].Position, command.Shift) is not { } carrier) return false;

        // Behind other orders the lift's check now says nothing of its turn later (the carrier may hold another slave), so both are queued anyway.
        if (!world.GiveOrder(carrier, TaskType.LiftPersonPlayerOrder, home.Slave, queued: command.Shift).CanRun && !command.Shift) return false;

        world.GiveOrder(carrier, TaskType.PutInCage, site: home.Cage.Id, queued: true);
        return true;
    }

    /// <summary>
    /// A pen's slave when it is a living slave of the cage's own faction, or its runaway once down (<see cref="Returns"/>), out of any cage and not
    /// on loan, with the pen's cage and whether the slave can go in; null otherwise: a slave now another clan's has no home in the old owner's cage.
    /// </summary>
    static (CharacterId Slave, Fixture Cage, bool Free)? Home(World world, Pen pen)
    {
        if (pen.Slave == 0 || pen.OnLoan || world.Fixtures.Find(pen.Cage) is not { Kind: FixtureKind.Cage } cage) return null;

        var who = world.LastingIds.Find(new LastingId(pen.Slave));
        var table = world.Characters;
        if (who.IsNone || !table.TryResolveNext(who, out int slot) || !table.Next[slot].Alive) return null;
        if (table.Cold(slot) is not { IsImprisoned: false, IsPlayer: false } c || c.Medical is { Dead: true }) return null;
        if (c.SlaveOwner != cage.Owner || !Played.Faction(world, c.SlaveOwner) || !Returns(c.SlaveState, c.Medical is { Incapacitated: true } or { Crawling: true })) return null;

        return (who, cage, FixtureRegistry.IsFreeFor(table, cage, who));
    }

    /// <summary>
    /// Whether a character of a slave state is put back: a slave (1), or an escaping one (2) once it is <paramref name="down"/>.
    /// </summary>
    public static bool Returns(int slaveState, bool down) => slaveState == 1 || slaveState == 2 && down;

    /// <summary>
    /// Whether the command's sender owns the slave: a joined player's seat faction, or any played faction for a command with no seat.
    /// </summary>
    static bool Sender(World world, SimCommand command, int owner) =>
        world.Players.SeatOf(command) is { Faction.Index: >= 0 and var faction } ? faction == owner : Played.Faction(world, owner);
}
