using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using OpenArms.Slavery;

namespace OpenArms.Capturing;

/// <summary>
/// The Capture jobs (docs/open-arms.md "Capturing"): a capturer shackles downed hostiles in its area, lifts each into the nearest free cage or pole
/// or carries it while none is free, gives first aid to prisoners in the player's cages and poles, and fetches shackles from a desk's drawer when
/// it has none that fit. Capture's area is round the capturer, Capture in Town's round its building. The walks and the shackling are the job's
/// own; the lift, the caging and the first aid are the game's orders.
/// </summary>
/// <param name="data">The running world's population data, for faction standing and the look of a newly shackled captive.</param>
/// <param name="holding">The cage and pole records captives go in (<see cref="CaptureCages.Records"/>).</param>
public sealed class CaptureJob(Func<PopulationData?> data, IReadOnlySet<string> holding, Func<CaptureSettings> settings,
    Func<IReadOnlySet<string>>? reserved = null) : IJobSource
{
    #region State

    /// <summary>
    /// Each capturer's step under way, and the game hour its shackling began (NaN until it reaches the captive). Not saved: a load plans again.
    /// </summary>
    readonly Dictionary<CharacterId, (CaptureStep Step, int Job, double Began)> _work = [];

    /// <summary>
    /// Capturers whose cage or first aid orders wait for the slow step.
    /// </summary>
    readonly List<CharacterId> _toOrder = [];

    /// <summary>
    /// The captives the job shackled, caged whatever their faction's standing. Not saved.
    /// </summary>
    readonly HashSet<CharacterId> _cuffed = [];

    /// <summary>
    /// Characters whose lift or first aid order could not start, left alone until the game hour given.
    /// </summary>
    readonly Dictionary<CharacterId, double> _skip = [];

    /// <summary>
    /// Cages and poles a put in cage order could not use, left alone until the game hour given.
    /// </summary>
    readonly Dictionary<string, double> _skipCages = [];

    /// <summary>
    /// Capturers sent to lift a captive, and the game hour they were sent: each disarms its captive once it is on its shoulder. Not saved.
    /// </summary>
    readonly Dictionary<CharacterId, double> _lifting = [];

    /// <summary>
    /// Game hours a lift order may take to begin before a capturer not under it is let go.
    /// </summary>
    const double LiftGrace = 0.05;

    /// <summary>
    /// Game hours after which a capturer that has not lifted its captive is let go.
    /// </summary>
    const double LiftHours = 2;

    /// <summary>
    /// Game hours a character or cage whose order could not start is left alone.
    /// </summary>
    public const double SkipHours = 1;

    /// <summary>
    /// The downed character each capturer was pointed at, taken first.
    /// </summary>
    readonly Dictionary<CharacterId, CharacterId> _first = [];

    /// <summary>
    /// Points a capturer at a downed character to take first.
    /// </summary>
    public void PointAt(CharacterId capturer, CharacterId target)
    {
        if (target.IsNone) _first.Remove(capturer);
        else _first[capturer] = target;
    }

    #endregion

    #region Chooser

    /// <summary>
    /// Runs while there is something to do and no order holds the capturer; <see cref="DecisionCheck.Runs"/> while the step under way is still
    /// the one to do.
    /// </summary>
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (!IsJob(world, slot, k) || Plan(world, slot, k) is not { } step) return DecisionCheck.No("nothing to capture");

        var id = world.Characters.IdOf(slot);
        bool doing = _work.TryGetValue(id, out var now) && now.Step.Same(step) && world.Characters.Cold(slot)!.Running is { Source: TaskSource.Job } run
            && run.Job == k;
        return doing ? DecisionCheck.Runs : DecisionCheck.Run;
    }

    /// <summary>
    /// Starts the step: a walk to the desk or the downed hostile; for a lift, a put away or first aid, a pause until the slow step gives the order.
    /// </summary>
    public void Start(World world, int slot, int k)
    {
        if (Plan(world, slot, k) is not { } step) return;

        var id = world.Characters.IdOf(slot);
        _work[id] = (step, k, double.NaN);
        if (step.Kind is CaptureKind.Fetch or CaptureKind.Shackle)
        {
            TaskStart.Start(world, slot, new TaskRequest(CharacterTask.GoTo, CaptureRules.Type, TaskSource.Job) { Point = step.At, Job = k });
            return;
        }

        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, CaptureRules.Type, TaskSource.Job) { Job = k });
        if (!_toOrder.Contains(id)) _toOrder.Add(id);
    }

    /// <summary>
    /// Nothing left to do: the capturer stands.
    /// </summary>
    public void Stop(World world, int slot, int k)
    {
        if (!_work.Remove(world.Characters.IdOf(slot))) return;

        TaskStart.Stand(world.Characters, slot);
    }

    /// <summary>
    /// Whether job <paramref name="k"/> of the character's list is a Capture job.
    /// </summary>
    static bool IsJob(World world, int slot, int k) =>
        world.Characters.Cold(slot)?.Jobs is { } jobs && (uint)k < (uint)jobs.Count && CaptureRules.IsJob(jobs[k].Type);

    /// <summary>
    /// The capturer's next step for job <paramref name="k"/>, or null: none while an order holds it or its job's building is gone.
    /// </summary>
    CaptureStep? Plan(World world, int slot, int k)
    {
        var c = world.Characters.Cold(slot)!;
        if (data() is not { } population || c.Running is { Source: TaskSource.Order } || c.Medical is { Incapacitated: true }) return null;
        if (_patients.Sought(world, world.Characters.IdOf(slot))) return null;
        if (Area(world, slot, c.Jobs[k]) is not { } area) return null;

        var id = world.Characters.IdOf(slot);
        var scene = CaptureScan.Of(world, population, slot, area, _cuffed, _first.GetValueOrDefault(id, CharacterId.None), Taken(id));
        var player = settings();
        bool caged = CaptureRules.NeedsCage(CaptureRules.ModeOf(c.Jobs[k].Type), player.NeedsCage);
        return CaptureRules.Plan(Unskipped(world, scene) with { NeedsCage = caged, ShacklesUncaged = player.ShacklesUncaged });
    }

    /// <summary>
    /// Where job <paramref name="job"/> looks: round the capturer for Capture, round its building for Capture in Town (null when it is gone).
    /// </summary>
    CaptureArea? Area(World world, int slot, PermaJob job)
    {
        var mode = CaptureRules.ModeOf(job.Type);
        if (mode == CaptureMode.Field) return CaptureArea.Of(mode, world.Characters.Next[slot].Position, holding);

        return Anchor(world, job.Site) is { } centre ? CaptureArea.InTown(centre, CaptureRules.TownReach(centre, Towns(world)), holding) : null;
    }

    /// <summary>
    /// Every town's centre and radius: the placed towns of the level data and the player's outposts.
    /// </summary>
    IEnumerable<(Vector3 Centre, float Radius)> Towns(World world) =>
        (data()?.Sites ?? []).Select(s => (s.Position, s.Town.Radius)).Concat(world.Buildings.Towns.Select(t => (t.Position, t.Radius)));

    /// <summary>
    /// Where the building a Capture in Town job was given on stands: a player building, or a cage's or pole's fixture; null when gone.
    /// </summary>
    static Vector3? Anchor(World world, string? site)
    {
        if (site is null) return null;
        if (world.Buildings.Find(site) is { Destroyed: false } building) return building.Position;

        return world.Fixtures.Find(site)?.Position;
    }

    /// <summary>
    /// The cages other capturers than <paramref name="me"/> are taking captives to, and those kept for a pen's slave who is out
    /// (<see cref="Overseeing.Reservations"/>).
    /// </summary>
    HashSet<string> Taken(CharacterId me) =>
    [
        .. _work.Where(w => w.Key != me && w.Value.Step is { Kind: CaptureKind.Cage or CaptureKind.PutAway, Site: not null })
            .Select(w => w.Value.Step.Site!),
        .. reserved?.Invoke() ?? new HashSet<string>(),
    ];

    /// <summary>
    /// The scene without the captives, prisoners and cages a failed order left alone for now.
    /// </summary>
    CaptureScene Unskipped(World world, CaptureScene scene) => scene with
    {
        Shackled = Unskipped(world, scene.Shackled), Downed = Unskipped(world, scene.Downed), Hurt = Unskipped(world, scene.Hurt),
        Cages = [.. scene.Cages.Where(c => !_skipCages.TryGetValue(c.Site, out double until) || world.GameHours >= until)],
    };

    /// <summary>
    /// The targets no failed order left alone for now.
    /// </summary>
    List<CaptureTarget> Unskipped(World world, IEnumerable<CaptureTarget> targets) =>
        [.. targets.Where(t => !_skip.TryGetValue(t.Id, out double until) || world.GameHours >= until)];

    #endregion

    #region Steps

    /// <summary>
    /// The slow step: the orders waiting, then each capturer at its desk or its captive.
    /// </summary>
    public void Step(World world)
    {
        Tend(world);
        GiveOrders(world);
        foreach (var (id, work) in _work.ToList())
        {
            if (!world.Characters.TryResolveNext(id, out int slot) || world.Characters.Cold(slot) is not { } c)
            {
                _work.Remove(id);
                continue;
            }

            if (work.Step.Kind == CaptureKind.Fetch) AtDesk(world, slot, c, id, work.Step);
            else if (work.Step.Kind == CaptureKind.Shackle) AtCaptive(world, slot, c, id, work);
        }

        Lifted(world);

        _cuffed.RemoveWhere(captive => !world.Characters.TryResolveNext(captive, out int s) || world.Characters.Cold(s) is not { IsImprisoned: false });
    }

    /// <summary>
    /// The orders waiting: the game's lift, then its put in cage into the chosen cage; its put in cage alone for a captive carried; or its first aid.
    /// </summary>
    void GiveOrders(World world)
    {
        foreach (var id in _toOrder)
        {
            if (!_work.Remove(id, out var work)) continue;

            if (!Order(world, id, work.Step))
            {
                Skip(world, work.Step);
                continue;
            }

            _ordered.Add(id);
            if (work.Step.Kind == CaptureKind.PutAway) DisarmCarried(world, id);
            else if (work.Step.Kind is CaptureKind.Cage or CaptureKind.Carry) _lifting[id] = world.GameHours;
        }

        _toOrder.Clear();
        foreach (var gone in _skip.Where(s => world.GameHours >= s.Value).Select(s => s.Key).ToList()) _skip.Remove(gone);
        foreach (var gone in _skipCages.Where(s => world.GameHours >= s.Value).Select(s => s.Key).ToList()) _skipCages.Remove(gone);
    }

    /// <summary>
    /// The characters medics are treating now, and their carriers.
    /// </summary>
    readonly Patients _patients = new();

    /// <summary>
    /// The capturers on orders the job gave them (a lift, a put in cage), until those are done.
    /// </summary>
    readonly HashSet<CharacterId> _ordered = [];

    /// <summary>
    /// The capture's orders a medic's treatment stops: its first aid stands the capturer still anyway.
    /// </summary>
    static readonly TaskType[] WalkOrders = [TaskType.LiftPersonPlayerOrder, TaskType.PutInCage];

    /// <summary>
    /// Lets a medic treat a capturer or the captive it carries (docs/open-arms.md "First aid comes first"): the game asks the capturer to stand
    /// still, but the capture's order wins over that, so the order is dropped (the captive stays on its shoulder) and no step is planned while the
    /// medic is at it (<see cref="Plan"/>); then the job picks up again, putting the carried captive away.
    /// </summary>
    void Tend(World world)
    {
        var table = world.Characters;
        foreach (var id in _ordered.ToList())
        {
            if (!table.TryResolveNext(id, out int slot) || table.Cold(slot) is not { } c
                || c.OrderQueue.Front is not { } front || Array.IndexOf(WalkOrders, front.Row) < 0)
            {
                _ordered.Remove(id);
                continue;
            }

            if (!_patients.Sought(world, id)) continue;

            PlayerOrders.Stop(world, slot, c);
            _ordered.Remove(id);
        }
    }

    /// <summary>
    /// Gives a step's orders; false when its first could not start.
    /// </summary>
    static bool Order(World world, CharacterId id, CaptureStep step)
    {
        switch (step.Kind)
        {
            case CaptureKind.Aid:
                return world.GiveOrder(id, TaskType.FirstAidOrder, step.Target).CanRun;
            case CaptureKind.PutAway:
                return world.GiveOrder(id, TaskType.PutInCage, site: step.Site).CanRun;
        }

        if (!world.GiveOrder(id, TaskType.LiftPersonPlayerOrder, step.Target).CanRun) return false;

        if (step.Kind == CaptureKind.Cage) world.GiveOrder(id, TaskType.PutInCage, site: step.Site, queued: true);
        return true;
    }

    /// <summary>
    /// Leaves a failed step's captive or cage alone for <see cref="SkipHours"/>.
    /// </summary>
    void Skip(World world, CaptureStep step)
    {
        double until = world.GameHours + SkipHours;
        if (step.Kind == CaptureKind.PutAway && step.Site is { } cage) _skipCages[cage] = until;
        else _skip[step.Target] = until;
    }

    /// <summary>
    /// At the desk: takes up to <see cref="CaptureRules.TakeAtOnce"/> pairs from the drawer, those that fit the downed hostiles first.
    /// </summary>
    void AtDesk(World world, int slot, CharacterCold c, CharacterId id, CaptureStep step)
    {
        if (Vector3.Distance(world.Characters.Next[slot].Position, step.At) > CaptureRules.AtDesk) return;

        _work.Remove(id);
        if (CaptureScan.Drawer(world, step.Site!) is { } drawer && c.Inventory is { } pack)
        {
            foreach (var pair in Wanted(world, slot, drawer).Take(CaptureRules.TakeAtOnce).ToList())
                InventoryCommands.MoveUnits(drawer, pair, 1, pack);
            world.Machines.Touch();
        }

        TaskStart.Stand(world.Characters, slot);
    }

    /// <summary>
    /// The drawer's pairs in the order they are wanted: those that fit a downed hostile near the capturer, then the rest.
    /// </summary>
    IEnumerable<ItemInstance> Wanted(World world, int slot, Inventory drawer)
    {
        var pairs = CaptureScan.Pairs(drawer).ToList();
        if (data() is not { } population) return pairs;

        var area = CaptureArea.Of(CaptureMode.Field, world.Characters.Next[slot].Position, holding);
        var downed = CaptureScan.Of(world, population, slot, area, _cuffed, CharacterId.None, Taken(CharacterId.None)).Downed;
        return pairs.OrderBy(p => downed.Any(t => CaptureRules.Fits(t.NoShoes, p.EquipmentSection)) ? 0 : 1);
    }

    /// <summary>
    /// At the captive: the shackling begins there and ends <see cref="CaptureRules.ShackleHours"/> later; a captive that got up, was taken or was
    /// shackled by another ends it.
    /// </summary>
    void AtCaptive(World world, int slot, CharacterCold c, CharacterId id, (CaptureStep Step, int Job, double Began) work)
    {
        var table = world.Characters;
        if (data() is not { } population || !table.TryResolveNext(work.Step.Target, out int t) || table.Cold(t) is not { } captive
            || !CaptureScan.Downed(world, population, captive))
        {
            _work.Remove(id);
            return;
        }

        if (Vector2.Distance(Flat(table.Next[slot].Position), Flat(table.Next[t].Position)) > LockSystem.ShackleReach) return;

        if (double.IsNaN(work.Began))
        {
            _work[id] = work with { Began = world.GameHours };
            TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, CaptureRules.Type, TaskSource.Job) { Job = work.Job });
            return;
        }

        if (world.GameHours - work.Began < CaptureRules.ShackleHours) return;

        _work.Remove(id);
        Disarm.From(world, population, c, captive, table.Next[slot].Position);
        if (CaptureScan.Fitting(c, captive.Race?.NoShoes == true) is { } pair && Shackling.Put(population, c, captive, pair)) _cuffed.Add(work.Step.Target);
        TaskStart.Stand(table, slot);
    }

    /// <summary>
    /// Each capturer sent to lift a captive disarms it once it carries it; one whose order ended without a lift is let go.
    /// </summary>
    void Lifted(World world)
    {
        var table = world.Characters;
        foreach (var (id, sent) in _lifting.ToList())
        {
            if (!table.TryResolveNext(id, out int slot) || table.Cold(slot) is not { } c)
            {
                _lifting.Remove(id);
                continue;
            }

            double hours = world.GameHours - sent;
            bool idle = c.Running is not { Source: TaskSource.Order } && hours > LiftGrace;
            if (!c.Carrying.IsNone) DisarmCarried(world, id);
            if (!c.Carrying.IsNone || idle || hours > LiftHours) _lifting.Remove(id);
        }
    }

    /// <summary>
    /// The capturer takes the weapons of the captive it carries.
    /// </summary>
    void DisarmCarried(World world, CharacterId id)
    {
        var table = world.Characters;
        if (data() is not { } population || !table.TryResolveNext(id, out int slot) || table.Cold(slot) is not { } c) return;
        if (!table.TryResolveNext(c.Carrying, out int s) || table.Cold(s) is not { IsPlayer: false } carried) return;

        Disarm.From(world, population, c, carried, table.Next[slot].Position);
    }

    /// <summary>
    /// A point on the ground plane.
    /// </summary>
    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    #endregion

}
