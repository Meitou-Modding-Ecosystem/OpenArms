using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// Caravan guards carry the caravan's downed slaves the overseer can't (docs/open-arms.md "Caravan guards"): the overseer picks a fallen slave up
/// first, and a guard takes one only while the overseer already fetches or carries another, or can't carry at all. The nearest free guard who can
/// carry walks to the slave and picks it up, carries it on behind the overseer and puts it down once it can walk and is off the spot it fell on.
/// A slave missing a leg is carried home into its cage when the trip ends, any other put down there. A slave sold, lent or handed in on the
/// guard's shoulder is let go of by the deal (<see cref="SlaveCarry.Free"/>). Not saved: after a load the overseer and the guards look again.
/// </summary>
public sealed class GuardCarry
{
    #region Rules

    /// <summary>
    /// Whether a guard takes a downed slave: the overseer can't carry, or it already fetches or carries another slave.
    /// </summary>
    public static bool Takes(bool overseerCarries, CharacterId? overseerCarry, CharacterId slave) =>
        !overseerCarries || overseerCarry is { } other && other != slave;

    #endregion

    #region World

    /// <summary>
    /// One guard's carry: the slave, the desk of its caravan, when it set out and where it had the slave on its shoulder.
    /// </summary>
    sealed class Lift(CharacterId slave, string site, double since)
    {
        /// <summary>
        /// The slave.
        /// </summary>
        public CharacterId Slave { get; } = slave;

        /// <summary>
        /// The desk of the slave's caravan.
        /// </summary>
        public string Site { get; } = site;

        /// <summary>
        /// The game hour the guard set out to pick the slave up.
        /// </summary>
        public double Since { get; } = since;

        /// <summary>
        /// Where the guard stood when it had the slave on its shoulder; null before.
        /// </summary>
        public Vector3? LiftedAt { get; set; }

        /// <summary>
        /// The game hour the guard last set out, or moved the slave beside itself.
        /// </summary>
        public double Tried { get; set; } = since;

        /// <summary>
        /// Whether the guard moved the slave beside itself, as the overseer does with one it can't reach.
        /// </summary>
        public bool Moved { get; set; }
    }

    /// <summary>
    /// Each guard's carry.
    /// </summary>
    readonly Dictionary<CharacterId, Lift> _lifts = [];

    /// <summary>
    /// Why each downed slave was last left to nobody, so the log says it once.
    /// </summary>
    readonly Dictionary<CharacterId, string> _unmet = [];

    /// <summary>
    /// Where the carries are written (the game's log, lines <c>guard carry: ...</c>), or null.
    /// </summary>
    public Action<string>? Log { get; init; }

    /// <summary>
    /// Whether a guard carries, or goes to carry, the slave.
    /// </summary>
    public bool Takes(CharacterId slave) => _lifts.Values.Any(l => l.Slave == slave);

    /// <summary>
    /// The slave each guard carries or goes to carry.
    /// </summary>
    public IEnumerable<(CharacterId Guard, CharacterId Slave)> Carries => _lifts.Select(l => (l.Key, l.Value.Slave));

    /// <summary>
    /// Steps each guard's carry, then gives each caravan's downed slaves the overseer can't take to its free guards. Serial phases, after the
    /// trips (<see cref="Missions.Out"/>).
    /// </summary>
    public void Step(World world, OverseerBoard board, IReadOnlyList<TripOut> trips, Func<TripOut, IEnumerable<CharacterId>> guards)
    {
        foreach (var (guard, lift) in _lifts.ToList())
        {
            if (Carry(world, board, trips.FirstOrDefault(t => t.Site == lift.Site), guard, lift)) continue;

            _lifts.Remove(guard);
            Note(world, guard, $"is done with {world.Characters.NameOf(lift.Slave)}");
        }

        foreach (var trip in trips) Give(world, trip, guards(trip).Distinct().ToList());
    }

    /// <summary>
    /// Writes a carry's line to the log.
    /// </summary>
    void Note(World world, CharacterId guard, string what) => Log?.Invoke($"guard carry: {world.Characters.NameOf(guard)} {what}");

    /// <summary>
    /// Writes once why nobody picks up a downed slave.
    /// </summary>
    void Unmet(World world, CharacterId slave, string why)
    {
        if (_unmet.TryGetValue(slave, out var was) && was == why) return;

        _unmet[slave] = why;
        Log?.Invoke($"guard carry: nobody picks up {world.Characters.NameOf(slave)}: {why}");
    }

    /// <summary>
    /// Steps a guard's carry: false once it is over.
    /// </summary>
    bool Carry(World world, OverseerBoard board, TripOut? trip, CharacterId guard, Lift lift)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(guard, out int g) || !table.Next[g].Alive) return false;
        if (!table.TryResolveNext(lift.Slave, out int slave) || !table.Next[slave].Alive || SlaveCarry.Runs(world, slave)) return Drop(world, g);

        if (trip is null || !trip.Slaves.Contains(lift.Slave)) return Home(world, board, lift, guard, g, slave);
        if (SlaveCarry.Holds(world, g, lift.Slave)) return Carried(world, g, slave, lift);
        if (lift.LiftedAt is not null) return false;

        return Fetch(world, guard, g, slave, lift);
    }

    /// <summary>
    /// Keeps the guard at the pick up as the overseer does (<see cref="SlaveCarry.StepFor"/>): gives the order again whenever the guard's own
    /// follow took it over, moves the slave beside the guard once it has tried for <see cref="SlaveCarry.FetchHours"/>, and gives up after as long
    /// again, or when the slave is too far to move. False: the carry is over.
    /// </summary>
    bool Fetch(World world, CharacterId guard, int g, int slave, Lift lift)
    {
        if (SlaveCarry.Lifting(world, g)) return true;

        var next = world.Characters.Next;
        float distance = Vector3.Distance(next[g].Position, next[slave].Position);
        var step = SlaveCarry.StepFor(world.GameHours - lift.Tried, distance, lift.Moved);
        if (step == CarryStep.Lift)
        {
            var order = SlaveCarry.LiftOrder(world, guard, lift.Slave);
            if (order.CanRun) return true;

            Note(world, guard, $"can't pick up {world.Characters.NameOf(lift.Slave)} ({SlaveCarry.Why(order)})");
            step = SlaveCarry.StepFor(double.PositiveInfinity, distance, lift.Moved);
        }

        if (step != CarryStep.Move) return false;

        SlaveCarry.Move(world, g, slave);
        (lift.Tried, lift.Moved) = (world.GameHours, true);
        Note(world, guard, $"moves {world.Characters.NameOf(lift.Slave)} beside itself");
        return true;
    }

    /// <summary>
    /// Carries the slave on, and puts it down once it can walk and is off the spot it was lifted from: false then.
    /// </summary>
    static bool Carried(World world, int guard, int slave, Lift lift)
    {
        var here = world.Characters.Next[guard].Position;
        lift.LiftedAt ??= here;
        if (!SlaveCarry.PutsDown(!SlaveCarry.Downed(world, slave), Vector3.Distance(here, lift.LiftedAt.Value))) return true;

        SlaveCarry.PutDown(world, guard, slave);
        return false;
    }

    /// <summary>
    /// Ends a carry whose trip is over, or whose slave is no longer out with it (lent, sold, handed in): a slave missing a leg goes into its cage,
    /// any other is put down. False: the carry is over.
    /// </summary>
    static bool Home(World world, OverseerBoard board, Lift lift, CharacterId guard, int g, int slave)
    {
        if (!SlaveCarry.Holds(world, g, lift.Slave)) return false;
        if (board.Desks.TryGetValue(lift.Site, out var desk) && SlaveCarry.Cage(world, desk, guard, lift.Slave)) return false;

        SlaveCarry.PutDown(world, g, slave);
        return false;
    }

    /// <summary>
    /// Puts down what the guard carries, if anything: false.
    /// </summary>
    static bool Drop(World world, int guard)
    {
        if (world.Characters.Cold(guard)?.Carrying is { IsNone: false } held && world.Characters.TryResolveNext(held, out int slave))
            SlaveCarry.PutDown(world, guard, slave);

        return false;
    }

    /// <summary>
    /// Sends the trip's free guards, nearest first, to pick up its downed slaves that nobody carries and the overseer leaves to them.
    /// </summary>
    void Give(World world, TripOut trip, List<CharacterId> guards)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(trip.Overseer, out int lead)) return;

        bool overseerCarries = SlaveCarry.CanCarry(world, lead);
        foreach (var down in trip.Slaves)
        {
            if (!table.TryResolveNext(down, out int slot) || !table.Next[slot].Alive || table.Cold(slot)?.CarriedBy.IsNone != true) continue;
            if (!SlaveCarry.Downed(world, slot) || SlaveCarry.Runs(world, slot) || Takes(down)) continue;
            if (!Takes(overseerCarries, trip.Trip.Carry?.Slave, down)) continue;

            if (Nearest(world, guards, table.Next[slot].Position) is not { } guard)
            {
                Unmet(world, down, guards.Count == 0 ? "the caravan has no guards" : $"none of its {guards.Count} guards can carry now");
                return;
            }

            var order = SlaveCarry.LiftOrder(world, guard, down);
            if (!order.CanRun)
            {
                Unmet(world, down, $"the pick up order to {table.NameOf(guard)} can't run ({SlaveCarry.Why(order)})");
                continue;
            }

            _lifts[guard] = new Lift(down, trip.Site, world.GameHours);
            _unmet.Remove(down);
            guards.Remove(guard);
            Note(world, guard, $"goes to pick up {table.NameOf(down)}");
        }
    }

    /// <summary>
    /// The guard nearest <paramref name="to"/> who carries nothing, goes to carry nothing and can carry now; null with none.
    /// </summary>
    CharacterId? Nearest(World world, List<CharacterId> guards, Vector3 to)
    {
        var table = world.Characters;
        CharacterId? nearest = null;
        float best = float.MaxValue;
        foreach (var guard in guards)
        {
            if (_lifts.ContainsKey(guard) || !table.TryResolveNext(guard, out int g) || !table.Next[g].Alive || !SlaveCarry.CanCarry(world, g)) continue;

            float distance = Vector3.Distance(table.Next[g].Position, to);
            if (distance < best) (nearest, best) = (guard, distance);
        }

        return nearest;
    }

    #endregion
}
