using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// The cages and poles kept for their pen's slave while it is out (docs/open-arms.md "Overseer desk"): at work, with the caravan, on loan, on a
/// travel pole or run away. Nobody else is put in one then: not by Capture, Capture in Town, a travel pole or a captor of the player.
/// </summary>
public static class Reservations
{
    /// <summary>
    /// The game's slave states: 1 slave, 2 escaping.
    /// </summary>
    const byte SlaveState = 1, EscapingState = 2;

    /// <summary>
    /// The cages of every desk's pens whose slave is out.
    /// </summary>
    public static HashSet<string> Of(World world, OverseerBoard board)
    {
        var reserved = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pen in board.Desks.Values.SelectMany(d => d.Pens))
        {
            if (Out(world, pen)) reserved.Add(pen.Cage);
        }

        return reserved;
    }

    /// <summary>
    /// Whether a pen keeps its cage: it has a slave, alive and still the player's (escaping too), who is not in the cage.
    /// </summary>
    public static bool Keeps(bool assigned, bool alive, bool playersSlave, bool inItsCage) => assigned && alive && playersSlave && !inItsCage;

    /// <summary>
    /// Whether the pen's slave is out of its cage.
    /// </summary>
    static bool Out(World world, Pen pen)
    {
        var table = world.Characters;
        var who = pen.Slave == 0 ? CharacterId.None : world.LastingIds.Find(new LastingId(pen.Slave));
        if (who.IsNone || !table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { } c) return false;

        bool playersSlave = c.SlaveState is SlaveState or EscapingState && world.Player.Faction >= 0 && c.SlaveOwner == world.Player.Faction;
        bool inItsCage = c.IsImprisoned && c.InWhat == pen.Cage;
        return Keeps(true, table.Next[slot].Alive && c.Medical is not { Dead: true }, playersSlave, inItsCage);
    }
}
