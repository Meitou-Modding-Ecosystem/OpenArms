using System.Collections.Frozen;
using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using OpenArms.Slavery;

namespace OpenArms.Captivity;

/// <summary>
/// Playing as a slave (docs/open-arms.md "Playing as a slave"): finds the player characters a faction enslaves and walks each through its story,
/// from capture to the cage, the first day, the road to Eyesocket or Rebirth and the daily work, with standing, earned freedom, scrounging, bribes,
/// fellow slaves and the revolt along the way. Saved with the game.
/// </summary>
public sealed class CaptivitySystem : IPausedCommandHandler, IModSaveData, IExperienceFilter, IKnockoutObserver, ICombatHitObserver,
    ICombatEngageFilter, IChooserOwner, IGoalDesireFilter
{
    #region State

    /// <summary>
    /// Game hours between steps: about a second.
    /// </summary>
    public const double StepHours = 0.01;

    /// <summary>
    /// The longest step's worth of work counted at once, in game hours (after a pause or a load).
    /// </summary>
    public const double MaxStep = 0.25;

    /// <summary>
    /// Game hours between looks for newly enslaved player characters: about 5 seconds.
    /// </summary>
    public const double FindHours = 0.05;

    /// <summary>
    /// How near a guard catches a slave sneaking or at a lock: 20 m.
    /// </summary>
    public const float CatchReach = 200;

    /// <summary>
    /// The mod's id.
    /// </summary>
    readonly string _modId;

    /// <summary>
    /// The player's cages kept for a pen's slave who is out.
    /// </summary>
    readonly Func<IReadOnlySet<string>> _reserved;

    /// <summary>
    /// The population data.
    /// </summary>
    readonly PopulationData _population;

    /// <summary>
    /// What the steps share.
    /// </summary>
    readonly CaptivityCrew _crew = new();

    /// <summary>
    /// The orders playing as a slave gave, so a slave walking where its guards sent it obeys.
    /// </summary>
    readonly CaptivityOrders _orders = new();

    /// <summary>
    /// The guards' squads.
    /// </summary>
    readonly Guards _guards = new();

    /// <summary>
    /// The first day.
    /// </summary>
    readonly FirstDay _firstDay;

    /// <summary>
    /// The road.
    /// </summary>
    readonly Escort _escort;

    /// <summary>
    /// The daily work.
    /// </summary>
    readonly DailyWork _daily;

    /// <summary>
    /// Earned freedom.
    /// </summary>
    readonly Freedom _freedom;

    /// <summary>
    /// Searches.
    /// </summary>
    readonly Scrounging _scrounging;

    /// <summary>
    /// Bribes.
    /// </summary>
    readonly Bribery _bribery;

    /// <summary>
    /// Fellow slaves.
    /// </summary>
    readonly Fellows _fellows;

    /// <summary>
    /// The revolts.
    /// </summary>
    readonly Revolt _revolt = new();

    /// <summary>
    /// The slaves who escaped with the player.
    /// </summary>
    readonly Runaways _runaways = new();

    /// <summary>
    /// The backup that keeps the captives obeying.
    /// </summary>
    readonly Obedience _obedience = new();

    /// <summary>
    /// The guards' rounds past the cells.
    /// </summary>
    readonly CageRounds _rounds = new();

    /// <summary>
    /// The captives' minders.
    /// </summary>
    readonly Minder _minder = new();

    /// <summary>
    /// The warning before an escape.
    /// </summary>
    readonly EscapeWarning _warning;

    /// <summary>
    /// The game hour of the last step; NaN before the first.
    /// </summary>
    double _last = double.NaN;

    /// <summary>
    /// The game hour of the last look for newly enslaved player characters.
    /// </summary>
    double _lastFind = double.NegativeInfinity;

    /// <summary>
    /// The game hour each captive was last caught at something, so one act counts once an hour.
    /// </summary>
    readonly Dictionary<ulong, double> _caught = [];

    /// <summary>
    /// The players who struck one of their owner's people since the last step.
    /// </summary>
    readonly List<CharacterId> _strikes = [];

    /// <summary>
    /// The messages and log of standing changes.
    /// </summary>
    readonly StandingNotes _notes = new();

    /// <summary>
    /// No bounty for fighting back while the owners punish.
    /// </summary>
    readonly Punishment _punishment = new();

    /// <summary>
    /// Slaves who began out of a cell, walked to one (docs/open-arms.md "The start").
    /// </summary>
    readonly SlaveStart _start = new();

    /// <summary>
    /// The start slaves of this step.
    /// </summary>
    readonly List<CharacterId> _starting = [];

    /// <summary>
    /// What the interface reads, replaced whole.
    /// </summary>
    volatile CaptivityView _view = CaptivityView.Empty;

    /// <summary>
    /// The captives in a lesson now, read by the experience filter on any thread.
    /// </summary>
    volatile FrozenSet<CharacterId> _lessons = FrozenSet<CharacterId>.Empty;

    /// <summary>
    /// The captives by character with their owner's index, read by the hit observer.
    /// </summary>
    volatile FrozenDictionary<CharacterId, int> _owners = FrozenDictionary<CharacterId, int>.Empty;

    /// <summary>
    /// The members of every escort out on the road with a captive, for the desire filter on any thread.
    /// </summary>
    volatile FrozenSet<CharacterId> _escorting = FrozenSet<CharacterId>.Empty;

    /// <summary>
    /// The system over a world.
    /// </summary>
    /// <param name="modId">The mod's id, for platoon tags.</param>
    /// <param name="population">The population data.</param>
    /// <param name="finds">The records a search finds and a slave gives.</param>
    /// <param name="reserved">The player's cages kept for a pen's slave who is out.</param>
    public CaptivitySystem(string modId, PopulationData population, Finds finds, Func<IReadOnlySet<string>>? reserved = null)
    {
        _reserved = reserved ?? (() => new HashSet<string>());
        _modId = modId;
        _population = population;
        _firstDay = new FirstDay(_crew);
        _escort = new Escort(_crew);
        _daily = new DailyWork(_crew);
        _freedom = new Freedom(_crew);
        _scrounging = new Scrounging(finds);
        _bribery = new Bribery(finds);
        _fellows = new Fellows(_crew, finds);
        _warning = new EscapeWarning(_crew);
    }

    /// <summary>
    /// The book of enslaved player characters.
    /// </summary>
    public CaptivityBook Book { get; } = new();

    /// <summary>
    /// What the interface reads.
    /// </summary>
    public CaptivityView View => _view;

    public void Write(Stream stream) => Book.Write(stream);

    public void Read(Stream stream) => Book.Read(stream);

    #endregion

    #region Ticking

    /// <summary>
    /// The lines due every tick; every <see cref="StepHours"/> a step of each captive, the runaways and the guards.
    /// </summary>
    public void SlowWorld(World world)
    {
        var cw = new CaptiveWorld(world, _population, _modId) { Reserved = _reserved(), Orders = _orders };
        _crew.Speak(cw);
        if (!double.IsNaN(_last) && world.GameHours - _last < StepHours) return;

        double step = double.IsNaN(_last) ? 0 : Math.Min(world.GameHours - _last, MaxStep);
        _last = world.GameHours;
        if (world.GameHours - _lastFind >= FindHours || world.GameHours < _lastFind) Find(cw);
        _starting.Clear();
        foreach (var (id, captive) in Book.Captives.ToList())
        {
            Step(cw, id, captive, step);
            if (Book.Captives.ContainsKey(id)) _notes.Post(cw, id, captive, cw.ByLasting(id)?.Cold.Name ?? "");
        }

        _start.Publish(_starting);
        _revolt.EndStep();
        _strikes.Clear();
        _runaways.Step(cw, Book.Runaways);
        _guards.Release(cw, Needed(cw));
        Publish(cw);
    }

    /// <summary>
    /// Takes into the book each player character a faction enslaved since the last step, and puts the slaver's irons on it.
    /// </summary>
    void Find(CaptiveWorld cw)
    {
        _lastFind = cw.Now;
        foreach (var found in cw.All().Where(f => f.Cold is { IsPlayer: true, SlaveState: CaptiveWorld.SlaveState }).ToList())
        {
            ulong id = cw.Lasting(found.Id);
            if (Book.Captives.ContainsKey(id)) continue;

            Book.Take(id, cw.FactionId(found.Cold.SlaveOwner), cw.Now);
            Gear.Captured(cw, id, found);
        }
    }

    /// <summary>
    /// One captive's step: out of the book once free or dead; else its standing, its stage and what goes on round it.
    /// </summary>
    void Step(CaptiveWorld cw, ulong id, PlayerCaptive captive, double hours)
    {
        if (cw.ByLasting(id) is not { Cold.SlaveState: > 0 } who)
        {
            Forget(id);
            return;
        }

        var held = new Held(id, captive, who, OwnerOf(cw, captive, who.Cold));
        _punishment.Step(cw, held, _crew.Chased(id));
        if (_start.Step(cw, held, _strikes.Contains(who.Id)))
        {
            _starting.Add(who.Id);
            return;
        }

        if (_strikes.Contains(who.Id)) CaptivityBook.Disgraced(captive, StandingWhy.StruckGuard);
        if (Escapee(who.Cold.SlaveState) && !captive.Escaped && !_crew.Chased(id))
        {
            _warning.Tagged(cw, held, Obedience.Master(cw, held, Master(cw, held)), _scrounging.Searching(id));
        }

        if (Escapee(who.Cold.SlaveState))
        {
            Escaping(cw, held);
            _obedience.Step(cw, held, Obedience.Master(cw, held, Master(cw, held)), _crew.Chased(held.Id));
            return;
        }

        if (captive.Escaped && _escort.Taken(cw, held)) return;
        if (captive.Escaped) Recaptured(cw, held);
        if (_crew.Returning(cw, held)) return;

        Standing(cw, held, hours);
        Stage(cw, held);
        Around(cw, held);
    }

    /// <summary>
    /// Whether the game holds a captive for escaped: an escaping slave (2), or one the game let lie low to an ex-slave (3) after 12 hours since its
    /// escape stamp, which a chase or a carry back still under way outlasted. Taken for recaptured, an ex-slave stayed chased with no step to end it.
    /// </summary>
    public static bool Escapee(byte slaveState) => slaveState >= CaptiveWorld.Escaping;

    /// <summary>
    /// The owner: the book's, unless the game handed the slave to another faction, which starts its standing again.
    /// </summary>
    static int OwnerOf(CaptiveWorld cw, PlayerCaptive captive, CharacterCold c)
    {
        int owner = cw.Faction(captive.Owner);
        if (c.SlaveOwner < 0 || c.SlaveOwner == owner || captive.Escaped) return owner;

        CaptivityBook.Sold(captive, cw.FactionId(c.SlaveOwner));
        if (captive.Stage != Captivity.Stage.Travelling) CaptivityBook.Enter(captive, Captivity.Stage.Captured, cw.Now);
        return c.SlaveOwner;
    }

    /// <summary>
    /// A captive out of the book.
    /// </summary>
    void Forget(ulong id)
    {
        Book.Captives.Remove(id);
        _start.Forget(id);
        _crew.Forget(id);
        _scrounging.Forget(id);
        _caught.Remove(id);
        _obedience.Forget(id);
        _minder.Forget(id);
        _warning.Forget(id);
        _notes.Forget(id);
        _punishment.Forget(id);
    }

    /// <summary>
    /// An escaping captive: chased down by its guards when it broke the leash, else on its own; its revolt goes on.
    /// </summary>
    void Escaping(CaptiveWorld cw, Held held)
    {
        held.Captive.Escaped = true;
        _scrounging.Forget(held.Id);
        if (_crew.Chased(held.Id)) _crew.Pursue(cw, held, Master(cw, held), OnRoad(held));
        _revolt.Step(cw, held, Book.Runaways);
    }

    /// <summary>
    /// The game took an escaped captive back: its standing is gone (unless it was only loose because its escort fell), and unless it was at its daily work its story starts again from the cage.
    /// </summary>
    static void Recaptured(CaptiveWorld cw, Held held)
    {
        held.Captive.Escaped = false;
        if (Disgraces(held.Captive.Lost)) CaptivityBook.Disgraced(held.Captive);
        held.Captive.Lost = false;
        if (held.Captive.Stage != Captivity.Stage.Working) CaptivityBook.Enter(held.Captive, Captivity.Stage.Captured, cw.Now);
    }

    /// <summary>
    /// Whether taking a loose captive back costs its standing: not when it was loose only because its escort fell (<see cref="PlayerCaptive.Lost"/>),
    /// which the slave did nothing for.
    /// </summary>
    public static bool Disgraces(bool lost) => !lost;

    #endregion

    #region Standing

    /// <summary>
    /// A day without trouble, an hour's work, and being caught sneaking or at a lock near a guard, who stops a slave at a lock.
    /// </summary>
    void Standing(CaptiveWorld cw, Held held, double hours)
    {
        CaptivityBook.CountDay(held.Captive, cw.Today);
        if (AtWork(cw, held)) CaptivityBook.Worked(held.Captive, hours);
        if (!Sly(held.Who.Cold) || cw.Witness(cw.Guards(held.Owner, held.Who.At, CatchReach), held.Who) is not { } guard) return;

        if (CageRounds.AtLock(held.Who.Cold.Running?.Row)) CageRounds.Stop(cw, held, guard);
        if (cw.Now - _caught.GetValueOrDefault(held.Id, double.NegativeInfinity) < 1) return;

        _caught[held.Id] = cw.Now;
        CaptivityBook.Caught(held.Captive);
    }

    /// <summary>
    /// Whether a captive is at work: working a machine, or out at the day's work under guard in work hours, at its machine or on the rubbish round.
    /// Counted by the machine's work alone, a farm, a well, a dig and the rubbish round never counted (they don't set it).
    /// </summary>
    bool AtWork(CaptiveWorld cw, Held held)
    {
        var c = held.Who.Cold;
        bool sent = held.Captive.Stage is (Captivity.Stage.FirstDay or Captivity.Stage.Working) && Out(held) && !_crew.OutingOf(held.Id).Returning;
        float? fromMachine = SentTo(cw, held) is { } machine ? Vector3.Distance(machine, held.Who.At) : null;
        return Works(c.Operating, sent && CaptivityRules.WorkHours(cw.HourOfDay), CaptiveWorld.Down(c) || c.IsImprisoned, fromMachine);
    }

    /// <summary>
    /// Whether a captive is at work, from whether it works a machine, is out at the day's work in work hours, is down or caged, and how far it stands
    /// from the machine it was sent to (null: the rubbish round).
    /// </summary>
    public static bool Works(bool operating, bool sent, bool downOrCaged, float? fromMachine) =>
        operating || sent && !downOrCaged && (fromMachine is not { } off || off <= CaptiveWork.NodeReach);

    /// <summary>
    /// Whether a slave is up to something a guard would punish: sneaking, or at a lock.
    /// </summary>
    static bool Sly(CharacterCold c) => (c.Orders & CharacterOrders.Sneak) != 0 || CageRounds.AtLock(c.Running?.Row);

    #endregion

    #region Stages

    /// <summary>
    /// Whether the captive is on the road with its escort.
    /// </summary>
    bool OnRoad(Held held) => held.Captive.Stage == Captivity.Stage.Travelling && _escort.Here(held.Id) && !held.Who.Cold.IsImprisoned;

    /// <summary>
    /// The step of the captive's stage.
    /// </summary>
    void Stage(CaptiveWorld cw, Held held)
    {
        var captive = held.Captive;
        if (CaptivityRules.Rationed(captive.Stage)) _crew.Ration(cw, held);

        switch (captive.Stage)
        {
            case Captivity.Stage.Captured: Caged(cw, held); break;
            case Captivity.Stage.Caged when Morning(cw, held): _firstDay.Start(cw, held); break;
            case Captivity.Stage.FirstDay: _firstDay.Step(cw, held); break;
            case Captivity.Stage.Waiting when Morning(cw, held): _escort.Start(cw, held); break;
            case Captivity.Stage.Caged or Captivity.Stage.Waiting: Recage(cw, held); break;
            case Captivity.Stage.Travelling when !_escort.Step(cw, held): Unescorted(cw, held); break;
            case Captivity.Stage.Working: _daily.Step(cw, held); break;
        }
    }

    /// <summary>
    /// Whether the first roll call since the captive's stage began has come, it is still morning (<see cref="CaptivityRules.StartHours"/>) and
    /// it is awake for it.
    /// </summary>
    static bool Morning(CaptiveWorld cw, Held held) =>
        CaptivityRules.Reached(held.Captive.Since, cw.Now, CaptivityRules.RollCallHour) && CaptivityRules.StartHours(cw.HourOfDay)
        && !CaptiveWorld.Down(held.Who.Cold);

    /// <summary>
    /// The captive in a cage for the first time at a place: the place is noted and its guards come.
    /// </summary>
    static void Caged(CaptiveWorld cw, Held held)
    {
        if (cw.CageOf(held.Who.Cold) is not { } cage) return;

        var captive = held.Captive;
        captive.Place = cage.Position;
        captive.Cage = cage.Id;
        captive.Town = cw.TownOf(cage) >= 0 ? cw.TownOf(cage) : cw.NearestTown(cage.Position);
        Guards.Reinforce(cw, captive, held.Owner);
        CaptivityBook.Enter(captive, Captivity.Stage.Caged, cw.Now);
    }

    /// <summary>
    /// A captive between roll calls led out of its cell by the game's own slave work (its master's Gather slaves, its Follow slavemaster): put back.
    /// Following a roaming squad of its master's out of the camp at night, it was knocked out kilometres off with nobody of Open Arms' about.
    /// </summary>
    void Recage(CaptiveWorld cw, Held held)
    {
        HoldCage(cw, held);
        var c = held.Who.Cold;
        if (!LedOut(c.IsImprisoned, CaptiveWorld.Down(c) || !c.CarriedBy.IsNone, c.Running?.Row, c.Running?.Source)) return;
        if (_crew.SpeechOf(held.Id).Busy) return;

        FirstDay.CagePlayer(cw, held);
    }

    /// <summary>
    /// How far from a captive's cell its owner's people are kept off gathering it, in world units (300 m): the game's gatherers take a cage within a
    /// zone of where they stand.
    /// </summary>
    public const float GatherReach = 3000;

    /// <summary>
    /// How long each hold on the cell lasts, in real seconds; renewed every step while the captive waits in it.
    /// </summary>
    public const float HoldSeconds = 30;

    /// <summary>
    /// Keeps the owner's people off gathering a captive between roll calls: its cell is on each one's give-up list (the game's own, which its
    /// gatherers skip), renewed every step. The game's Gather slaves let it out to follow its master, Open Arms put it straight back, and in a
    /// busy camp its door flapped dozens of times an hour.
    /// </summary>
    static void HoldCage(CaptiveWorld cw, Held held)
    {
        if (string.IsNullOrEmpty(held.Captive.Cage)) return;

        long until = HoldUntil(cw.World.Tick, cw.World.TickSeconds);
        foreach (var guard in cw.Guards(held.Owner, held.Captive.Place, GatherReach)) guard.Cold.NoteUnreachable(held.Captive.Cage, until);
    }

    /// <summary>
    /// The tick a hold made at <paramref name="tick"/> runs out, <see cref="HoldSeconds"/> on.
    /// </summary>
    public static long HoldUntil(long tick, float tickSeconds) => tick + (long)MathF.Ceiling(HoldSeconds / tickSeconds);

    /// <summary>
    /// Whether a captive is out of its cell on the game's own slave work: not in a cell, on its feet and not carried, following its slavemaster (row
    /// 171), not by a player's order.
    /// </summary>
    public static bool LedOut(bool caged, bool downOrCarried, TaskType? row, TaskSource? source) =>
        !caged && !downOrCarried && row == TaskType.FollowSlavemaster && source != TaskSource.Order;

    /// <summary>
    /// The escort is gone from the road: a captive already in a cell (carried to one by the game) starts again from that cage, any other is loose.
    /// </summary>
    void Unescorted(CaptiveWorld cw, Held held)
    {
        if (Recaged(held.Who.Cold.IsImprisoned))
        {
            _crew.EndOuting(held.Id);
            CaptivityBook.Enter(held.Captive, Captivity.Stage.Captured, cw.Now);
            return;
        }

        Loose(cw, held);
    }

    /// <summary>
    /// Whether a captive whose escort is gone is taken as caged where it is rather than loose: it is in a cell. Tagged loose there, it was "caught
    /// running" when the game took it back, having done nothing.
    /// </summary>
    public static bool Recaged(bool imprisoned) => imprisoned;

    /// <summary>
    /// The escort fell on the road: the player is loose in its irons, through no act of its own (<see cref="PlayerCaptive.Lost"/>).
    /// </summary>
    void Loose(CaptiveWorld cw, Held held)
    {
        FixtureRegistry.TagEscaped(cw.World, held.Who.Cold);
        held.Captive.Escaped = true;
        held.Captive.Lost = true;
        cw.Halt(held.Who);
        _crew.EndOuting(held.Id);
    }

    /// <summary>
    /// Whether the captive is out under guard, so the leash holds.
    /// </summary>
    bool Out(Held held) => held.Captive.Stage switch
    {
        Captivity.Stage.FirstDay => FirstDay.Out(held),
        Captivity.Stage.Working => _daily.Out(held),
        Captivity.Stage.Travelling => !held.Who.Cold.IsImprisoned && _crew.OutingOf(held.Id).Opened,
        _ => false,
    };

    /// <summary>
    /// Where the guards sent a captive out at its work: the machine of its first day's dig or its daily work; null on the road, on the rubbish
    /// round and with no work.
    /// </summary>
    Vector3? SentTo(CaptiveWorld cw, Held held) =>
        held.Captive.Stage is Captivity.Stage.FirstDay or Captivity.Stage.Working
        && _crew.OutingOf(held.Id).Site is { } site && cw.World.Machines.Find(site) is { } machine ? machine.Position : null;

    #endregion

    #region Around

    /// <summary>
    /// What goes on round a captive whatever its stage: the end of a warning, its minder, its master squad and its job, its place's guards and gear, the leash, the bought
    /// unlocks, the master sent for, a search and its revolt.
    /// </summary>
    void Around(CaptiveWorld cw, Held held)
    {
        if (held.Who.Cold.SlaveState != CaptiveWorld.SlaveState) return;

        bool atPlace = held.Captive.Stage is not (Captivity.Stage.Captured or Captivity.Stage.Travelling);
        bool outside = Out(held);
        bool searching = _scrounging.Searching(held.Id);
        _warning.Step(cw, held, searching);
        if (held.Who.Cold.SlaveState != CaptiveWorld.SlaveState) return;

        _minder.Step(cw, held, _warning, searching);
        _obedience.Step(cw, held, Obey(cw, held), chased: false);
        SlaveOwners.Keep(cw.World, held.Who.Id, Minder.OwnerFor(cw, held) ?? _escort.OwnerFor(cw, held));
        if (atPlace) Place(cw, held, outside);
        if (outside) _crew.Leash(cw, held, SentTo(cw, held));

        Bribery.Night(cw, held);
        _freedom.Step(cw, held);
        _scrounging.Step(cw, held);
        _revolt.Step(cw, held, Book.Runaways);
    }

    /// <summary>
    /// The place's bribable guards, its guards near their post and one on its round past the cell while the slaves are in, the gear stored, and the
    /// irons locked again at roll call.
    /// </summary>
    void Place(CaptiveWorld cw, Held held, bool outside)
    {
        Guards.PickBribable(cw, held.Captive, Guards.At(cw, held.Captive, held.Owner));
        Gear.Store(cw, held.Id, held.Captive, held.Owner);
        if (!outside) _rounds.Step(cw, held);
        if (CaptivityRules.WorkHours(cw.HourOfDay) && !CaptivityRules.UnlockDue(held.Captive.UnlockDay, cw.Now)) Bribery.Relock(held.Who);
    }

    /// <summary>
    /// The guard squad becomes the slave's master squad, so the game measures its escape from the guards (its escort on the road); with none, it keeps
    /// a master that leads, else the owner's nearest squad does (<see cref="Obedience.Master"/>). Returns the master, -1 for none.
    /// </summary>
    int Obey(CaptiveWorld cw, Held held)
    {
        int squad = Obedience.Master(cw, held, Master(cw, held));
        if (squad >= 0 && held.Who.Cold.SlaveMaster != squad) FixtureRegistry.Enslave(cw.World, held.Who.Cold, held.Owner, squad);
        return squad;
    }

    /// <summary>
    /// The squad the captive answers to: its escort on the road, else its place's guards; -1 for none. Out of a cell the minder is its owner
    /// character (<see cref="Minder.OwnerFor"/>); on a game without owner characters the minder's squad is its master instead.
    /// </summary>
    int Master(CaptiveWorld cw, Held held) => CaptivityRules.MasterOf(held.Captive.Stage, Guards.SquadOf(cw, Guards.EscortTag(held.Id)),
        Minder.SquadOf(cw, held), Guards.SquadOf(cw, Guards.Tag(held.Captive.Place)), SlaveOwners.Available, _escort.Here(held.Id));

    /// <summary>
    /// The tags of the squads still needed: each place holding a player character (until its escort has come for it), each escort on the road, and
    /// each captive's minder.
    /// </summary>
    HashSet<string> Needed(CaptiveWorld cw)
    {
        var needed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (id, captive) in Book.Captives)
        {
            if (captive.Escaped && !_crew.Chased(id)) continue;
            if (Minder.Needed(captive.Stage)) needed.Add(Minder.Tag(id));
            if (captive.Stage == Captivity.Stage.Travelling) needed.Add(Guards.EscortTag(id));
            if (captive.Stage == Captivity.Stage.Travelling && _escort.Here(id)) continue;
            if (captive.Stage != Captivity.Stage.Captured) needed.Add(Guards.Tag(captive.Place));
        }

        return needed;
    }

    #endregion

    #region Commands

    /// <summary>
    /// The player's choices: questions, bribes, the master, searches, fellow slaves and runaways.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        var cw = new CaptiveWorld(world, _population, _modId) { Reserved = _reserved(), Orders = _orders };
        bool any = false;
        foreach (var command in commands)
        {
            if (command is TakeRunawayCommand take) any |= _runaways.Join(cw, Book.Runaways, take.Slave, take.Player);
            else if (Player(command) is { } player && HeldOf(cw, player) is { } held) any |= Apply(cw, held, command);
        }

        if (any) Publish(cw);
    }

    /// <summary>
    /// The player character a command is from, or null for none of ours.
    /// </summary>
    static CharacterId? Player(SimCommand command) => command switch
    {
        AskGuardCommand c => c.Player,
        BribeCommand c => c.Player,
        AskMasterCommand c => c.Player,
        ThankMasterCommand c => c.Player,
        ScroungeCommand c => c.Player,
        TalkSlaveCommand c => c.Player,
        WhisperCommand c => c.Player,
        SetHourCommand c => c.Player,
        _ => null,
    };

    /// <summary>
    /// The enslaved player character a command speaks for, or null.
    /// </summary>
    Held? HeldOf(CaptiveWorld cw, CharacterId player)
    {
        if (cw.Resolve(player) is not { Cold.SlaveState: CaptiveWorld.SlaveState } who) return null;
        if (!Book.Captives.TryGetValue(cw.Lasting(player), out var captive)) return null;

        return new Held(cw.Lasting(player), captive, who, cw.Faction(captive.Owner));
    }

    /// <summary>
    /// Carries out one choice; false when it did nothing.
    /// </summary>
    bool Apply(CaptiveWorld cw, Held held, SimCommand command)
    {
        switch (command)
        {
            case AskGuardCommand c when Guard(cw, held, c.Guard) is { } guard: Bribery.Ask(cw, held, guard, c.Question); return true;
            case BribeCommand c when Guard(cw, held, c.Guard) is { } guard: _bribery.Offer(cw, held, guard, c.Unlock); return true;
            case AskMasterCommand c when Guard(cw, held, c.Guard) is { } guard: _freedom.Ask(cw, held, guard); return true;
            case ThankMasterCommand c when Summoned(cw, held, c.Master) is { } master: _freedom.Free(cw, held, master); return true;
            case ScroungeCommand c: _scrounging.Start(cw, held, c.Container); return true;
            case TalkSlaveCommand c when Fellow(cw, held, c.Slave) is { } slave: _fellows.Talk(cw, held, slave); return true;
            case WhisperCommand c when Fellow(cw, held, c.Slave) is { } slave: _fellows.Whisper(cw, held, slave); return true;
            case SetHourCommand c when Fellow(cw, held, c.Slave) is { } slave: _fellows.SetHour(cw, held, slave, c.Choice); return true;
            default: return false;
        }
    }

    /// <summary>
    /// One of the owner's free people, or null.
    /// </summary>
    static Found? Guard(CaptiveWorld cw, Held held, CharacterId id) =>
        cw.Resolve(id) is { Cold: { SlaveState: 0, IsPlayer: false } c } guard && c.Faction == held.Owner ? guard : null;

    /// <summary>
    /// The master sent for, or null.
    /// </summary>
    static Found? Summoned(CaptiveWorld cw, Held held, CharacterId id) =>
        held.Captive.Summoned && cw.Resolve(id) is { } master && cw.Lasting(id) == held.Captive.Master ? master : null;

    /// <summary>
    /// One of the owner's other slaves, or null.
    /// </summary>
    static Found? Fellow(CaptiveWorld cw, Held held, CharacterId id) =>
        cw.Resolve(id) is { Cold: { IsPlayer: false, SlaveState: > 0 } c } slave && c.SlaveOwner == held.Owner ? slave : null;

    #endregion

    #region Observers

    /// <summary>
    /// Lockpicking and stealth train twice as fast in a lesson.
    /// </summary>
    public float Gain(World world, in ExperienceGain gain) =>
        Fellows.Taught(gain.Skill) && _lessons.Contains(gain.Character) ? gain.Amount * Fellows.LessonExperience : gain.Amount;

    /// <summary>
    /// A guard knocked out may win a revolt.
    /// </summary>
    public void KnockoutChanged(World world, in KnockoutChange change)
    {
        if (change.Unconscious) _revolt.Downed(change.Character);
    }

    /// <summary>
    /// Whether a hit counts as striking one of the owner's people: aimed at one (<paramref name="intended"/>). A swing that reached one by its sweep in a
    /// fight beside the escort cost a slave all its standing.
    /// </summary>
    public static bool Strikes(bool intended, bool ownersPerson) => intended && ownersPerson;

    /// <summary>
    /// A captive striking one of its owner's people on purpose loses its standing.
    /// </summary>
    public void HitResolved(World world, in CombatHit hit)
    {
        if (!_owners.TryGetValue(hit.Attacker, out int owner) || !world.Characters.TryResolveNext(hit.Victim, out int slot)) return;
        if (world.Characters.Cold(slot) is { IsPlayer: false } victim && Strikes(hit.Intended, victim.Faction == owner)) _strikes.Add(hit.Attacker);
    }

    /// <summary>
    /// Nobody starts a fight with a slave who began out of a cell while it is walked to one, and the owner's people none with a captive that is not
    /// escaping (<see cref="CaptivityCrew.Allows"/>), unless the player ordered it.
    /// </summary>
    public bool Allows(World world, in EngageAsk ask) => _start.Allows(ask) && _crew.Allows(world, ask);

    #endregion

    #region Desire filter

    /// <summary>
    /// Registers the desire filter.
    /// </summary>
    public void Register(ChooserRegistry chooser) => chooser.DesireFilter(this);

    /// <summary>
    /// An escort on the road takes up none of the game's own "find a cage and put in" (112), as a goal to pick or the goal it holds: one carried its
    /// downed captive 5 km back to the cell the road began at. Every other desire passes unchanged.
    /// </summary>
    public float Desire(World world, in GoalDesireAsk ask) =>
        CageAsk(ask.Type, ask.Kind, ask.Desire) && _escorting.Contains(ask.Character) ? 0 : ask.Desire;

    /// <summary>
    /// Whether the filter looks at an ask: goal 112 as the scorer weighs it or holds it, with a desire above 0.
    /// </summary>
    public static bool CageAsk(TaskType type, GoalDesireKind kind, float desire) =>
        type == TaskType.FindCageAndPutIn && kind is GoalDesireKind.Goal or GoalDesireKind.HeldScore && desire > 0;

    /// <summary>
    /// The members of the escorts of captives on the road.
    /// </summary>
    FrozenSet<CharacterId> Escorting(CaptiveWorld cw) => Book.Captives
        .Where(c => c.Value.Stage == Captivity.Stage.Travelling)
        .SelectMany(c => Guards.Members(cw, Guards.EscortTag(c.Key)))
        .Select(f => f.Id)
        .ToFrozenSet();

    #endregion

    #region View

    /// <summary>
    /// Publishes what the interface and the observers read.
    /// </summary>
    void Publish(CaptiveWorld cw)
    {
        var captives = new Dictionary<CharacterId, CaptiveView>();
        var spared = new Dictionary<CharacterId, int>();
        foreach (var (id, captive) in Book.Captives)
        {
            if (cw.ByLasting(id) is not { Cold.SlaveState: CaptiveWorld.SlaveState } who) continue;

            var held = new Held(id, captive, who, cw.Faction(captive.Owner));
            captives[who.Id] = ViewOf(cw, held);
            if (_crew.Spared(id, captive, who.Cold)) spared[who.Id] = held.Owner;
        }

        _crew.Spare(spared);

        _view = new CaptivityView(captives, _runaways.Offering(cw));
        _owners = captives.ToFrozenDictionary(c => c.Key, c => c.Value.Owner);
        _escorting = Escorting(cw);
        _lessons = Book.Captives.Where(c => c.Value.LessonUntil > cw.Now)
            .Select(c => cw.ByLasting(c.Key))
            .OfType<Found>()
            .Select(f => f.Id)
            .ToFrozenSet();
    }

    /// <summary>
    /// One captive as the interface reads it.
    /// </summary>
    CaptiveView ViewOf(CaptiveWorld cw, Held held)
    {
        var captive = held.Captive;
        var guards = CaptivityCrew.Watchers(cw, held);
        var slaves = cw.Slaves(held.Owner, held.Who.At, CaptivityRules.GuardReach);
        return new CaptiveView
        {
            Player = held.Who.Id,
            Owner = held.Owner,
            Standing = captive.Standing,
            Stage = captive.Stage,
            HolyNation = cw.IsHolyNation(held.Owner),
            Master = captive.Summoned && cw.ByLasting(captive.Master) is { } m && Vector3.Distance(m.At, held.Who.At) <= Freedom.Reach * 2
                ? m.Id
                : CharacterId.None,
            MayAsk = CaptivityRules.MayAsk(captive.Standing) && !captive.Summoned,
            Bribes = _bribery.Carried(held.Who.Cold),
            Guards = guards.Select(g => g.Id).ToHashSet(),
            Unasked = guards.ToDictionary(g => g.Id, g => CaptivityBook.Unasked(captive, cw.Lasting(g.Id), cw.Today).ToArray()),
            Slaves = slaves.Select(s => s.Id).ToHashSet(),
            Talked = slaves.Where(s => captive.Talked.GetValueOrDefault(cw.Lasting(s.Id), -1) == cw.Today).Select(s => s.Id).ToHashSet(),
            Whispered = slaves.Where(s => Asked(captive, cw.Lasting(s.Id), cw.Today)).Select(s => s.Id).ToHashSet(),
            Agreed = slaves.Where(s => captive.Agreed.Contains(cw.Lasting(s.Id))).Select(s => s.Id).ToHashSet(),
            HourSet = !double.IsNaN(captive.RevoltAt),
            Changes = [.. captive.Changes],
        };
    }

    /// <summary>
    /// Whether a slave was asked to rise today, or agreed.
    /// </summary>
    static bool Asked(PlayerCaptive captive, ulong slave, long today) =>
        captive.Agreed.Contains(slave) || captive.Whispered.GetValueOrDefault(slave, -1) == today;

    #endregion
}
