using System.Collections.Frozen;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using OpenArms.Capturing;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// An overseer's current leg of its rounds: the pen it goes to and what it does there, or the storage it fetches food from (neither: it watches
/// from the desk), and when its work there ends.
/// </summary>
/// <param name="Job">The job's index in the overseer's list.</param>
/// <param name="Cage">The pen's cage, or null to watch.</param>
/// <param name="Action">What it does at the pen.</param>
/// <param name="Point">Where it walks.</param>
/// <param name="Store">The storage it fetches food from on a <see cref="PenAction.Fetch"/> leg.</param>
public sealed record Round(int Job, string? Cage, PenAction Action, Vector3 Point, string? Store = null)
{
    /// <summary>
    /// The game hour its work at the pen ends; NaN while walking.
    /// </summary>
    public double WorkUntil { get; set; } = double.NaN;

    /// <summary>
    /// The game hour it last looked for work while watching; for another leg, the hour the leg began.
    /// </summary>
    public double Looked { get; set; }
}

/// <summary>
/// The overseer job (docs/open-arms.md "Overseer desk"): a player character given it at a desk goes round the desk's pens. In a pen's work hours it
/// unlocks the cage and lets out a slave in locked irons; a slave that stays in, or comes back, it locks in, as well as its Engineering and
/// Dexterity manage (<see cref="LockCheck"/>), working the lock for two seconds.
/// Between rounds it watches from the desk, and a captive within 30 m of it grows calmer. Once an hour it walks past each cage holding a captive and
/// stops one it catches at its locks.
/// </summary>
/// <param name="board">The desks.</param>
/// <param name="pens">The pens of a desk as the world has them now.</param>
/// <param name="leads">Whether a mission leads the desk's overseer now, so it makes no rounds (<see cref="Missions"/>).</param>
/// <param name="population">The running world's population data, to dress a captive in irons.</param>
/// <param name="locking">The lock settings.</param>
/// <param name="quell">Ends a slave's plot or rising, by lasting id (<see cref="Rebellion.RebellionSystem.Quell"/>), when the overseer catches it.</param>
/// <param name="sees">Whether an overseer sees a captive (<see cref="OverseerLookout.Sees"/>); null: it sees every captive in the act.</param>
public sealed class OverseerJob(OverseerBoard board, Func<World, Desk, IReadOnlyList<PenSight>> pens, Func<Desk, bool> leads,
    Func<PopulationData?>? population = null, Func<LockSettings>? locking = null, Func<ulong, bool>? quell = null,
    Func<CharacterId, CharacterId, bool>? sees = null) : IJobSource
{
    #region State

    /// <summary>
    /// The job's type, also its act-out's row.
    /// </summary>
    public static readonly TaskType Type = (TaskType)DeskRecords.OverseerType;

    /// <summary>
    /// The job's name in the jobs panel.
    /// </summary>
    public static readonly string Name = ModText.Mark("Overseer");

    /// <summary>
    /// How near the pen or desk counts as there: 5 m (a walk ends short of a cage's middle).
    /// </summary>
    public const float Reach = 50;

    /// <summary>
    /// How near a storage's middle counts as there: 15 m, since a walk ends at its wall.
    /// </summary>
    public const float StoreReach = 150;

    /// <summary>
    /// How long a walk may take, in game hours, before the overseer gives the leg up and picks again (a place it can't reach).
    /// </summary>
    public const double WalkHours = 1;

    /// <summary>
    /// How long unlocking, locking, feeding or taking food takes, in game hours (about six real seconds).
    /// </summary>
    public const double WorkHours = 0.05;

    /// <summary>
    /// How often a watching overseer looks for work, in game hours.
    /// </summary>
    public const double LookHours = 0.1;

    /// <summary>
    /// Salts of the lock's check and of where its result lands in its range.
    /// </summary>
    const ulong LockSalt = 0x4C6F636B53616665, TermSalt = 0x4C6F636B5465726D;

    /// <summary>
    /// The overseers working a lock now, each with the game hours its work started and ends: what <see cref="LockClip"/> plays.
    /// </summary>
    volatile FrozenDictionary<CharacterId, (double From, double Until)> _locking = FrozenDictionary<CharacterId, (double, double)>.Empty;

    /// <summary>
    /// The overseers working a lock, as of the last step.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, (double From, double Until)> Locking => _locking;

    /// <summary>
    /// Each overseer on its rounds.
    /// </summary>
    readonly Dictionary<CharacterId, Round> _rounds = [];

    /// <summary>
    /// The overseers on their rounds now.
    /// </summary>
    public IReadOnlyCollection<CharacterId> Overseers => _rounds.Keys;

    /// <summary>
    /// The offer on the desk's menu.
    /// </summary>
    public static ModJobOffer Offer() => new(Type, [DeskRecords.Desk], ModText.Mark("Work as: Overseer"), ModJobTakers.People);

    #endregion

    #region Chooser

    /// <summary>
    /// Why the job steps aside for the character's other jobs (the chooser's trace).
    /// </summary>
    public const string NothingToDo = "nothing to oversee";

    /// <summary>
    /// Runs while the job's desk stands and its caravan is not out, and steps aside while no pen needs the overseer and a job below it in the
    /// character's list can run (<see cref="Decide"/>).
    /// </summary>
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (DeskOf(world, slot, k) is not { } desk) return DecisionCheck.No("the desk is gone");
        if (CaravanOut(world, desk)) return DecisionCheck.No("out with the caravan");
        if (leads(desk)) return DecisionCheck.No("out on a mission");

        bool runs = _rounds.TryGetValue(world.Characters.IdOf(slot), out var round) && round.Job == k;
        bool needed = runs && OnLeg(round!) || OnLeg(Next(world, slot, desk, k));
        return Decide(runs, needed, !needed && OtherJobRuns(world, slot, k));
    }

    /// <summary>
    /// The job's answer (docs/open-arms.md "Overseer desk", Rounds): it takes or keeps the character while a pen needs it
    /// (<paramref name="needed"/>) or no other job of its list can run (<paramref name="otherJob"/> false), else steps aside, so the overseer
    /// does its other jobs until there is something to oversee. The chooser walks the list again at every think, and the first job that can run
    /// wins, so an overseer placed above them drops them as soon as a pen needs it.
    /// </summary>
    public static DecisionCheck Decide(bool runs, bool needed, bool otherJob)
    {
        if (!needed && otherJob) return DecisionCheck.No(NothingToDo);

        return runs ? DecisionCheck.Runs : DecisionCheck.Run;
    }

    /// <summary>
    /// Whether a leg goes somewhere to work (a pen's cage or a storage), not to watch from behind the desk.
    /// </summary>
    static bool OnLeg(Round round) => round.Cage is not null || round.Store is not null;

    /// <summary>
    /// Whether a job below <paramref name="k"/> in the character's list can run now (the chooser has passed the ones above).
    /// </summary>
    static bool OtherJobRuns(World world, int slot, int k)
    {
        int count = world.Characters.Cold(slot)?.Jobs.Count ?? 0;
        for (int j = k + 1; j < count; j++)
        {
            if (world.Decisions.JobCheck(world, slot, j).Can) return true;
        }

        return false;
    }

    /// <summary>
    /// Starts the rounds, or takes them up again.
    /// </summary>
    public void Start(World world, int slot, int k)
    {
        if (DeskOf(world, slot, k) is not { } desk) return;

        var who = world.Characters.IdOf(slot);
        var round = _rounds.TryGetValue(who, out var current) && current.Job == k ? current : Next(world, slot, desk, k);
        _rounds[who] = round;
        if (double.IsNaN(round.WorkUntil)) Walk(world, slot, round);
        else Work(world, slot, round);
    }

    /// <summary>
    /// Ends the rounds.
    /// </summary>
    public void Stop(World world, int slot, int k)
    {
        var who = world.Characters.IdOf(slot);
        if (!_rounds.TryGetValue(who, out var round) || round.Job != k) return;

        _rounds.Remove(who);
        TaskStart.Stand(world.Characters, slot);
    }

    /// <summary>
    /// Ends the rounds while the caravan is out and lets the chooser pick again, so the overseer is free to lead.
    /// </summary>
    void Pause(World world, int slot, int k)
    {
        Stop(world, slot, k);
        if (world.Characters.Cold(slot) is { } cold) DecisionSystem.Request(cold);
    }

    #endregion

    #region Rounds

    /// <summary>
    /// Steps every overseer: arrives, works, acts and picks the next leg.
    /// </summary>
    public void Step(World world)
    {
        foreach (var (who, round) in _rounds.ToList())
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || !OnRow(world, slot)) _rounds.Remove(who);
            else if (DeskOf(world, slot, round.Job) is not { } desk) _rounds.Remove(who);
            else if (CaravanOut(world, desk) || leads(desk)) Pause(world, slot, round.Job);
            else StepOne(world, slot, who, desk, round);
        }

        Publish();
    }

    /// <summary>
    /// Keeps <see cref="Locking"/> to the overseers standing at a lock.
    /// </summary>
    void Publish()
    {
        var locking = _rounds
            .Where(e => e.Value.Action == PenAction.Lock && !double.IsNaN(e.Value.WorkUntil))
            .ToDictionary(e => e.Key, e => (e.Value.WorkUntil - LockCheck.Hours, e.Value.WorkUntil));
        if (locking.Count == 0 && _locking.Count == 0) return;

        _locking = locking.ToFrozenDictionary();
    }

    /// <summary>
    /// One overseer's step.
    /// </summary>
    void StepOne(World world, int slot, CharacterId who, Desk desk, Round round)
    {
        if (round.Cage is null && round.Store is null)
        {
            Watch(world, slot, who, desk, round);
            return;
        }

        if (double.IsNaN(round.WorkUntil))
        {
            if (world.GameHours - round.Looked > WalkHours)
            {
                Again(world, slot, who, desk, round.Job);
                return;
            }

            if (!Arrived(world, slot, round.Point, round.Store is null ? Reach : StoreReach)) return;

            round.WorkUntil = world.GameHours + (round.Action == PenAction.Lock ? LockCheck.Hours : WorkHours);
            Work(world, slot, round);
        }

        if (round.Action == PenAction.Lock && Interrupted(world, who))
        {
            Again(world, slot, who, desk, round.Job);
            return;
        }

        if (world.GameHours < round.WorkUntil) return;

        Act(world, slot, desk, round);
        Again(world, slot, who, desk, round.Job);
    }

    /// <summary>
    /// A watching overseer looks for work now and then.
    /// </summary>
    void Watch(World world, int slot, CharacterId who, Desk desk, Round round)
    {
        FaceDesk(world, slot, desk, round);
        if (world.GameHours - round.Looked < LookHours) return;

        round.Looked = world.GameHours;
        var next = Next(world, slot, desk, round.Job);
        if (next.Cage is null && next.Store is null) return;

        _rounds[who] = next;
        Walk(world, slot, next);
    }

    /// <summary>
    /// Turns an overseer standing still behind the desk toward it, so it looks over the ledger.
    /// </summary>
    static void FaceDesk(World world, int slot, Desk desk, Round round)
    {
        if (!Arrived(world, slot, round.Point, Reach) || world.Buildings.Find(desk.Site) is not { } site) return;

        ref var hot = ref world.Characters.Next[slot];
        if (hot.Velocity.X == 0 && hot.Velocity.Z == 0) hot.Yaw = DeskSpot.Facing(hot.Position, site.Position);
    }

    /// <summary>
    /// Picks and starts the next leg.
    /// </summary>
    void Again(World world, int slot, CharacterId who, Desk desk, int job)
    {
        var next = Next(world, slot, desk, job);
        _rounds[who] = next;
        Walk(world, slot, next);
    }

    /// <summary>
    /// The next leg: the first pen with something to do, else the nearest cage of the player's in the base holding a hungry captive
    /// (<see cref="Captives"/>), else the nearest in the desk's reach holding a body (<see cref="Corpses"/>), else watching from behind the desk
    /// (<see cref="DeskSpot"/>). Feeding takes food the overseer carries, else a trip to a storage in the base for it, else waits.
    /// </summary>
    Round Next(World world, int slot, Desk desk, int job)
    {
        var at = world.Buildings.Find(desk.Site)?.Position ?? Vector3.Zero;
        float bases = OverseerSystem.BaseReach(world, at);
        int faction = Missions.FactionOf(world, desk);
        bool carries = world.Characters.Cold(slot) is { } c && Food.Carries(c);
        foreach (var pen in pens(world, desk))
        {
            if (pen.Action == PenAction.None) continue;
            if (pen.Action == PenAction.Shackle)
            {
                if (IronsLeg(world, slot, desk, job, pen) is { } irons) return irons;
                continue;
            }

            if (pen.Action != PenAction.Feed || carries) return Leg(world, job, pen.Pen.Cage, pen.Action, pen.At);
            if (Food.Store(world, at, bases, faction) is { } store) return Fetch(world, job, store);
        }

        if (Captives.Near(world, at, bases, IsPen, faction) is { } hungry)
        {
            if (carries) return Leg(world, job, hungry.Id, PenAction.FeedCaptive, hungry.Position);
            if (Food.Store(world, at, bases, faction) is { } store) return Fetch(world, job, store);
        }

        if (Corpses.Near(world, at, OverseerSystem.DeskReach, faction) is { } cage) return Leg(world, job, cage.Id, PenAction.Corpse, cage.Position);

        return Leg(world, job, null, PenAction.None, DeskSpot.Of(world, desk.Site));
    }

    /// <summary>
    /// The leg for a pen's captive that needs irons: to the cage with an open pair to lock or a fitting pair carried, else to the desk's drawer for
    /// one; null while there is none to be had.
    /// </summary>
    static Round? IronsLeg(World world, int slot, Desk desk, int job, PenSight pen)
    {
        if (pen.Unironed is not { } who || Captive(world, who) is not { } captive || world.Characters.Cold(slot) is not { } overseer) return null;

        return IronsFor(world, desk, overseer, captive) switch
        {
            IronsFrom.Worn or IronsFrom.Relock or IronsFrom.Pack => Leg(world, job, pen.Pen.Cage, PenAction.Shackle, pen.At),
            IronsFrom.Drawer => new Round(job, null, PenAction.FetchIrons, DeskSpot.Of(world, desk.Site), desk.Site) { Looked = world.GameHours },
            IronsFrom.Store when IronsStore(world, desk, NoShoes(captive)) is { } store =>
                new Round(job, null, PenAction.FetchIrons, store.At, store.Site) { Looked = world.GameHours },
            _ => null,
        };
    }

    /// <summary>
    /// Where the irons for a pen's captive come from (<see cref="OverseerBoard.IronsSource"/>): the pair it wears, one the overseer carries that fits
    /// its race (leg irons, or hive irons for a race that wears no shoes), else one in the desk's drawer; none when there is none to be had.
    /// </summary>
    public static IronsFrom IronsFor(World world, Desk desk, CharacterCold? overseer, CharacterCold captive)
    {
        bool noShoes = NoShoes(captive);
        bool inDrawer = CaptureScan.Drawer(world, desk.Site) is { } drawer && Fitting(drawer, noShoes) is not null;
        bool worn = LockSystem.WornShackles(captive) is not null;
        bool carries = overseer is not null && CaptureScan.Fitting(overseer, noShoes) is not null
            || CaptureScan.Fitting(captive, noShoes) is not null;
        bool inStore = !inDrawer && IronsStore(world, desk, noShoes) is not null;
        return OverseerBoard.IronsSource(Relocks(captive), carries, inDrawer, worn, inStore);
    }

    /// <summary>
    /// The nearest storage of the player's in the base (<see cref="OverseerSystem.BaseReach"/> round the desk) holding a pair that fits a race with
    /// or without shoes, and where it stands; null for none.
    /// </summary>
    static (string Site, Vector3 At)? IronsStore(World world, Desk desk, bool noShoes)
    {
        var at = world.Buildings.Find(desk.Site)?.Position ?? Vector3.Zero;
        int faction = Missions.FactionOf(world, desk);
        return Food.Nearest(world, at, OverseerSystem.BaseReach(world, at), grid => Fitting(grid, noShoes) is not null, faction);
    }

    /// <summary>
    /// Whether a captive's race wears no shoes, so only body irons fit it.
    /// </summary>
    static bool NoShoes(CharacterCold captive) => captive.Race?.NoShoes == true;

    /// <summary>
    /// A captive by id, or null.
    /// </summary>
    static CharacterCold? Captive(World world, CharacterId who) => world.Characters.TryResolveNext(who, out int s) ? world.Characters.Cold(s) : null;

    /// <summary>
    /// Whether a captive wears shackles whose lock is open and whole, which only need locking.
    /// </summary>
    static bool Relocks(CharacterCold captive) => LockSystem.ShackleSlot(captive) is { Lock: { Broken: false, Locked: false } };

    /// <summary>
    /// A pair in a drawer that fits a race with or without shoes, or null.
    /// </summary>
    static ItemInstance? Fitting(Inventory drawer, bool noShoes) => CaptureScan.Best(CaptureScan.Pairs(drawer), noShoes);

    /// <summary>
    /// A leg begun now: to the front of <paramref name="cage"/> when it stands (<see cref="PenSight.Front(World, Fixture)"/>), else to
    /// <paramref name="point"/>.
    /// </summary>
    static Round Leg(World world, int job, string? cage, PenAction action, Vector3 point)
    {
        if (cage is not null && world.Fixtures.Find(cage) is { } f) point = PenSight.Front(world, f);
        return new(job, cage, action, point) { Looked = world.GameHours };
    }

    /// <summary>
    /// A trip to a storage for food, begun now.
    /// </summary>
    static Round Fetch(World world, int job, (string Site, Vector3 At) store) =>
        new(job, null, PenAction.Fetch, store.At, store.Site) { Looked = world.GameHours };

    /// <summary>
    /// Whether a cage is one of any desk's pens.
    /// </summary>
    bool IsPen(string cage) => board.PenOf(cage) is not null;

    /// <summary>
    /// Does the leg's work: takes food at the storage, or does the pen's work if it is still to do.
    /// </summary>
    void Act(World world, int slot, Desk desk, Round round)
    {
        if (round.Action == PenAction.FetchIrons)
        {
            TakeIrons(world, slot, desk, round.Store ?? desk.Site);
            return;
        }

        if (round.Store is { } store)
        {
            if (world.Characters.Cold(slot)?.Inventory is { } carried) Food.Take(world, store, carried);
            return;
        }

        if (round.Action == PenAction.Corpse)
        {
            TakeOut(world, world.Characters.IdOf(slot), round.Cage!);
            return;
        }

        if (round.Action == PenAction.FeedCaptive)
        {
            FeedCaptive(world, slot, round.Cage!);
            return;
        }

        if (desk.PenOf(round.Cage!) is not { } pen || PenSight.Of(world, desk, pen) is not { } sight || sight.Action != round.Action) return;

        var who = world.Characters.IdOf(slot);
        if (round.Action == PenAction.Shackle) Shackle(world, slot, who, sight);
        else if (round.Action == PenAction.Inspect) Inspect(world, slot, sight, quell, sees is null ? null : captive => sees(who, captive));
        else if (round.Action == PenAction.LetOut) LetOut(world, who, sight);
        else if (round.Action == PenAction.Feed) Feed(world, slot, who, sight);
        else Lock(world, slot, who, sight);
    }

    /// <summary>
    /// Takes from the desk's drawer, or the storage <paramref name="site"/>, a pair for each captive of its pens that needs irons, up to
    /// <see cref="CaptureRules.TakeAtOnce"/>.
    /// </summary>
    void TakeIrons(World world, int slot, Desk desk, string site)
    {
        if (CaptureScan.Drawer(world, site) is not { } drawer || world.Characters.Cold(slot)?.Inventory is not { } pack) return;

        var wanted = pens(world, desk)
            .Where(p => p.Action == PenAction.Shackle && p.Unironed is not null)
            .Select(p => Captive(world, p.Unironed!.Value) is { } c && NoShoes(c))
            .Take(CaptureRules.TakeAtOnce);
        foreach (bool noShoes in wanted)
        {
            if (Fitting(drawer, noShoes) is { } pair) InventoryCommands.MoveUnits(drawer, pair, 1, pack);
        }

        world.Machines.Touch();
    }

    /// <summary>
    /// Auto-shackles the pen's captive through the bars: a prisoner's boots, armour and weapons drop in front of the cage first
    /// (<see cref="Shackling.Strip"/>); then its irons are locked on and a prisoner becomes the player's slave.
    /// </summary>
    void Shackle(World world, int slot, CharacterId overseer, PenSight sight)
    {
        if (sight.Unironed is not { } who || Captive(world, who) is not { } captive || world.Characters.Cold(slot) is not { } c) return;

        var data = population?.Invoke();
        Confiscate(world, sight.Cage, c);
        bool enslaved = PenSight.IsPlayersSlave(world, captive);
        if (!enslaved) Shackling.Strip(world, data, captive, sight.At);

        if (!LockIrons(data, c, captive)) return;

        sight.Pen.Looked(world.GameHours, world.LastingIds.GetOrGive(who).Value);
        if (!enslaved && !captive.IsPlayer && Played.Of(world, overseer) is >= 0 and var side) FixtureRegistry.Enslave(world, captive, side);
        world.Bark(overseer, ModText.Get(Pick(Lines.OverseerIrons, world.Tick)));
    }

    /// <summary>
    /// The game's escaping slave state: a caged captive in it is at its locks.
    /// </summary>
    const byte Escaping = 2;

    /// <summary>
    /// The hourly walk past a pen's cage: every captive the overseer sees (<paramref name="seen"/>, its spot meter, <see cref="OverseerLookout"/>)
    /// in the act of escaping (<see cref="InTheAct"/>) is stopped (<see cref="Catch"/>); then the walk is noted. It never checks the irons of a
    /// captive that is sitting still, and a captive that works its lock unseen gets away with it.
    /// </summary>
    public static void Inspect(World world, int slot, PenSight sight, Func<ulong, bool>? quell = null, Func<CharacterId, bool>? seen = null)
    {
        if (world.Characters.Cold(slot) is not { } overseer) return;

        var caught = PenSight.HeldWithIds(world, sight.Cage).Where(h => InTheAct(h.Cold) && (seen is null || seen(h.Id))).Select(h => h.Cold).ToList();
        foreach (var captive in caught) Catch(world, sight.Cage, overseer, captive, quell);
        if (caught.Count > 0) world.Bark(world.Characters.IdOf(slot), ModText.Get(Pick(Lines.OverseerCatchesPicking, world.Tick)));

        var shown = PenSight.HeldIn(world, sight.Cage);
        sight.Pen.Looked(world.GameHours, shown.IsNone ? 0 : world.LastingIds.GetOrGive(shown).Value);
    }

    /// <summary>
    /// Stops a slave a character of the player's saw at its locks (<see cref="OverseerLookout.AtLocks"/>) as the walk past does
    /// (<see cref="Catch"/>), and the one who saw it calls it out (<see cref="Lines.OverseerCatchesPicking"/>).
    /// </summary>
    public static void CatchAtLock(World world, CharacterId slave, CharacterId seer, Func<ulong, bool>? quell = null)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(slave, out int at) || table.Cold(at) is not { } captive) return;
        if (!table.TryResolveNext(seer, out int by) || table.Cold(by) is not { } catcher) return;

        var cage = captive.InWhat is { } fixture ? world.Fixtures.Find(fixture) : null;
        Catch(world, cage, catcher, captive, quell);
        world.Bark(seer, ModText.Get(Pick(Lines.OverseerCatchesPicking, world.Tick)));
    }

    /// <summary>
    /// Whether a caged captive is in the act of escaping: the game takes it for an escaping slave (a rebel or a runaway at its shackles or its
    /// cage's lock).
    /// </summary>
    public static bool InTheAct(CharacterCold captive) => captive.SlaveState == Escaping;

    /// <summary>
    /// Stops a captive caught at its locks: it learns stealth from it (<see cref="PickingLesson"/>), its rising or plot ends, the shackles it picked
    /// open are locked again, any loose pair it carries goes into the overseer's pack, and a slave of the player's obeys again.
    /// </summary>
    static void Catch(World world, Fixture? cage, CharacterCold overseer, CharacterCold captive, Func<ulong, bool>? quell)
    {
        PickingLesson.Learn(captive);
        quell?.Invoke(PenSight.LastingOf(captive));
        if (LockSystem.OpenShackles(captive) is { Lock: { Broken: false } picked }) picked.Locked = true;

        if (cage is not null) Confiscate(world, cage, overseer);
        if (Played.Faction(world, captive.SlaveOwner)) FixtureRegistry.Enslave(world, captive, captive.SlaveOwner);
    }

    /// <summary>
    /// Moves every unworn, unbroken pair of shackles the cage's captives carry (not in a bag) into the overseer's pack, as far as it has room, so it
    /// can use them again.
    /// </summary>
    public static void Confiscate(World world, Fixture cage, CharacterCold overseer)
    {
        if (overseer.Inventory is not { } pack) return;

        foreach (var captive in PenSight.HeldAll(world, cage))
        {
            if (captive.Inventory is not { } carried) continue;

            foreach (var pair in CaptureScan.Pairs(carried).Where(carried.Items.Contains).ToList()) InventoryCommands.MoveUnits(carried, pair, 1, pack);
        }
    }

    /// <summary>
    /// Whether the captive wears locked irons once the overseer is done: a locked pair already, the open pair it wears locked again, else a fitting
    /// pair the overseer carries put on.
    /// </summary>
    static bool LockIrons(PopulationData? data, CharacterCold overseer, CharacterCold captive)
    {
        if (LockSystem.WornShackles(captive) is not null || Shackling.Relock(captive)) return true;

        return data is not null && CaptureScan.Fitting(overseer, captive.Race?.NoShoes == true) is { } pair && Shackling.Put(data, overseer, captive, pair);
    }

    /// <summary>
    /// Gives the slave inside a unit of the overseer's food; it eats it by itself.
    /// </summary>
    static void Feed(World world, int slot, CharacterId overseer, PenSight sight)
    {
        if (world.Characters.Cold(slot)?.Inventory is not { } carried) return;
        if (!world.Characters.TryResolveNext(sight.Inside, out int slave) || world.Characters.Cold(slave)?.Inventory is not { } into) return;
        if (!Food.GiveOne(carried, into)) return;

        world.Bark(overseer, ModText.Get(Pick(Lines.OverseerFeed, world.Tick)));
    }

    /// <summary>
    /// Gives the hungry captive still in the cage, prisoner or slave, a unit of the overseer's food; it eats it by itself.
    /// </summary>
    void FeedCaptive(World world, int slot, string cage)
    {
        if (world.Fixtures.Find(cage) is not { } fixture || Captives.In(world, fixture, IsPen(cage)) is not { } captive) return;
        if (world.Characters.Cold(slot)?.Inventory is not { } carried) return;
        if (!world.Characters.TryResolveNext(captive, out int fed) || world.Characters.Cold(fed)?.Inventory is not { } into) return;
        if (!Food.GiveOne(carried, into)) return;

        world.Bark(world.Characters.IdOf(slot), ModText.Get(Pick(Lines.OverseerFeed, world.Tick)));
    }

    /// <summary>
    /// Unlocks the cage and lets the slave out, obeying the overseer's squad so the game doesn't take it for escaped.
    /// </summary>
    static void LetOut(World world, CharacterId overseer, PenSight sight)
    {
        if (!world.Fixtures.Release(world, sight.Inside, Played.Of(world, overseer))) return;

        if (world.Characters.TryResolveNext(sight.Inside, out int slave) && world.Characters.TryResolveNext(overseer, out int slot)
            && world.Characters.Cold(slave) is { } c)
            SlaveMasters.Hold(world, c, world.Characters.Cold(slot)?.SquadId ?? -1);

        world.Bark(overseer, ModText.Get(Pick(Lines.OverseerLetOut, world.Tick)));
    }

    /// <summary>
    /// Takes the body out of the cage, if it still holds one: the game's release puts it in front of the cage for others to deal with.
    /// </summary>
    static void TakeOut(World world, CharacterId overseer, string cage)
    {
        if (world.Fixtures.Find(cage) is not { } fixture || Corpses.In(world, fixture) is not { } body) return;
        if (!world.Fixtures.Release(world, body, Played.Of(world, overseer))) return;

        world.Bark(overseer, ModText.Get(Pick(Lines.OverseerCorpse, world.Tick)));
    }

    /// <summary>
    /// Locks the cage at the cage's quality plus what the overseer's skill and check add (<see cref="LockCheck"/>), and trains its Engineering.
    /// </summary>
    void Lock(World world, int slot, CharacterId overseer, PenSight sight)
    {
        if (sight.Cage.Lock is not { } lockState || world.Characters.Cold(slot) is not { } cold) return;

        var settings = locking?.Invoke() ?? LockSettings.Default;
        int quality = LockCheck.QualityOf(world, population?.Invoke()?.Db, sight.Cage);
        double skill = LockCheck.SkillOf(cold);
        ulong id = world.LastingIds.GetOrGive(overseer).Value;
        var result = LockCheck.ResultOf(CaptiveRules.Roll(id, world.Tick, LockSalt), LockCheck.PassChance(skill, quality, settings.Difficulty));
        int term = LockCheck.CheckTerm(result, CaptiveRules.Roll(id, world.Tick, TermSalt));

        world.Fixtures.SetLocked(sight.Cage, true);
        lockState.Level = LockCheck.Level(quality, LockCheck.SkillTerm(skill), term);
        sight.Pen.Lock = result;
        Train(cold, result, settings.XpPercent);
        world.Bark(overseer, ModText.Get(Pick(Lines.OverseerLock, world.Tick)));
    }

    /// <summary>
    /// Trains the overseer's Engineering as one lockpicking roll trains Lockpicking, times its race's Engineering multiplier and
    /// <paramref name="percent"/> percent.
    /// </summary>
    static void Train(CharacterCold cold, LockResult result, int percent)
    {
        float gain = LockCheck.Training(result, cold.Race?.StatMultiplier(StatsEnumerated.Engineering) ?? 1, percent);
        if (gain > 0) cold.Stats?.Gain(StatsEnumerated.Engineering, gain);
    }

    /// <summary>
    /// Whether the game has taken the overseer's body over mid-lock (a fight, a knockout, being carried), so the lock is not set.
    /// </summary>
    static bool Interrupted(World world, CharacterId who) =>
        world.SystemOf<CombatSystem>() is { } combat && combat.ModMoveBlockOf(world, who) != ModMoveBlock.None;

    /// <summary>
    /// One of a few lines, picked by the tick.
    /// </summary>
    static string Pick(string[] lines, long tick) => lines[(int)((ulong)tick % (ulong)lines.Length)];

    #endregion

    #region Moving

    /// <summary>
    /// Walks to the leg's point.
    /// </summary>
    static void Walk(World world, int slot, Round round) =>
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.GoTo, Type, TaskSource.Job) { Point = round.Point, Job = round.Job });

    /// <summary>
    /// Stands at the pen doing the leg's work.
    /// </summary>
    static void Work(World world, int slot, Round round) =>
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Idle, Type, TaskSource.Job) { Job = round.Job });

    /// <summary>
    /// Whether the overseer stands within <paramref name="reach"/> of the point, its walk over.
    /// </summary>
    static bool Arrived(World world, int slot, Vector3 point, float reach)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        return Vector3.Distance(hot.Position, point) <= reach && hot.Task != (byte)CharacterTask.GoTo;
    }

    #endregion

    #region Reading

    /// <summary>
    /// Whether the desk's caravan is out, so its overseer makes no rounds and is the player's to lead.
    /// </summary>
    bool CaravanOut(World world, Desk desk) => OverseerBoard.CaravanOut(pens(world, desk).Select(s => (s.Pen.Away, desk.Goes(s.Pen), s.Action)));

    /// <summary>
    /// The desk of job <paramref name="k"/> when it is the overseer job at a desk that stands.
    /// </summary>
    Desk? DeskOf(World world, int slot, int k)
    {
        if (world.Characters.Cold(slot)?.Jobs is not { } jobs || (uint)k >= (uint)jobs.Count) return null;
        if (jobs[k] is not { Site: { } site } job || !Missions.IsOverseer(job.Type)) return null;

        return world.Buildings.Find(site) is { Destroyed: false } ? board.Of(site) : null;
    }

    /// <summary>
    /// Whether the character runs the job's row.
    /// </summary>
    static bool OnRow(World world, int slot) => world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job } run && run.Row == Type;

    /// <summary>
    /// The player characters holding the overseer job or a mission's at a desk, in slot order.
    /// </summary>
    public static List<int> HoldersAt(World world, string desk)
    {
        var holders = new List<int>();
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true, Jobs: { } jobs } || !table.Next[slot].Alive) continue;
            if (jobs.Any(j => Missions.IsOverseer(j.Type) && j.Site == desk)) holders.Add(slot);
        }

        return holders;
    }

    /// <summary>
    /// Gives the first selected player character of the desk's faction the job, the overseer's (<paramref name="type"/> null) or a mission's, at the
    /// desk; <paramref name="selection"/> is the asking seat's (null: the host's). The desk keeps one overseer: whoever held an overseer job there,
    /// the chosen character included (so picking another job switches its mission), gives it up first.
    /// </summary>
    public static void Assign(World world, string desk, IReadOnlyList<CharacterId>? selection = null, TaskType? type = null)
    {
        var job = type ?? Type;
        if (!Missions.IsOverseer(job)) return;

        int owner = world.Buildings.Find(desk)?.Owner ?? -1;
        foreach (var who in selection ?? world.Player.Selection)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { IsPlayer: true } cold) continue;
            if (cold.Faction != owner) continue;

            Unassign(world, desk);
            cold.Jobs.Add(new PermaJob(job, desk));
            cold.Orders |= Meitou.Simulation.Player.CharacterOrders.Jobs;
            DecisionSystem.Request(cold);
            return;
        }
    }

    /// <summary>
    /// Takes every overseer job at the desk (the overseer's or a mission's) from whoever holds it.
    /// </summary>
    static void Unassign(World world, string desk)
    {
        foreach (int slot in HoldersAt(world, desk))
        {
            var cold = world.Characters.Cold(slot)!;
            cold.Jobs.RemoveAll(j => Missions.IsOverseer(j.Type) && j.Site == desk);
            DecisionSystem.Request(cold);
        }
    }

    #endregion
}
