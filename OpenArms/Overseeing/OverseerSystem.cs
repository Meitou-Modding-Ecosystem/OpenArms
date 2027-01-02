using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using OpenArms.Slavery;

using OpenArms.Network;

namespace OpenArms.Overseeing;

/// <summary>
/// The overseer desks (docs/open-arms.md "Overseer desk"): the desks and pens the player sets up, the overseers' rounds and chases, the let-out
/// slaves' duty, the hours they work for the ledger, and what each desk's window shows. Saved with the game.
/// </summary>
/// <param name="data">The merged game data.</param>
/// <param name="ledger">The captive ledger of the world running now.</param>
/// <param name="unrest">What a slave in unrest is doing, by lasting id (<see cref="Rebellion.RebellionSystem.Unrest"/>), or null.</param>
/// <param name="population">The running world's population data, for the missions (<see cref="Missions"/>); null runs none.</param>
/// <param name="quell">Ends a slave's plot or rising, by lasting id (<see cref="Rebellion.RebellionSystem.Quell"/>), when an overseer overhears it or catches it at its locks.</param>
/// <param name="log">Where the missions' trip decisions are written (<see cref="Missions.Log"/>), or null.</param>
/// <param name="locking">The lock settings, or null for the defaults.</param>
/// <param name="caravanStamina">The least stamina an overseer leads a caravan out with, with KenZzz loaded; null for the default.</param>
/// <param name="kenzzz">KenZzz, when loaded; null looks it up (<see cref="KenZzzLink.Loaded"/>).</param>
/// <param name="strength">What the desks' views measure strength with, or null to leave it out.</param>
public sealed class OverseerSystem(GameDatabase data, Func<CaptiveLedger> ledger, Func<ulong, string?>? unrest = null,
    Func<PopulationData?>? population = null, Func<ulong, bool>? quell = null, Action<string>? log = null, Func<LockSettings>? locking = null,
    Func<int>? caravanStamina = null, Func<KenZzzLink?>? kenzzz = null, Func<Strength.StrengthLook>? strength = null)
    : ITickSystem, IModSaveData,
    IChooserOwner
{
    #region State

    /// <summary>
    /// How near the desk its cages and workplaces must be: 100 m.
    /// </summary>
    public const float DeskReach = 1000;

    /// <summary>
    /// How far round <paramref name="at"/> the base reaches, where the overseer feeds captives and takes food from: the band of the player's
    /// town holding it (<see cref="Capturing.CaptureRules.TownReach"/>, 375 m outside one), never less than <see cref="DeskReach"/>.
    /// </summary>
    public static float BaseReach(World world, Vector3 at) => BaseReach(at, world.Buildings.Towns.Select(t => (t.Position, t.Radius)));

    /// <summary>
    /// How far round <paramref name="at"/> the base reaches among the player's <paramref name="towns"/>.
    /// </summary>
    public static float BaseReach(Vector3 at, IEnumerable<(Vector3 Centre, float Radius)> towns) =>
        MathF.Max(DeskReach, Capturing.CaptureRules.TownReach(at, towns));

    /// <summary>
    /// Ticks between the windows' views.
    /// </summary>
    public const int ViewEveryTicks = 15;

    /// <summary>
    /// Ticks between the checks that each desk has one overseer.
    /// </summary>
    public const int CapEveryTicks = 60;

    /// <summary>
    /// Ticks between the looks for runaways.
    /// </summary>
    public const int ChaseEveryTicks = 10;

    /// <summary>
    /// The slave duty goal.
    /// </summary>
    readonly SlaveDuty _duty = new(data);

    /// <summary>
    /// The overseers' spot meters on slaves sneaking off.
    /// </summary>
    readonly OverseerLookout _lookout = new();

    /// <summary>
    /// The overseers' spot meters on slaves sneaking off: whether one was spotted (serial phases).
    /// </summary>
    public OverseerLookout Lookout => _lookout;

    /// <summary>
    /// The overseers' chases after runaways.
    /// </summary>
    readonly OverseerChase _chase = new();

    /// <summary>
    /// The overseers' beatings of slaves that misbehave.
    /// </summary>
    readonly OverseerDiscipline _discipline = new();

    /// <summary>
    /// The overseers' caravans.
    /// </summary>
    readonly Caravan _caravan = new();

    /// <summary>
    /// The caravan guard job, made on first use.
    /// </summary>
    GuardJob? _guards;

    /// <summary>
    /// The caravan guard job.
    /// </summary>
    GuardJob Guards => _guards ??= new GuardJob(() => _caravan.Leaders, () => _caravan.Slaves);

    /// <summary>
    /// The overseers' missions.
    /// </summary>
    Missions? _missions;

    /// <summary>
    /// Holds each leading overseer to its slowest slave's pace.
    /// </summary>
    readonly CaravanPace _pace = new();

    /// <summary>
    /// The caravan guards' carries, once made.
    /// </summary>
    GuardCarry? _guardCarryMade;

    /// <summary>
    /// The caravan guards' carries of downed slaves, made on first use with the log.
    /// </summary>
    GuardCarry Carriers => _guardCarryMade ??= new GuardCarry { Log = log };

    /// <summary>
    /// The overseers' missions, made on first use.
    /// </summary>
    Missions Missions => _missions ??= new Missions(data, population ?? (() => null), _caravan)
    {
        Log = log,
        KenZzz = Kenzzz,
        GuardTakes = Carriers.Takes,
        CaravanStamina = caravanStamina ?? (() => Missions.DefaultCaravanStamina),
    };

    /// <summary>
    /// KenZzz, when loaded.
    /// </summary>
    Func<KenZzzLink?> Kenzzz => kenzzz ?? (() => KenZzzLink.Loaded);

    /// <summary>
    /// The travel poles on the road.
    /// </summary>
    readonly TravelPoles _poles = new();

    /// <summary>
    /// The overseer job, made on first use.
    /// </summary>
    OverseerJob? _job;

    /// <summary>
    /// The game hour of the last step; NaN before the first.
    /// </summary>
    double _lastHour = double.NaN;

    /// <summary>
    /// What each desk's window shows, by site id, replaced whole.
    /// </summary>
    volatile IReadOnlyDictionary<string, DeskView> _views = new Dictionary<string, DeskView>();

    /// <summary>
    /// The cages kept for their pen's slave while it is out, as of the last views.
    /// </summary>
    volatile IReadOnlySet<string> _reserved = new HashSet<string>();

    /// <summary>
    /// The cages kept for their pen's slave while it is out, each with that slave, as of the last views.
    /// </summary>
    volatile IReadOnlyDictionary<string, CharacterId> _kept = new Dictionary<string, CharacterId>();

    /// <summary>
    /// The cages and poles some desk runs, as of the last step.
    /// </summary>
    volatile IReadOnlySet<string> _run = new HashSet<string>();

    /// <summary>
    /// The overseers on their rounds after the last step.
    /// </summary>
    volatile IReadOnlyCollection<CharacterId> _overseers = [];

    /// <summary>
    /// The desks and pens.
    /// </summary>
    public OverseerBoard Board { get; } = new();

    /// <summary>
    /// What each desk's window shows.
    /// </summary>
    public IReadOnlyDictionary<string, DeskView> Views => _views;

    /// <summary>
    /// The overseers on their rounds.
    /// </summary>
    public IReadOnlyCollection<CharacterId> Overseers => _overseers;

    /// <summary>
    /// Each desk overseer's mission and what its next trip has, for the F10 row (<see cref="TripDebug"/>), published with the views.
    /// </summary>
    public IReadOnlyList<MissionDebug> Trips => _trips;

    /// <summary>
    /// The published <see cref="Trips"/>.
    /// </summary>
    volatile IReadOnlyList<MissionDebug> _trips = [];

    /// <summary>
    /// The desks out on trips, for the overseer's status and its caravan's talk (<see cref="CaravanErrands"/>), as of the last step.
    /// </summary>
    public CaravanErrands Errands => _errands;

    /// <summary>
    /// The published <see cref="Errands"/>.
    /// </summary>
    volatile CaravanErrands _errands = CaravanErrands.Empty;

    /// <summary>
    /// Who each of the player's cages and poles is assigned to, by building site id (<see cref="CageAssignment"/>), as of the last views.
    /// </summary>
    public IReadOnlyDictionary<string, CageAssignment> Assigned => _assigned;

    /// <summary>
    /// The published <see cref="Assigned"/>.
    /// </summary>
    volatile IReadOnlyDictionary<string, CageAssignment> _assigned = new Dictionary<string, CageAssignment>();

    /// <summary>
    /// The overseers leading a caravan now.
    /// </summary>
    public IEnumerable<CharacterId> CaravanLeaders => _caravan.Leaders.Values;

    /// <summary>
    /// What each travel pole of the player's offers now.
    /// </summary>
    public IReadOnlyDictionary<string, PoleOffer> Poles => _poles.Offers;

    /// <summary>
    /// The own cage of each slave of the player's out of a cage, for its Put Back in Cage row (<see cref="HomeCages"/>), as of the last views.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, HomeCage> Homes => _homes;

    /// <summary>
    /// The slaves' own cages, replaced whole.
    /// </summary>
    volatile IReadOnlyDictionary<CharacterId, HomeCage> _homes = new Dictionary<CharacterId, HomeCage>();

    /// <summary>
    /// The cages kept for their pen's slave while it is out (<see cref="Reservations"/>), as of the last views.
    /// </summary>
    public IReadOnlySet<string> Reserved => _reserved;

    /// <summary>
    /// The cages kept for their pen's slave while it is out, each with that slave, as of the last views.
    /// </summary>
    public IReadOnlyDictionary<string, CharacterId> Kept => _kept;

    /// <summary>
    /// The cages and poles some desk runs, as of the last step or load (<see cref="FiefdomCages"/>).
    /// </summary>
    public IReadOnlySet<string> Run => _run;

    /// <summary>
    /// The overseers working a lock now, with the game hours of their work (<see cref="LockClip"/>).
    /// </summary>
    public IReadOnlyDictionary<CharacterId, (double From, double Until)> Locking =>
        _job?.Locking ?? new Dictionary<CharacterId, (double From, double Until)>();

    /// <summary>
    /// The overseer job.
    /// </summary>
    OverseerJob Job => _job ??= new OverseerJob(Board, (world, desk) => PenSight.Of(world, desk), desk => Missions.Leads(desk), population,
        locking, quell, _lookout.Sees);

    #endregion

    #region Ticking

    /// <summary>
    /// Registers the duty goal and the overseer job.
    /// </summary>
    public void Register(ChooserRegistry chooser)
    {
        chooser.Goal(SlaveDuty.Row, _duty);
        chooser.Jobs(OverseerJob.Type, Job);
        foreach (var job in Missions.Jobs) chooser.Jobs(job.Type, Job);
        chooser.Jobs(GuardJob.Type, Guards);
    }

    /// <summary>
    /// Applies the window's commands.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands) Apply(world, command);
        if (commands.Count > 0) _run = Board.Run();
    }

    /// <summary>
    /// Steps the pens, the slaves on duty and the overseers.
    /// </summary>
    public void SlowWorld(World world)
    {
        double hours = double.IsNaN(_lastHour) ? 0 : Math.Max(0, world.GameHours - _lastHour);
        _lastHour = world.GameHours;

        Prune(world);
        _run = Board.Run();
        var sights = Board.Desks.Values.SelectMany(d => PenSight.Of(world, d)).ToList();
        Remember(world, Board);
        if (world.Tick % StraySlaves.EveryTicks == 0) StraySlaves.Step(world, data, Board, log);
        Loans.Collect(world, Board);
        Missions.Step(world, Board, sights, desk => CaravanOut(sights, desk));
        _pace.Apply(world, Missions.Pacing);
        _errands = Missions.Errands(world, Board);
        Missions.Cripples.Kept(world, sights);
        _caravan.Step(world, Board, sights);
        Carriers.Step(world, Board, Missions.Out, trip => Guards.GuardsOf(trip.Overseer).Union(GuardJob.At(world, trip.Site)).Union(GuardJob.Followers(world, trip.Overseer)));
        foreach (var who in _duty.Step(world, sights, _caravan.Leaders, _caravan.Nodes)) Worked(world, who, hours);

        Job.Step(world);
        if (world.Tick % CapEveryTicks == 0) Cap(world);
        if (world.Tick % ChaseEveryTicks == 0) Watch(world);
        _overseers = [.. Job.Overseers];
        if (world.Tick % ViewEveryTicks != 0) return;

        _views = DeskViews.Of(world, data, Board, ledger(), unrest, locking?.Invoke(), desk => Missions.Shown(world, desk), strength?.Invoke());
        _trips = Missions.Debug(world, Board, sights);
        _assigned = CageAssignment.Of(world, data, Board);
        var kept = Reservations.For(world, Board);
        _kept = kept;
        _reserved = new HashSet<string>(kept.Keys, StringComparer.Ordinal);
        _poles.Publish(world, Board, _reserved);
        _homes = HomeCages.Of(world, data, Board);
    }

    public void Write(Stream stream) => Board.Write(stream);

    public void Read(Stream stream)
    {
        Board.Read(stream);
        _run = Board.Run();
    }

    /// <summary>
    /// Forgets desks that are gone (their cages keep their settings) and the settings of cages that are gone.
    /// </summary>
    void Prune(World world)
    {
        foreach (var site in Board.Desks.Keys.Where(s => world.Buildings.Find(s) is null or { Destroyed: true }).ToList()) Board.Remove(site);
        Board.Prune(cage => world.Fixtures.Find(cage) is null);
        foreach (var pen in Board.AllPens.Where(p => p.Name.Length > 0)) NameOldPen(world, pen);
    }

    /// <summary>
    /// Moves a name given on the desk before cages took the game's building names into the cage's building, unless the player named the building
    /// since.
    /// </summary>
    static void NameOldPen(World world, Pen pen)
    {
        if (world.Fixtures.Find(pen.Cage) is not { } cage || world.Buildings.Find(cage.Building) is not { } building) return;

        if (building.CustomName is null) world.Commands.Enqueue(new RenameSite(cage.Building, pen.Name) { Tick = world.Tick });
        pen.Name = "";
    }

    /// <summary>
    /// Makes each cage holding a slave of the player's that slave's owner (<see cref="OverseerBoard.Claim"/>).
    /// </summary>
    static void Remember(World world, OverseerBoard board)
    {
        foreach (var (cage, slave) in HeldSlaves(world)) board.Claim(cage, world.LastingIds.GetOrGive(slave).Value);
    }

    /// <summary>
    /// The player's cages and poles holding a slave of the cage's own faction, and the slave; travel poles left out, since a caravan's stop on one leaves the
    /// slave's own cage its home.
    /// </summary>
    static IEnumerable<(string Cage, CharacterId Slave)> HeldSlaves(World world)
    {
        var table = world.Characters;
        foreach (var spot in world.Fixtures.CageSpots(table))
        {
            if (!Owns(Played.Faction(world, spot.Owner), TravelPoles.IsTravelPole(spot.Record), spot.Occupant.IsNone)) continue;
            if (world.Fixtures.Find(spot.Id) is not { } cage || !FixtureRegistry.Holds(table, cage, spot.Occupant)) continue;
            if (!table.TryResolveNext(spot.Occupant, out int slot) || !PenSight.IsSlaveOf(world, table.Cold(slot), spot.Owner)) continue;

            yield return (spot.Id, spot.Occupant);
        }
    }

    /// <summary>
    /// Whether a cage or pole takes ownership of the slave held in it: the player's, not a travel pole, and holding someone.
    /// </summary>
    public static bool Owns(bool players, bool travelPole, bool empty) => players && !travelPole && !empty;

    /// <summary>
    /// Runaways first (the overseers look for slaves sneaking off, then chase the runaways they know of), then the overseers on their rounds and on
    /// no chase look for slaves that misbehave. An overseer KenZzz's Auto-Sleep sent to bed does neither, so no order gets it up.
    /// </summary>
    void Watch(World world)
    {
        var link = Kenzzz();
        bool Asleep(CharacterId overseer) => link?.SentToBed(world, overseer) == true;

        var awake = Job.Overseers.Where(o => !Asleep(o)).ToList();
        _lookout.Step(world, awake, ChaseEveryTicks * world.TickSeconds);
        foreach (var (slave, seer) in _lookout.AtLocks) OverseerJob.CatchAtLock(world, slave, seer, quell);
        _chase.Step(world, Board, _lookout, Asleep);

        var free = awake.Where(o => !_chase.After.ContainsKey(o)).ToHashSet();
        _discipline.Step(world, Board, ledger(), free, unrest ?? (_ => null), quell ?? (_ => false));
    }

    /// <summary>
    /// Counts an hour of work for the ledger.
    /// </summary>
    void Worked(World world, CharacterId who, double hours)
    {
        if (hours <= 0) return;

        ledger().Worked(world.LastingIds.GetOrGive(who).Value, hours);
    }

    /// <summary>
    /// Keeps one overseer per desk: any other holder loses the job.
    /// </summary>
    static void Cap(World world)
    {
        foreach (var desk in world.Buildings.All.Where(b => b.Record == DeskRecords.Desk))
        {
            foreach (int slot in OverseerJob.HoldersAt(world, desk.Id).Skip(1)) TakeAway(world, slot, desk.Id);
        }
    }

    /// <summary>
    /// Takes the job at a desk from a character.
    /// </summary>
    static void TakeAway(World world, int slot, string desk)
    {
        if (world.Characters.Cold(slot) is not { } cold) return;

        for (int k = cold.Jobs.Count - 1; k >= 0; k--)
        {
            if (!Missions.IsOverseer(cold.Jobs[k].Type) || cold.Jobs[k].Site != desk) continue;

            if (cold.Running is { Source: TaskSource.Job } run && run.Job == k) TaskStart.Stand(world.Characters, slot);
            cold.Jobs.RemoveAt(k);
            if (cold.Running is { Source: TaskSource.Job, Job: >= 0 } held && held.Job > k)
                cold.Running = held with { Job = held.Job - 1 };
        }

        world.Bark(world.Characters.IdOf(slot), ModText.Get(Lines.DeskHasOverseer));
        DecisionSystem.Request(cold);
    }

    /// <summary>
    /// Whether a desk's caravan is out: a slave is away and none that goes still waits to be let out.
    /// </summary>
    static bool CaravanOut(IReadOnlyList<PenSight> sights, Desk desk) =>
        OverseerBoard.CaravanOut(sights.Where(s => s.Desk == desk).Select(s => (s.Pen.Away, desk.Goes(s.Pen), s.Action)));

    #endregion

    #region Commands

    /// <summary>
    /// One command from a desk's window.
    /// </summary>
    void Apply(World world, SimCommand command)
    {
        switch (command)
        {
            case AddPenCommand a when IsDesk(world, a.Desk) && Reachable(world, a.Desk, a.Cage): Board.AddPen(a.Desk, a.Cage); break;
            case RemovePenCommand r: Board.RemovePen(r.Desk, r.Cage); break;
            case RenamePenCommand n when PenOf(n.Desk, n.Cage) is { } pen: NameCage(world, pen, n.Name); break;
            case SetHoursCommand h when PenOf(h.Desk, h.Cage) is { } pen: OverseerBoard.SetHours(pen, h.Start, h.Stop); break;
            case SetWorkCommand w when PenOf(w.Desk, w.Cage) is { } pen: SetWork(world, w.Desk, pen, w.Site); break;
            case SetAutoWorkCommand a when PenOf(a.Desk, a.Cage) is { } pen: SetAutoWork(world, a.Desk, pen, a.Sites, a.BySkill); break;
            case SlaveWorkCommand s when Workplaces.Is(world, data, s.Site): SlaveWork(world, s.Site, s.Enable); break;
            case SetRationCommand f when PenOf(f.Desk, f.Cage) is { } pen: OverseerBoard.SetRation(pen, f.Ration); break;
            case SetFollowsCommand c when PenOf(c.Desk, c.Cage) is { } pen: pen.Follows = c.Follows; break;
            case SetCaravanCommand c when PenOf(c.Desk, c.Cage) is { } pen && Enum.IsDefined(c.Kind): pen.Caravan = c.Kind; break;
            case SetTownCommand t when IsDesk(world, t.Desk) && Missions.Deals(t.Mission): SetTown(Board.Of(t.Desk), t.Mission, t.Town); break;
            case SetIronsCommand c when PenOf(c.Desk, c.Cage) is { } pen: pen.Irons = c.Irons; break;
            case PoleCommand p: _poles.Pole(world, Board, p.Site, Reservations.Of(world, Board)); break;
            case AssignSlavesCommand a: _caravan.Assign(world, a.Overseer, a.Site); break;
            case UnpoleCommand u: _poles.Unpole(world, Board, u.Site); break;
            case AssignOverseerCommand o when IsDesk(world, o.Desk): OverseerJob.Assign(world, o.Desk, world.Players.SeatOf(o)?.Selection, o.Type); break;
            case StartTripCommand t: Missions.StartNow(world, Board, t.Overseer); break;
            case TakeOfferedJobCommand j: OfferedJobs.Apply(world, j); break;
            case ReturnToCageCommand r: HomeCages.Return(world, Board, r); break;
        }
    }

    /// <summary>
    /// Names a pen's cage: the game's own name of the cage's building (<see cref="RenameSite"/>), the one its panel, the desk and other mods show.
    /// </summary>
    static void NameCage(World world, Pen pen, string name)
    {
        if (world.Fixtures.Find(pen.Cage) is not { } cage) return;

        world.Commands.Enqueue(new RenameSite(cage.Building, name) { Tick = world.Tick });
        pen.Name = "";
    }

    /// <summary>
    /// Sets the primary work, when it is a workplace in the desk's base (<see cref="BaseReach(World, Vector3)"/>; or none); it leaves the auto-work
    /// list.
    /// </summary>
    void SetWork(World world, string desk, Pen pen, string? site)
    {
        if (site is not null && !InBase(world, desk).Contains(site)) return;

        pen.Primary = site;
        if (site is not null) pen.Auto.Remove(site);
    }

    /// <summary>
    /// Picks the town for a desk's dealing mission (none: the default).
    /// </summary>
    static void SetTown(Desk desk, Mission mission, string? town)
    {
        if (town is { Length: > 0 }) desk.Towns[mission] = town;
        else desk.Towns.Remove(mission);
    }

    /// <summary>
    /// Sets the auto-work list to the workplaces of <paramref name="sites"/> in the desk's base, in order.
    /// </summary>
    void SetAutoWork(World world, string desk, Pen pen, IReadOnlyList<string> sites, bool bySkill)
    {
        var near = InBase(world, desk).ToHashSet(StringComparer.Ordinal);
        pen.SetAuto(sites.Where(near.Contains));
        pen.BySkill = bySkill;
    }

    /// <summary>
    /// Enable or Disable Slave Work on a workplace: adds it to the end of the auto-work list of every pen of a desk whose base it is in (not one
    /// whose primary work it is), or takes it off every such list.
    /// </summary>
    void SlaveWork(World world, string site, bool enable)
    {
        int owner = world.Buildings.Find(site)?.Owner ?? -1;
        foreach (var desk in Board.Desks.Values)
        {
            if (world.Buildings.Find(desk.Site)?.Owner != owner || !InBase(world, desk.Site).Contains(site)) continue;

            foreach (var pen in desk.Pens)
            {
                if (!enable) pen.Auto.Remove(site);
                else if (pen.Primary != site && !pen.Auto.Contains(site) && pen.Auto.Count < Pen.MaxAuto) pen.Auto.Add(site);
            }
        }
    }

    /// <summary>
    /// The workplaces in a desk's base (<see cref="BaseReach(World, Vector3)"/>).
    /// </summary>
    List<string> InBase(World world, string desk)
    {
        var at = DeskAt(world, desk);
        return Workplaces.Near(world, data, at, BaseReach(world, at), Missions.FactionOf(world, desk));
    }

    /// <summary>
    /// Whether a site is a desk of a faction a human plays.
    /// </summary>
    static bool IsDesk(World world, string site) =>
        world.Buildings.Find(site) is { Record: DeskRecords.Desk, Destroyed: false } b && Played.Faction(world, b.Owner);

    /// <summary>
    /// Whether a cage is the player's and in the desk's base (<see cref="BaseReach(World, Vector3)"/>).
    /// </summary>
    static bool Reachable(World world, string desk, string cage)
    {
        var at = DeskAt(world, desk);
        return Cages.Near(world, at, BaseReach(world, at), Missions.FactionOf(world, desk)).Contains(cage);
    }

    /// <summary>
    /// Where a desk stands.
    /// </summary>
    static Vector3 DeskAt(World world, string desk) => world.Buildings.Find(desk)?.Position ?? Vector3.Zero;

    /// <summary>
    /// A desk's pen of a cage, if any.
    /// </summary>
    Pen? PenOf(string desk, string cage) => Board.Desks.TryGetValue(desk, out var d) ? d.PenOf(cage) : null;

    #endregion
}
