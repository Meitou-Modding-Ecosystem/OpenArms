using System.Collections.Frozen;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;

namespace OpenArms.Captivity;

/// <summary>
/// A player character that is a slave out of any cell without ever having been caged (a slave start such as The Slaves, or a mod's) (docs/open-arms.md
/// "The start"). The game takes a slave with no master squad for escaped at its first look, and its owner's people beat it until it is caged, in
/// the original too. Here the owner's nearest squad becomes its master at once, an escape the game tagged before that is undone, its owner's people
/// start no fight with it, and a guard walks it to a free cell of the owner's and locks it in. The story then goes on from the cell.
/// </summary>
public sealed class SlaveStart
{
    #region State

    /// <summary>
    /// Game hours from its entry in the book in which a captive that was never caged counts as a start.
    /// </summary>
    public const double StartHours = 2;

    /// <summary>
    /// How far round the slave the cell it is walked to may be: 300 m.
    /// </summary>
    public const float CellReach = 3000;

    /// <summary>
    /// How near the cell the slave is locked in: 3 m.
    /// </summary>
    public const float AtCell = 30;

    /// <summary>
    /// The cell each start slave is walked to.
    /// </summary>
    readonly Dictionary<ulong, string> _cells = [];

    /// <summary>
    /// The start slaves whose escort has spoken.
    /// </summary>
    readonly HashSet<ulong> _spoken = [];

    /// <summary>
    /// The start slaves that struck one of their owner's people: they are on their own.
    /// </summary>
    readonly HashSet<ulong> _struck = [];

    /// <summary>
    /// The start slaves nobody may start a fight with after the last step, read by the engagement filter on any thread.
    /// </summary>
    volatile FrozenSet<CharacterId> _guarded = FrozenSet<CharacterId>.Empty;

    #endregion

    #region Steps

    /// <summary>
    /// Whether a captive in its book stage, its cell, whether it is in a cage or carried and the hours since its entry is a start slave.
    /// </summary>
    public static bool IsStart(Stage stage, string cell, bool caged, bool carried, double hours) =>
        stage == Stage.Captured && cell.Length == 0 && !caged && !carried && hours <= StartHours;

    /// <summary>
    /// One step of a captive: true while it is a start slave, which the rest of the story leaves alone until it is caged.
    /// </summary>
    public bool Step(CaptiveWorld cw, Held held, bool struck)
    {
        if (struck) _struck.Add(held.Id);
        var c = held.Who.Cold;
        if (_struck.Contains(held.Id) || !IsStart(held.Captive.Stage, held.Captive.Cage, cw.CageOf(c) is not null, !c.CarriedBy.IsNone,
                cw.Now - held.Captive.Since))
        {
            Forget(held.Id);
            return false;
        }

        Keep(cw, held);
        if (!CaptiveWorld.Down(c)) ToCell(cw, held);
        return true;
    }

    /// <summary>
    /// Publishes the start slaves for the engagement filter.
    /// </summary>
    public void Publish(IEnumerable<CharacterId> guarded) => _guarded = guarded.ToFrozenSet();

    /// <summary>
    /// Whether a fight may start: not with a start slave, unless the player ordered it.
    /// </summary>
    public bool Allows(in EngageAsk ask) => Allows(_guarded, ask);

    /// <summary>
    /// Whether a fight may start, with <paramref name="guarded"/> the start slaves.
    /// </summary>
    public static bool Allows(IReadOnlySet<CharacterId> guarded, in EngageAsk ask) => ask.Picked || !guarded.Contains(ask.Target);

    /// <summary>
    /// A captive out of the book or past its start.
    /// </summary>
    public void Forget(ulong id)
    {
        _cells.Remove(id);
        _spoken.Remove(id);
    }

    /// <summary>
    /// Keeps the slave its owner's: the owner's nearest squad becomes its master, and an escape the game tagged is undone.
    /// </summary>
    static void Keep(CaptiveWorld cw, Held held)
    {
        var c = held.Who.Cold;
        if (Squad(cw, held) is not { } squad || c.SlaveState == CaptiveWorld.SlaveState && c.SlaveMaster == squad) return;

        FixtureRegistry.Enslave(cw.World, c, held.Owner, squad);
        c.RecentlyWanted = 0;
    }

    /// <summary>
    /// The squad of the owner's person nearest the slave whose leader is alive, or null.
    /// </summary>
    static int? Squad(CaptiveWorld cw, Held held)
    {
        var near = cw.Guards(held.Owner, held.Who.At, float.MaxValue)
            .Where(g => g.Cold.SquadId >= 0 && cw.Resolve(cw.LeaderOf(g.Cold.SquadId)) is not null)
            .OrderBy(g => Vector3.DistanceSquared(g.At, held.Who.At));
        return near.Any() ? near.First().Cold.SquadId : null;
    }

    /// <summary>
    /// Walks the slave to a free cell of the owner's with the nearest guard, and locks it in there.
    /// </summary>
    void ToCell(CaptiveWorld cw, Held held)
    {
        if (Cell(cw, held) is not { } cell) return;

        if (Vector3.Distance(held.Who.At, cell.Position) <= AtCell)
        {
            cw.Cage(held.Who.Id, cell);
            return;
        }

        if (!CaptivityCrew.Walking(held.Who)) cw.Walk(held.Who.Id, cell.Position);
        if (CaptiveWorld.Nearest(cw.Guards(held.Owner, held.Who.At), held.Who.At) is not { } guard) return;

        if (!CaptivityCrew.Walking(guard)) cw.Walk(guard.Id, cell.Position + CaptivityCrew.Ring(0, 30));
        if (_spoken.Add(held.Id)) cw.Bark(guard.Id, CaptiveWorld.Pick(CaptivityLines.ToTheCell, held.Id));
    }

    /// <summary>
    /// The cell the slave is walked to: the one chosen while it is free for it, else the owner's nearest free one.
    /// </summary>
    Fixture? Cell(CaptiveWorld cw, Held held)
    {
        if (_cells.TryGetValue(held.Id, out var id) && cw.World.Fixtures.Find(id) is { } chosen
                && FixtureRegistry.IsFreeFor(cw.World.Characters, chosen, held.Who.Id))
            return chosen;

        if (cw.FreeCage(held.Who.At, CellReach, held.Who.Id, held.Owner) is not { } cell) return null;

        _cells[held.Id] = cell.Id;
        return cell;
    }

    #endregion
}
