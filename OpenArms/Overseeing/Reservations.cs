using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// The cages and poles kept for their pen's slave while it is out (docs/open-arms.md "Overseer desk"): at work, with the caravan, on loan, on a
/// travel pole or run away. Nobody else is put in one then: not by Capture, Capture in Town, a travel pole, a captor of the player, nor the game's
/// own caging (<see cref="CageGuard"/>), whoever orders it.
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
    public static HashSet<string> Of(World world, OverseerBoard board) => new(For(world, board).Keys, StringComparer.Ordinal);

    /// <summary>
    /// The cages of every desk's pens whose slave is out, each with the slave it is kept for.
    /// </summary>
    public static Dictionary<string, CharacterId> For(World world, OverseerBoard board)
    {
        var kept = new Dictionary<string, CharacterId>(StringComparer.Ordinal);
        foreach (var pen in board.Desks.Values.SelectMany(d => d.Pens))
        {
            if (Out(world, pen) is { IsNone: false } slave) kept[pen.Cage] = slave;
        }

        return kept;
    }

    /// <summary>
    /// Whether <paramref name="who"/> may not be put in <paramref name="cage"/>: the cage is kept for another slave of its pen, who is out.
    /// </summary>
    public static bool Refuses(IReadOnlyDictionary<string, CharacterId> kept, string cage, CharacterId who) =>
        kept.TryGetValue(cage, out var slave) && slave != who;

    /// <summary>
    /// Whether a pen keeps its cage: it has a slave, alive and still the player's (escaping too), who is not in the cage.
    /// </summary>
    public static bool Keeps(bool assigned, bool alive, bool playersSlave, bool inItsCage) => assigned && alive && playersSlave && !inItsCage;

    /// <summary>
    /// The pen's slave when it is out of its cage, else none.
    /// </summary>
    static CharacterId Out(World world, Pen pen)
    {
        var table = world.Characters;
        var who = pen.Slave == 0 ? CharacterId.None : world.LastingIds.Find(new LastingId(pen.Slave));
        if (who.IsNone || !table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { } c) return CharacterId.None;

        bool playersSlave = c.SlaveState is SlaveState or EscapingState && world.Player.Faction >= 0 && c.SlaveOwner == world.Player.Faction;
        bool inItsCage = c.IsImprisoned && c.InWhat == pen.Cage;
        return Keeps(true, table.Next[slot].Alive && c.Medical is not { Dead: true }, playersSlave, inItsCage) ? who : CharacterId.None;
    }
}
