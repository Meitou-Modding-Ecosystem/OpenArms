using System.Numerics;
using Meitou.Data;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;

namespace OpenArms.Overseeing;

/// <summary>
/// One let-out slave's duty now: work at its pen's workplace during the work hours, else go back into its cage.
/// </summary>
/// <param name="Pen">Its pen.</param>
/// <param name="CageAt">Where its cage stands.</param>
/// <param name="DeskAt">Where its desk stands (it waits there with no workplace).</param>
/// <param name="Workplace">The workplace to work at, or null for none.</param>
/// <param name="Working">Whether it is work time.</param>
/// <param name="Leader">The overseer it follows with the caravan, or none.</param>
/// <param name="Node">The site it works with the caravan while its overseer does, or null.</param>
public sealed record Duty(Pen Pen, Vector3 CageAt, Vector3 DeskAt, string? Workplace, bool Working, CharacterId? Leader = null,
    string? Node = null)
{
    /// <summary>
    /// What its act-out does: works with the caravan, follows its leader, works, or goes back; a change restarts it.
    /// </summary>
    public (bool Working, CharacterId? Leader, string? Node) Mode => (Working, Leader, Node);

    /// <summary>
    /// The site it works now, if any: the caravan's while it is out, else its workplace in the work hours.
    /// </summary>
    public string? WorkSite => Leader is not null ? Node : Working ? Workplace : null;
}

/// <summary>
/// The slave duty goal (docs/open-arms.md "Overseer desk"): a slave a desk let out works its workplace through the work hours, then walks back into
/// its cage, where the overseer locks it in; one out with the caravan follows the overseer in formation. Its desire is the duty's alone: 0 for
/// everyone else.
/// </summary>
/// <param name="data">The merged game data.</param>
public sealed class SlaveDuty(GameDatabase data) : IModGoal
{
    #region State

    /// <summary>
    /// The goal's desire while on duty: high in the urgent tier, so it goes before the slave's own routines.
    /// </summary>
    public const float Want = 0.9f;

    /// <summary>
    /// How near the cage a slave must be to step in: 5 m.
    /// </summary>
    public const float Reach = 50;

    /// <summary>
    /// The goal's type, also its act-out's row.
    /// </summary>
    public static readonly TaskType Row = (TaskType)DeskRecords.DutyType;

    /// <summary>
    /// The slaves on duty and theirs, replaced whole each step (read by the parallel desire).
    /// </summary>
    volatile Dictionary<CharacterId, Duty> _duties = [];

    /// <summary>
    /// Each slave's mode when its act-out started, to restart it when the hours turn or it joins or leaves the caravan.
    /// </summary>
    readonly Dictionary<CharacterId, (bool Working, CharacterId? Leader, string? Node)> _started = [];

    /// <summary>
    /// The slaves on duty now.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, Duty> Duties => _duties;

    #endregion

    #region Goal

    float IModGoal.Desire(in ModGoalAsk ask) => _duties.ContainsKey(ask.Id) ? Want : 0;

    bool IModGoal.Start(World world, in ModGoalStart ask)
    {
        if (!_duties.TryGetValue(ask.Id, out var duty)) return false;

        _started[ask.Id] = duty.Mode;
        return Act(world, ask.Slot, duty) == StartResult.Started;
    }

    void IModGoal.End(World world, int slot, CharacterId id, TaskType type, ModGoalEnd why) => _started.Remove(id);

    /// <summary>
    /// Starts the duty's act-out: follow the overseer in formation, operate the workplace, wait by the desk without one, or walk to the cage.
    /// </summary>
    static StartResult Act(World world, int slot, Duty duty)
    {
        if (duty.Leader is not null && duty.Node is not null)
            return TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Operate, Row, TaskSource.Goal) { Site = duty.Node });
        if (duty.Leader is { } leader)
            return TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Follow, Row, TaskSource.Goal) { Target = leader });
        if (!duty.Working) return TaskStart.Walk(world, slot, duty.CageAt, SpeedMode.Walk, Row, TaskSource.Goal);
        if (duty.Workplace is null) return TaskStart.Walk(world, slot, duty.DeskAt, SpeedMode.Walk, Row, TaskSource.Goal);

        return TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Operate, Row, TaskSource.Goal) { Site = duty.Workplace });
    }

    #endregion

    #region Stepping

    /// <summary>
    /// Takes the duties of the let-out slaves from the pens (<paramref name="leaders"/>: each desk's overseer while its caravan is out), steps each
    /// slave in when it reaches its cage, restarts a duty whose mode changed, and answers the slaves working a workplace now.
    /// </summary>
    public List<CharacterId> Step(World world, IReadOnlyList<PenSight> pens, IReadOnlyDictionary<string, CharacterId> leaders,
        IReadOnlyDictionary<string, string> nodes)
    {
        _duties = DutiesOf(world, pens, leaders, nodes);
        foreach (var who in _started.Keys.Where(w => !_duties.ContainsKey(w)).ToList()) _started.Remove(who);

        var working = new List<CharacterId>();
        foreach (var (who, duty) in _duties)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || !ModGoals.Holds(world, slot, Row)) continue;

            if (_started.TryGetValue(who, out var started) && started != duty.Mode) ModGoals.Done(world, slot, Row);
            else if (Operating(world, slot, duty)) working.Add(who);
            else if (duty.Leader is null && !duty.Working) StepIn(world, slot, who, duty);
        }

        return working;
    }

    /// <summary>
    /// The duty of each pen's let-out slave: one away with the caravan follows its desk's overseer, one on loan its borrower.
    /// </summary>
    Dictionary<CharacterId, Duty> DutiesOf(World world, IReadOnlyList<PenSight> pens, IReadOnlyDictionary<string, CharacterId> leaders,
        IReadOnlyDictionary<string, string> nodes)
    {
        var duties = new Dictionary<CharacterId, Duty>();
        foreach (var pen in pens)
        {
            if (pen.Out.IsNone || world.Buildings.Find(pen.Desk.Site) is not { } desk) continue;

            string? work = pen.Pen.Work.FirstOrDefault(w => w is not null && Workplaces.Is(world, data, w));
            CharacterId? leader = pen.Pen.OnLoan ? Loans.BorrowerOf(world, pen.Pen)
                : pen.Pen.Away && leaders.TryGetValue(pen.Desk.Site, out var overseer) ? overseer : null;
            string? node = pen.Pen.OnLoan ? null : nodes.GetValueOrDefault(pen.Desk.Site);
            duties[pen.Out] = new Duty(pen.Pen, pen.At, desk.Position, work, pen.Working, leader, node);
        }

        return duties;
    }

    /// <summary>
    /// A slave back at its cage steps in; the cage is left open for the overseer to lock.
    /// </summary>
    static void StepIn(World world, int slot, CharacterId who, Duty duty)
    {
        if (Vector3.Distance(world.Characters.Next[slot].Position, duty.CageAt) > Reach) return;
        if (world.Fixtures.Find(duty.Pen.Cage) is not { } cage || !FreeFor(world, cage, who)) return;
        if (!world.Fixtures.Imprison(world, who, cage)) return;

        world.Fixtures.SetLocked(cage, false);
    }

    /// <summary>
    /// Whether the cage is free for the slave.
    /// </summary>
    static bool FreeFor(World world, Meitou.Simulation.Locks.Fixture cage, CharacterId who) =>
        Meitou.Simulation.Locks.FixtureRegistry.IsFreeFor(world.Characters, cage, who);

    /// <summary>
    /// Whether the slave works its duty's site now.
    /// </summary>
    static bool Operating(World world, int slot, Duty duty) => duty.WorkSite is { } work
        && world.Characters.Cold(slot) is { Operating: true, Running.Row: var row, OperateSite: { } site } && row == Row && site == work;

    #endregion
}
