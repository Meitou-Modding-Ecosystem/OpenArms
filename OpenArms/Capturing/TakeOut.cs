using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Carrying;
using Meitou.Simulation.Locks;

namespace OpenArms.Capturing;

/// <summary>
/// The player takes a prisoner out of one of their cages or poles, awake or not (docs/open-arms.md "Capturing"): <paramref name="Characters"/> are
/// the selection, <paramref name="Prisoner"/> the prisoner right-clicked, else <paramref name="Site"/> the cage, pole or its building.
/// </summary>
public sealed record TakeOutCommand(IReadOnlyList<CharacterId> Characters, CharacterId Prisoner, string? Site) : SimCommand, IPausedCommand;

/// <summary>
/// Take Out (docs/open-arms.md "Capturing"): the nearest selected character that can carry walks to the cage, unlocks it there and lifts the
/// prisoner out with the game's lift order, so it can be put in another cage. The game lifts an awake prisoner out of a cage that is not locked,
/// and caging locks the cage, so the cage stays locked until the carrier is at it.
/// </summary>
public sealed class TakeOut
{
    #region State

    /// <summary>
    /// The row's caption.
    /// </summary>
    public const string Name = "Take Out";

    /// <summary>
    /// How near the cage the carrier unlocks it: 4 m, the cage's use range and the lock reach.
    /// </summary>
    public const float AtCage = 40;

    /// <summary>
    /// Game hours a carrier may take to reach the cage before the take out is dropped.
    /// </summary>
    public const double GiveUpHours = 1;

    /// <summary>
    /// Game hours the walk may take to begin.
    /// </summary>
    public const double StartHours = 0.05;

    /// <summary>
    /// Each carrier's prisoner, its cage and the game hour it was sent. Not saved.
    /// </summary>
    readonly Dictionary<CharacterId, (CharacterId Prisoner, string Cage, double Sent)> _going = [];

    #endregion

    #region Giving

    /// <summary>
    /// Sends the nearest selected character that can carry to the prisoner's cage; nothing when the prisoner is in no cage of the player's.
    /// </summary>
    public void Give(World world, TakeOutCommand command)
    {
        if (Cage(world, command) is not { } cage || cage.Occupant.IsNone) return;
        if (Carrier(world, command.Characters, cage.Position) is not { } carrier) return;

        _going[carrier] = (cage.Occupant, cage.Id, world.GameHours);
        world.GiveOrder(carrier, TaskType.MoveCusOrdered, point: cage.Position);
    }

    /// <summary>
    /// The player's cage or pole the command names: the prisoner's, else the one of id <see cref="TakeOutCommand.Site"/> or in that building.
    /// </summary>
    public static Fixture? Cage(World world, TakeOutCommand command)
    {
        var cage = command.Prisoner.IsNone ? BySite(world, command.Site) : ByPrisoner(world, command.Prisoner);
        return cage is { Kind: FixtureKind.Cage } && Played.Faction(world, cage.Owner) && (Seat(world, command) is not { } f || f == cage.Owner) ? cage : null;
    }

    /// <summary>
    /// The faction of the seat that sent the command, or null for one sent on this machine with no seat to go by.
    /// </summary>
    static int? Seat(World world, SimCommand command) => world.Players.SeatOf(command) is { Faction.Index: >= 0 and var f } ? f : null;

    /// <summary>
    /// The cage a prisoner sits in.
    /// </summary>
    static Fixture? ByPrisoner(World world, CharacterId prisoner) =>
        world.Characters.TryResolveNext(prisoner, out int slot) && world.Characters.Cold(slot) is { IsImprisoned: true, InWhat: { } id }
            ? world.Fixtures.Find(id)
            : null;

    /// <summary>
    /// The occupied cage of id <paramref name="site"/>, or in the building of that id.
    /// </summary>
    static Fixture? BySite(World world, string? site)
    {
        if (site is null) return null;
        if (world.Fixtures.Find(site) is { Kind: FixtureKind.Cage } cage) return cage;

        return world.Fixtures.All.FirstOrDefault(f => f.Kind == FixtureKind.Cage && f.Building == site && !f.Occupant.IsNone);
    }

    /// <summary>
    /// The selected player character nearest the cage that can carry now; with <paramref name="later"/> also one carrying somebody, for its next turn.
    /// </summary>
    public static CharacterId? Carrier(World world, IEnumerable<CharacterId> selected, Vector3 at, bool later = false)
    {
        var table = world.Characters;
        CharacterId? best = null;
        float bestD = float.MaxValue;
        foreach (var id in selected)
        {
            if (!table.TryResolveNext(id, out int slot) || table.Cold(slot) is not { IsPlayer: true, Animal: null } c) continue;
            if (!CarrySystem.CanCarry(world, c, ordered: true) && !(later && !c.Carrying.IsNone)) continue;

            float d = Vector3.DistanceSquared(table.Next[slot].Position, at);
            if (d < bestD) (best, bestD) = (id, d);
        }

        return best;
    }

    #endregion

    #region Steps

    /// <summary>
    /// Each carrier at its cage unlocks it and lifts the prisoner; one that stopped walking there, or took too long, is dropped.
    /// </summary>
    public void Step(World world)
    {
        foreach (var (carrier, going) in _going.ToList())
        {
            var state = StateOf(world, carrier, going);
            if (state == Going.Walking) continue;

            _going.Remove(carrier);
            if (state == Going.There) Lift(world, carrier, going.Prisoner, world.Fixtures.Find(going.Cage)!);
        }
    }

    /// <summary>
    /// How a carrier's take out stands.
    /// </summary>
    public enum Going
    {
        /// <summary>
        /// On its way.
        /// </summary>
        Walking,

        /// <summary>
        /// At the cage, with the prisoner still in it.
        /// </summary>
        There,

        /// <summary>
        /// Given up: the carrier, the prisoner or the cage is gone, the carrier was given something else to do, or it took too long.
        /// </summary>
        Dropped,
    }

    /// <summary>
    /// Where a carrier's take out stands now.
    /// </summary>
    static Going StateOf(World world, CharacterId carrier, (CharacterId Prisoner, string Cage, double Sent) going)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(carrier, out int slot) || table.Cold(slot) is not { } c) return Going.Dropped;
        if (world.Fixtures.Find(going.Cage) is not { } cage || cage.Occupant != going.Prisoner) return Going.Dropped;

        bool there = Vector3.Distance(table.Next[slot].Position, cage.Position) <= AtCage;
        bool walking = c.Running?.Row == TaskType.MoveCusOrdered;
        return Of(there, walking, world.GameHours - going.Sent);
    }

    /// <summary>
    /// Where a take out stands: there once at the cage; walking while the walk runs (or has <see cref="StartHours"/> to begin), within
    /// <see cref="GiveUpHours"/>; else dropped.
    /// </summary>
    public static Going Of(bool there, bool walking, double hours) =>
        there ? Going.There
        : (walking || hours < StartHours) && hours <= GiveUpHours ? Going.Walking
        : Going.Dropped;

    /// <summary>
    /// Unlocks the cage and gives the carrier the game's lift order; the cage is locked again when the order cannot run.
    /// </summary>
    static void Lift(World world, CharacterId carrier, CharacterId prisoner, Fixture cage)
    {
        bool locked = cage.Lock is { Locked: true };
        if (locked) world.Fixtures.SetLocked(cage, false);
        if (world.GiveOrder(carrier, TaskType.LiftPersonPlayerOrder, prisoner).CanRun) return;

        if (locked) world.Fixtures.SetLocked(cage, true);
    }

    #endregion
}
