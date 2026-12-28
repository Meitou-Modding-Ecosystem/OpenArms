using System.Numerics;
using Meitou.Data;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// One let-out slave's duty now: work at its pen's workplace during the work hours, else go back into its cage.
/// </summary>
/// <param name="Pen">Its pen.</param>
/// <param name="CageAt">Where it walks to step into its cage: the cage's door side (<see cref="PenSight.Front(World, Meitou.Simulation.Locks.Fixture)"/>).</param>
/// <param name="DeskAt">Where its desk stands (it waits there with no workplace).</param>
/// <param name="Workplace">The workplace to work at, or null for none.</param>
/// <param name="Working">Whether it is work time.</param>
/// <param name="Leader">The overseer it follows with the caravan, or none.</param>
/// <param name="Node">The site it works with the caravan while its overseer does, or null.</param>
/// <param name="Far">Whether it fell so far behind its leader that it runs to catch up instead of following (<see cref="SlaveDuty.FallsBehind"/>).</param>
public sealed record Duty(Pen Pen, Vector3 CageAt, Vector3 DeskAt, string? Workplace, bool Working, CharacterId? Leader = null,
    string? Node = null, bool Far = false)
{
    /// <summary>
    /// What its act-out does: works with the caravan, catches up with or follows its leader, works which workplace, or goes back; a change
    /// restarts it.
    /// </summary>
    public (bool Working, CharacterId? Leader, string? Node, bool Far, string? Workplace) Mode => (Working, Leader, Node, Far, Workplace);

    /// <summary>
    /// The task its act-out runs with the caravan: operating the caravan's site, walking to catch up, or following; null away from the caravan.
    /// </summary>
    public CharacterTask? CaravanTask => Leader is null ? null : Node is not null ? CharacterTask.Operate : Far ? CharacterTask.GoTo : CharacterTask.Follow;

    /// <summary>
    /// The site it works now, if any: the caravan's while it is out, else its workplace in the work hours.
    /// </summary>
    public string? WorkSite => Leader is not null ? Node : Working ? Workplace : null;
}

/// <summary>
/// A workplace a slave may work now (<see cref="SlaveDuty.Choose"/>).
/// </summary>
/// <param name="Site">Its site id.</param>
/// <param name="HasWork">Whether it has work for the slave.</param>
/// <param name="Free">Whether it has a free place to work it.</param>
public sealed record WorkOption(string Site, bool HasWork, bool Free)
{
    /// <summary>
    /// Whether the slave can go to work it now: it has work and room.
    /// </summary>
    public bool Ready => HasWork && Free;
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
    readonly Dictionary<CharacterId, (bool Working, CharacterId? Leader, string? Node, bool Far, string? Workplace)> _started = [];

    /// <summary>
    /// How far behind its leader a caravan slave may fall before it stops following and runs to catch up: 12 m, short of the 15 m at which a
    /// leading overseer stops to wait (<see cref="Missions.WaitDistance"/>).
    /// </summary>
    public const float CatchUpDistance = 120;

    /// <summary>
    /// How near its leader a slave running to catch up must come before it follows again: 5 m.
    /// </summary>
    public const float RejoinDistance = 50;

    /// <summary>
    /// How often, in ticks, a slave running to catch up is sent again to where its leader stands now (3 game seconds), and how long a caravan
    /// slave's act-out may stand stopped before it is restarted.
    /// </summary>
    public const int RefreshTicks = 90;

    /// <summary>
    /// The caravan slaves running to catch up.
    /// </summary>
    readonly HashSet<CharacterId> _far = [];

    /// <summary>
    /// The tick each caravan slave's act-out was last restarted.
    /// </summary>
    readonly Dictionary<CharacterId, long> _kicked = [];

    /// <summary>
    /// The slaves on duty now.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, Duty> Duties => _duties;

    #endregion

    #region Goal

    float IModGoal.Desire(in ModGoalAsk ask) => _duties.ContainsKey(ask.Id) && !_tended.Contains(ask.Id) ? Want : 0;

    /// <summary>
    /// The characters medics are treating now, and their carriers.
    /// </summary>
    readonly Patients _patients = new();

    /// <summary>
    /// The slaves on duty a medic is treating now (docs/open-arms.md "First aid comes first"): their duty yields, so they stand still for it.
    /// </summary>
    volatile IReadOnlySet<CharacterId> _tended = new HashSet<CharacterId>();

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
        if (duty.Leader is { } leader && duty.Far && PositionOf(world, leader) is { } at)
            return TaskStart.Walk(world, slot, at, SpeedMode.Run, Row, TaskSource.Goal);
        if (duty.Leader is { } followed)
            return TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Follow, Row, TaskSource.Goal) { Target = followed });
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
        CountOperators(world);
        _duties = DutiesOf(world, pens, leaders, nodes);
        _tended = _duties.Keys.Where(who => _patients.Sought(world, who)).ToHashSet();
        foreach (var (who, duty) in _duties) SlaveOwners.Keep(world, who, duty.Leader);
        foreach (var who in Released(_started.Keys, _duties)) LetGo(world, who);
        _far.IntersectWith(_duties.Where(d => d.Value.Far).Select(d => d.Key));
        foreach (var who in _kicked.Keys.Where(w => !_duties.ContainsKey(w)).ToList()) _kicked.Remove(who);
        foreach (var who in _commits.Keys.Where(w => !_duties.ContainsKey(w)).ToList()) _commits.Remove(who);
        foreach (var who in _rested.Keys.Where(w => !_duties.ContainsKey(w)).ToList()) _rested.Remove(who);

        var working = new List<CharacterId>();
        foreach (var (who, duty) in _duties)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || !ModGoals.Holds(world, slot, Row)) continue;

            if (_tended.Contains(who)) ModGoals.Done(world, slot, Row);
            else if (_started.TryGetValue(who, out var started) && started != duty.Mode) ModGoals.Done(world, slot, Row);
            else if (Stalled(world, slot, who, duty)) ModGoals.Done(world, slot, Row);
            else if (Operating(world, slot, duty)) working.Add(who);
            else if (duty.Leader is null && !duty.Working) StepIn(world, slot, who, duty);
        }

        return working;
    }

    /// <summary>
    /// The slaves whose act-out started but that have no duty now: sold, freed, recruited or no longer a pen's let-out slave.
    /// </summary>
    public static List<CharacterId> Released(IEnumerable<CharacterId> started, IReadOnlyDictionary<CharacterId, Duty> duties) =>
        [.. started.Where(who => !duties.ContainsKey(who))];

    /// <summary>
    /// Ends the duty of a slave that has none now, so its act-out (following the overseer, a walk, work) stops at once. A slave sold to a slaver
    /// kept following the overseer with the caravan task its duty had started, since nothing else displaced the goal.
    /// </summary>
    void LetGo(World world, CharacterId who)
    {
        _started.Remove(who);
        if (world.Characters.TryResolveNext(who, out int slot) && ModGoals.Holds(world, slot, Row)) ModGoals.Done(world, slot, Row);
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

            string? work = pen.Pen.OnLoan || pen.Pen.Away ? null : WorkplaceOf(world, pen);
            CharacterId? leader = pen.Pen.OnLoan ? Loans.BorrowerOf(world, pen.Pen)
                : pen.Pen.Away && leaders.TryGetValue(pen.Desk.Site, out var overseer) ? overseer : null;
            string? node = pen.Pen.OnLoan ? null : nodes.GetValueOrDefault(pen.Desk.Site);
            bool far = leader is { } lead && node is null && Behind(world, pen.Out, lead);
            duties[pen.Out] = new Duty(pen.Pen, PenSight.Front(world, pen.Cage), desk.Position, work, pen.Working, leader, node, far);
        }

        return duties;
    }

    /// <summary>
    /// How long, in game hours, a slave keeps at a workplace it fell back to before it may go back to one higher on its list, and how long a
    /// workplace whose work ended by itself is passed over.
    /// </summary>
    public const double StretchHours = 1;

    /// <summary>
    /// Each working slave's workplace now and the game hour it went to it.
    /// </summary>
    readonly Dictionary<CharacterId, (string Site, double Since)> _commits = [];

    /// <summary>
    /// The workplaces each slave's work ended at by itself, and the game hour it did, passed over for <see cref="StretchHours"/>.
    /// </summary>
    readonly Dictionary<CharacterId, Dictionary<string, double>> _rested = [];

    /// <summary>
    /// The characters operating each site now, and the slaves sent to one this step that are not there yet.
    /// </summary>
    readonly Dictionary<string, int> _operators = new(StringComparer.Ordinal);

    /// <summary>
    /// Counts the characters operating each site now (<see cref="_operators"/>).
    /// </summary>
    void CountOperators(World world)
    {
        _operators.Clear();
        var table = world.Characters;
        for (int i = 0; i < table.HighWater; i++)
        {
            if (!table.Next[i].Alive || table.Next[i].Task != (byte)CharacterTask.Operate || table.Cold(i)?.OperateSite is not { } site) continue;

            _operators[site] = _operators.GetValueOrDefault(site) + 1;
        }
    }

    /// <summary>
    /// The workplace a let-out slave works in its work hours (docs/open-arms.md "Auto-work"): its primary work, else the first of its auto-work list
    /// (best skill first when the pen says so) with work to do and a free place to work it. It keeps at a workplace it fell back to until its work
    /// there ends by itself or it has worked there <see cref="StretchHours"/>; only then does it go back to one higher on its list. A player's
    /// character keeps at its primary work while it has room, idle or not. With nothing to do anywhere it stays at the first with room; with no room
    /// anywhere it waits at the desk.
    /// </summary>
    string? WorkplaceOf(World world, PenSight pen)
    {
        var who = pen.Out;
        if (!pen.Working || !world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold)
        {
            _commits.Remove(who);
            return null;
        }

        double now = world.GameHours;
        var rested = _rested.GetValueOrDefault(who);
        rested?.Where(r => now - r.Value >= StretchHours).Select(r => r.Key).ToList().ForEach(k => rested.Remove(k));

        var commit = _commits.TryGetValue(who, out var c) ? c : ((string Site, double Since)?)null;
        bool ended = commit is { } held && Ended(world, slot, who, held.Site);
        if (ended && commit is { } done && !(cold.IsPlayer && done.Site == pen.Pen.Primary))
            (_rested.TryGetValue(who, out var r) ? r : _rested[who] = new(StringComparer.Ordinal))[done.Site] = now;

        var options = Order(pen.Pen, site => SkillAt(world, cold, site))
            .Where(site => Workplaces.Is(world, data, site))
            .Select(site => new WorkOption(site, HasWork(world, who, cold, pen.Pen, site), Free(world, slot, site)))
            .ToList();
        bool settled = commit is { } since && now - since.Since >= StretchHours;
        string? chosen = Choose(options, commit?.Site, ended, settled);

        if (chosen is null) _commits.Remove(who);
        else
        {
            if (chosen != commit?.Site || ended) _commits[who] = (chosen, now);
            if (!OperatesAt(world, slot, chosen)) _operators[chosen] = _operators.GetValueOrDefault(chosen) + 1;
        }

        return chosen;
    }

    /// <summary>
    /// The workplaces a pen's slave tries, in order: the primary work, then the auto-work list, by the slave's level in each workplace's skill
    /// (best first, the list's order among equals) when the pen says so; each once.
    /// </summary>
    public static List<string> Order(Pen pen, Func<string, float> skill)
    {
        IEnumerable<string> auto = pen.BySkill ? pen.Auto.Select((s, i) => (s, i)).OrderByDescending(x => skill(x.s)).ThenBy(x => x.i).Select(x => x.s)
            : pen.Auto;
        return [.. (pen.Primary is null ? auto : auto.Prepend(pen.Primary)).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// The workplace worked of <paramref name="options"/> (in order), from the one held now: kept while its work goes on and it is not yet
    /// <paramref name="settled"/>; once settled, a higher one with work and room takes over. Otherwise (none held, or its work
    /// <paramref name="ended"/>) the first with work and room, else the first with room, else none.
    /// </summary>
    public static string? Choose(IReadOnlyList<WorkOption> options, string? held, bool ended, bool settled)
    {
        int at = held is null ? -1 : options.ToList().FindIndex(o => o.Site == held);
        if (at >= 0 && !ended)
        {
            if (!settled) return held;

            for (int i = 0; i < at; i++)
            {
                if (options[i].Ready) return options[i].Site;
            }

            return held;
        }

        return options.FirstOrDefault(o => o.Ready)?.Site ?? options.FirstOrDefault(o => o.Free)?.Site;
    }

    /// <summary>
    /// Whether a slave's work at the workplace it went to ended by itself: it was started on it and holds its duty, but no longer operates.
    /// </summary>
    bool Ended(World world, int slot, CharacterId who, string site) =>
        _started.TryGetValue(who, out var mode) && mode.Working && mode.Workplace == site && ModGoals.Holds(world, slot, Row)
        && world.Characters.Next[slot].Task != (byte)CharacterTask.Operate && world.Characters.Cold(slot) is not { CarriedBy.IsNone: false };

    /// <summary>
    /// Whether a workplace has work for the slave: a player's character always has at its primary work; otherwise not at a farm that needs none
    /// (<see cref="IdleFarm"/>) or one whose work ended by itself within <see cref="StretchHours"/>.
    /// </summary>
    bool HasWork(World world, CharacterId who, CharacterCold cold, Pen pen, string site) =>
        cold.IsPlayer && site == pen.Primary
        || !IdleFarm(world, site) && !(_rested.TryGetValue(who, out var rested) && rested.ContainsKey(site));

    /// <summary>
    /// Whether a workplace has a free place to work it: fewer characters operate it, or are on their way, than it takes (the slave itself not
    /// counted).
    /// </summary>
    bool Free(World world, int slot, string site)
    {
        if (world.Machines.Find(site) is not { } machine) return true;

        int others = _operators.GetValueOrDefault(site) - (OperatesAt(world, slot, site) ? 1 : 0);
        return others < Math.Max(1, machine.Data.MaxOperators);
    }

    /// <summary>
    /// Whether a character operates a site now.
    /// </summary>
    static bool OperatesAt(World world, int slot, string site) =>
        world.Characters.Next[slot].Task == (byte)CharacterTask.Operate && world.Characters.Cold(slot)?.OperateSite == site;

    /// <summary>
    /// A character's level in the skill a workplace's work uses; 0 for none.
    /// </summary>
    float SkillAt(World world, CharacterCold cold, string site) =>
        world.Buildings.Find(site) is { } b && Workplaces.Skill(data, b.Record) is var skill and not StatsEnumerated.None && cold.Stats is { } stats
            ? stats[skill] : 0;

    /// <summary>
    /// Whether a site is a farm that needs no work now: no plants to harvest or clear (grown, or dead past the farm's threshold), and no empty
    /// input to fill. Mirrors the engine's internal <c>ProductionSystem.FarmNeedsNoWork</c>, whose operator ends its work there.
    /// </summary>
    static bool IdleFarm(World world, string site)
    {
        if (world.Machines.Find(site) is not { Farm: { } farm, Data.Farm: { } data } machine) return false;
        if (farm.Harvested < farm.Plants.Length && (farm.Death >= data.DeathThreshold || farm.Growth >= 1)) return false;

        return !machine.HasEmptyInputs;
    }

    /// <summary>
    /// Whether a slave fell behind its leader, from how far it is and whether it was running to catch up: it runs past
    /// <see cref="CatchUpDistance"/> and follows again within <see cref="RejoinDistance"/>.
    /// </summary>
    public static bool FallsBehind(float distance, bool wasFar) => distance > (wasFar ? RejoinDistance : CatchUpDistance);

    /// <summary>
    /// Whether a caravan slave runs to catch up with its leader now, remembered for the next step.
    /// </summary>
    bool Behind(World world, CharacterId slave, CharacterId leader)
    {
        if (PositionOf(world, slave) is not { } at || PositionOf(world, leader) is not { } lead) return false;

        bool far = FallsBehind(Vector3.Distance(at, lead), _far.Contains(slave));
        if (far) _far.Add(slave);
        else _far.Remove(slave);
        return far;
    }

    /// <summary>
    /// Whether a slave's act-out needs a restart: the task it keeps (<see cref="KeptTask"/>) is not its task any more (something stopped it while
    /// the goal held it: the game ends an operator's work by itself when an input runs empty with none to fetch, a farm needs no work or a haul
    /// trip ends), or a caravan slave runs to catch up and its leader has walked on; at most once per <see cref="RefreshTicks"/>. A slave on its
    /// overseer's shoulder is left to the carry.
    /// </summary>
    bool Stalled(World world, int slot, CharacterId who, Duty duty)
    {
        if (KeptTask(duty) is not { } task) return false;
        if (world.Characters.Cold(slot) is { CarriedBy.IsNone: false }) return false;
        if (_kicked.TryGetValue(who, out long last) && world.Tick - last < RefreshTicks) return false;

        bool stopped = world.Characters.Next[slot].Task != (byte)task;
        bool stale = duty.Far && world.Characters.Cold(slot)?.Running is { } run && world.Tick - run.Tick >= RefreshTicks;
        if (!stopped && !stale) return false;

        _kicked[who] = world.Tick;
        return true;
    }

    /// <summary>
    /// The task a duty's act-out keeps running while the goal holds the slave: the caravan's (<see cref="Duty.CaravanTask"/>), else operating its
    /// workplace in the work hours; null for a walk to the cage or the desk, which ends where it should.
    /// </summary>
    public static CharacterTask? KeptTask(Duty duty) =>
        duty.CaravanTask ?? (duty.Working && duty.Workplace is not null ? CharacterTask.Operate : null);

    /// <summary>
    /// Where a character stands; null when it is not in the world.
    /// </summary>
    static Vector3? PositionOf(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Next[slot].Position : null;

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
