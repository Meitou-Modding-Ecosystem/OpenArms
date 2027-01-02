using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Carrying;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Movement;

namespace OpenArms.Overseeing;

/// <summary>
/// One slave an overseer on a mission fetches or carries: when it set out for it, whether the slave was moved beside it, and where it was lifted.
/// </summary>
/// <param name="Slave">The slave.</param>
/// <param name="Since">The game hour the overseer set out to pick it up, or moved it beside itself.</param>
public sealed record Carry(CharacterId Slave, double Since)
{
    /// <summary>
    /// The slave was moved beside the overseer, which could come no nearer.
    /// </summary>
    public bool Moved { get; init; }

    /// <summary>
    /// Where the overseer stood when it had the slave on its shoulder; null before.
    /// </summary>
    public Vector3? LiftedAt { get; set; }

    /// <summary>
    /// The bandaging before the lift is over: done, or none was needed or possible.
    /// </summary>
    public bool Bandaged { get; init; }

    /// <summary>
    /// The game hour the overseer began bandaging the slave, null while it hasn't.
    /// </summary>
    public double? Treating { get; init; }
}

/// <summary>
/// The bandaging before a lift (<see cref="SlaveCarry.BandageFor"/>).
/// </summary>
public enum BandageStep : byte
{
    /// <summary>
    /// Already over: lift.
    /// </summary>
    Lift,

    /// <summary>
    /// Give the first aid order.
    /// </summary>
    Start,

    /// <summary>
    /// The overseer is bandaging: wait.
    /// </summary>
    Wait,

    /// <summary>
    /// Bandaging is over, or none is needed: mark it so and lift.
    /// </summary>
    Done,
}

/// <summary>
/// What an overseer does with a carry this step.
/// </summary>
public enum CarryStep : byte
{
    /// <summary>
    /// Walks to the slave and picks it up.
    /// </summary>
    Lift,

    /// <summary>
    /// Moves the slave beside itself: it could come no nearer.
    /// </summary>
    Move,

    /// <summary>
    /// Leaves the slave behind: it is out of reach and too far to move.
    /// </summary>
    Leave,

    /// <summary>
    /// Ends the carry: the slave was moved beside it and can follow from there.
    /// </summary>
    End,
}

/// <summary>
/// An overseer carries a slave that cannot keep up (docs/open-arms.md "Carrying a slave"): one crawling or knocked out, or one stuck where nobody
/// can walk. It walks to the slave and picks it up; when it comes no nearer it moves the slave beside itself, a short way only. It carries the
/// slave on with the caravan and puts it down once the slave can walk and the spot it stood on is behind them. A slave running away is not carried.
/// </summary>
public static class SlaveCarry
{
    #region Rules

    /// <summary>
    /// How long an overseer tries to reach and pick up a slave before it moves the slave beside itself, and after that before it gives up the
    /// lift, in game hours: six minutes.
    /// </summary>
    public const double FetchHours = 0.1;

    /// <summary>
    /// The farthest an overseer moves a slave it could not reach: 20 m. One farther is left behind.
    /// </summary>
    public const float MoveReach = 200;

    /// <summary>
    /// How far the overseer carries a slave from where it lifted it before putting it down: 5 m, off the spot the slave could not leave.
    /// </summary>
    public const float PutDownDistance = 50;

    /// <summary>
    /// How far from the overseer a moved slave is set down: half a metre, towards where it stood.
    /// </summary>
    public const float MoveGap = 5;

    /// <summary>
    /// The game's slave state of one running away.
    /// </summary>
    const byte Escaping = 2;

    /// <summary>
    /// Whether a slave cannot walk with the caravan and is carried at once: knocked out or crawling.
    /// </summary>
    public static bool Downed(MedicalState medical) => medical.Incapacitated || medical.Crawling;

    /// <summary>
    /// What an overseer does with a carry it has not lifted yet, <paramref name="hours"/> after it set out (or moved the slave), the slave
    /// <paramref name="distance"/> from it.
    /// </summary>
    public static CarryStep StepFor(double hours, float distance, bool moved) => hours <= FetchHours ? CarryStep.Lift
        : moved ? CarryStep.End
        : distance <= MoveReach ? CarryStep.Move
        : CarryStep.Leave;

    /// <summary>
    /// Whether the overseer puts a carried slave down: it can walk again and is <see cref="PutDownDistance"/> from where it was lifted.
    /// </summary>
    public static bool PutsDown(bool canWalk, float carried) => canWalk && carried >= PutDownDistance;

    /// <summary>
    /// How long the overseer may spend bandaging a slave who can't walk before it lifts it anyway, in game hours.
    /// </summary>
    public const double BandageHours = 0.5;

    /// <summary>
    /// What the overseer does before lifting a slave: bandage one who can't walk and needs it, until it is done or
    /// <see cref="BandageHours"/> pass.
    /// </summary>
    public static BandageStep BandageFor(bool bandaged, double? treatingSince, double now, bool crippled, bool needsAid, bool treats)
    {
        if (bandaged) return BandageStep.Lift;
        if (treatingSince is { } since) return treats && needsAid && now - since < BandageHours ? BandageStep.Wait : BandageStep.Done;

        return crippled && needsAid ? BandageStep.Start : BandageStep.Done;
    }

    #endregion

    #region World

    /// <summary>
    /// Whether the character in <paramref name="slot"/> is a slave running away.
    /// </summary>
    public static bool Runs(World world, int slot) => world.Characters.Cold(slot)?.SlaveState == Escaping;

    /// <summary>
    /// Whether the slave in <paramref name="slot"/> is knocked out or crawling.
    /// </summary>
    public static bool Downed(World world, int slot) => world.Characters.Cold(slot)?.Medical is { } medical && Downed(medical);

    /// <summary>
    /// Whether the overseer can carry someone now: awake, its left arm good, its hands free.
    /// </summary>
    public static bool CanCarry(World world, int slot) =>
        world.Characters.Cold(slot) is { } cold && CarrySystem.CanCarry(world, cold, TaskType.LiftPersonPlayerOrder, ordered: true);

    /// <summary>
    /// Whether the overseer has the slave on its shoulder.
    /// </summary>
    public static bool Holds(World world, int overseer, CharacterId slave) => world.Characters.Cold(overseer)?.Carrying == slave;

    /// <summary>
    /// Whether the overseer is picking someone up now.
    /// </summary>
    public static bool Lifting(World world, int overseer) => world.Characters.Next[overseer].Task == (byte)CharacterTask.PickUp;

    /// <summary>
    /// Orders the overseer to walk to the slave and pick it up, as the player's Pick Up does; false when the order cannot run.
    /// </summary>
    public static bool Lift(World world, CharacterId overseer, CharacterId slave) => LiftOrder(world, overseer, slave).CanRun;

    /// <summary>
    /// <see cref="Lift"/>'s order and the game's answer to it, for the log.
    /// </summary>
    public static OrderCheck LiftOrder(World world, CharacterId carrier, CharacterId slave) =>
        world.GiveOrder(carrier, TaskType.LiftPersonPlayerOrder, slave);

    /// <summary>
    /// Why an order can't run, as the log says it: its verdict and the game's reason.
    /// </summary>
    public static string Why(OrderCheck check) => check.Why is { Length: > 0 } why ? $"{check.Verdict}: {why}" : check.Verdict.ToString();

    /// <summary>
    /// Sets the slave down beside the overseer, <see cref="MoveGap"/> towards where it stood where the ground there is walkable, else at the
    /// overseer's feet.
    /// </summary>
    public static void Move(World world, int overseer, int slave)
    {
        var next = world.Characters.Next;
        var from = next[overseer].Position;
        var towards = next[slave].Position - from;
        towards.Y = 0;
        var at = towards.LengthSquared() > 0 ? from + Vector3.Normalize(towards) * MoveGap : from;
        if (!world.Walkability.IsWalkable(at.X, at.Z, from.Y)) at = from;

        TaskStart.Stand(world.Characters, slave);
        next[slave].Position = new Vector3(at.X, world.Walkability.GroundHeight(at.X, at.Z, from.Y), at.Z);
        next[slave].Velocity = Vector3.Zero;
    }

    /// <summary>
    /// Lets the one carrying <paramref name="slave"/> let go of it where it stands, at once (MeitouClient <c>CarrySystem.LetGo</c>): a body on a
    /// shoulder can't be caged or handed over, and the game's put-down takes a while. False when nobody carries it.
    /// </summary>
    public static bool Free(World world, CharacterCold slave)
    {
        if (slave.CarriedBy.IsNone || !world.Characters.TryResolveNext(slave.CarriedBy, out int carrier)) return false;

        return world.SystemOf<CarrySystem>()?.LetGo(world, carrier) == true;
    }

    /// <summary>
    /// Has <paramref name="carrier"/> put the slave it carries home into the slave's own cage at the desk (<see cref="HomeCageOf"/>), as the
    /// player's Put in cage does: false when there is none or the order can't run.
    /// </summary>
    public static bool Cage(World world, Desk desk, CharacterId carrier, CharacterId slave) =>
        HomeCageOf(world, desk, slave) is { } cage && world.GiveOrder(carrier, TaskType.PutInCage, site: cage).CanRun;

    /// <summary>
    /// The cage a slave carried home goes into: its own pen's at the desk when it is missing a leg; null when it has all its legs (it is put
    /// down) or has no pen at the desk.
    /// </summary>
    public static string? HomeCageOf(World world, Desk desk, CharacterId slave)
    {
        if (!Cripples.Legless(world, slave) || !world.Characters.TryResolveNext(slave, out int slot)) return null;

        return world.Characters.Cold(slot) is { } cold ? desk.Pens.FirstOrDefault(p => p.Slave == cold.LastingId.Value)?.Cage : null;
    }

    /// <summary>
    /// Puts the carried slave down: with the game's put-down when the overseer regards it as friendly, else let go of where it stands, since the
    /// game's put-down knocks out a body its carrier does not regard as friendly.
    /// </summary>
    public static void PutDown(World world, int overseer, int slave)
    {
        if (world.SystemOf<CarrySystem>() is not { } carry) return;

        bool friendly = world.SystemOf<DialogueSystem>() is { } talk && talk.RegardsFriendly(world, overseer, slave);
        if (!friendly || !carry.BeginPutDown(world, overseer, TaskSource.Job)) carry.LetGo(world, overseer);
    }

    #endregion
}
