using System.Text;

namespace OpenArms.Overseeing;

/// <summary>
/// One cage or pole an overseer desk runs (docs/open-arms.md "Overseer desk"): its name, its slave's primary work and auto-work list and its work
/// hours, the lock level its cage had when first seen, and the slave last seen in it.
/// </summary>
/// <param name="cage">The cage's or pole's fixture id.</param>
public sealed class Pen(string cage)
{
    /// <summary>
    /// The most workplaces an auto-work list holds.
    /// </summary>
    public const int MaxAuto = 64;

    /// <summary>
    /// The work hours a new pen gets: 7 to 19.
    /// </summary>
    public const int DefaultStart = 7, DefaultStop = 19;

    /// <summary>
    /// The cage's or pole's fixture id.
    /// </summary>
    public string Cage { get; } = cage;

    /// <summary>
    /// The name the player gave it; empty for the cage's own.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The slave's primary work (a building site id), tried first; null for none.
    /// </summary>
    public string? Primary { get; set; }

    /// <summary>
    /// The slave's auto-work: the workplaces it falls back to, in order, while its primary work is idle, full or unset.
    /// </summary>
    public List<string> Auto { get; } = [];

    /// <summary>
    /// Whether the auto-work list is tried best skill first: workplaces whose work uses the slave's better skills come before the rest, the list's
    /// order kept among equals.
    /// </summary>
    public bool BySkill { get; set; }

    /// <summary>
    /// Every workplace the pen names: the primary, then the auto-work list.
    /// </summary>
    public IEnumerable<string> AllWork => Primary is null ? Auto : Auto.Prepend(Primary);

    /// <summary>
    /// Sets the auto-work list: workplaces once each, at most <see cref="MaxAuto"/>, the primary left out.
    /// </summary>
    public void SetAuto(IEnumerable<string> sites)
    {
        Auto.Clear();
        foreach (string site in sites)
        {
            if (Auto.Count >= MaxAuto) break;
            if (site.Length > 0 && site != Primary && !Auto.Contains(site)) Auto.Add(site);
        }
    }

    /// <summary>
    /// The game hour work starts (0 to 23).
    /// </summary>
    public int Start { get; set; } = DefaultStart;

    /// <summary>
    /// The game hour work stops (0 to 23); before <see cref="Start"/> for a shift through midnight.
    /// </summary>
    public int Stop { get; set; } = DefaultStop;

    /// <summary>
    /// How the overseer's last lock of the cage came out (<see cref="LockCheck"/>).
    /// </summary>
    public LockResult Lock { get; set; }

    /// <summary>
    /// Whether the last lock failed the overseer's check.
    /// </summary>
    public bool Sloppy => LockCheck.Failed(Lock);

    /// <summary>
    /// The lasting id of the slave last seen in the cage, 0 for none: it is followed while let out.
    /// </summary>
    public ulong Slave { get; set; }

    /// <summary>
    /// How well the overseer feeds the slave.
    /// </summary>
    public Ration Ration { get; set; } = Ration.Meals;

    /// <summary>
    /// What the slave does with the overseer's caravan (the player's choice, Configure Caravan Behavior); its cage and work stay its own.
    /// </summary>
    public CaravanKind Caravan { get; set; }

    /// <summary>
    /// Whether the slave goes with the overseer's caravan at all: any caravan behaviour but staying home. Setting it on keeps a behaviour already
    /// chosen, else goes with the overseer.
    /// </summary>
    public bool Follows
    {
        get => Caravan != CaravanKind.Home;
        set => Caravan = !value ? CaravanKind.Home : Caravan == CaravanKind.Home ? CaravanKind.Follow : Caravan;
    }

    /// <summary>
    /// Whether the overseer auto-shackles the captive in the cage (the player's choice): strips a prisoner's boots, armour and weapons, puts locked
    /// leg irons on it and enslaves it, and keeps a slave's irons locked.
    /// </summary>
    public bool Irons { get; set; }

    /// <summary>
    /// The game hour the overseer last walked past the cage (<see cref="PenAction.Inspect"/>) or shackled in it; NaN before the first.
    /// </summary>
    public double Inspected { get; set; } = double.NaN;

    /// <summary>
    /// The lasting id of the captive the overseer last shackled or looked over in the cage, 0 for none: one with another id is new to the cage.
    /// </summary>
    public ulong Checked { get; set; }

    /// <summary>
    /// Whether the overseer's hourly walk past the cage is due at <paramref name="gameHours"/>.
    /// </summary>
    public bool InspectionDue(double gameHours) => double.IsNaN(Inspected) || gameHours - Inspected >= OverseerBoard.InspectHours;

    /// <summary>
    /// Notes a walk past or a shackling at <paramref name="gameHours"/> that found <paramref name="captive"/> (its lasting id).
    /// </summary>
    public void Looked(double gameHours, ulong captive)
    {
        Inspected = gameHours;
        Checked = captive;
    }

    /// <summary>
    /// Whether the slave is out with the caravan now: set once it is let out to follow, cleared once the caravan is back by the desk after the
    /// player called the slave home.
    /// </summary>
    public bool Away { get; set; }

    /// <summary>
    /// The game hour the slave's loan to another faction ends; NaN while it is not on loan.
    /// </summary>
    public double LoanUntil { get; set; } = double.NaN;

    /// <summary>
    /// The lasting id of the character the slave is lent to, 0 for none.
    /// </summary>
    public ulong Borrower { get; set; }

    /// <summary>
    /// Whether the slave is on loan.
    /// </summary>
    public bool OnLoan => !double.IsNaN(LoanUntil);

    /// <summary>
    /// Whether <paramref name="gameHours"/> lies in the work hours; no hours when start and stop are the same.
    /// </summary>
    public bool Working(double gameHours)
    {
        int hour = (int)Math.Floor(gameHours % 24);
        if (Start == Stop) return false;

        return Start < Stop ? hour >= Start && hour < Stop : hour >= Start || hour < Stop;
    }
}

/// <summary>
/// One overseer desk: the pens it runs, at most <see cref="MaxPens"/>.
/// </summary>
/// <param name="site">The desk's building site id.</param>
public sealed class Desk(string site)
{
    /// <summary>
    /// The cages and poles one desk runs.
    /// </summary>
    public const int MaxPens = 5;

    /// <summary>
    /// The desk's building site id.
    /// </summary>
    public string Site { get; } = site;

    /// <summary>
    /// Its pens, in the order the player added them.
    /// </summary>
    public List<Pen> Pens { get; } = [];

    /// <summary>
    /// The pen of a cage, or null.
    /// </summary>
    public Pen? PenOf(string cage) => Pens.Find(p => p.Cage == cage);

    /// <summary>
    /// The caravan mission the desk runs today (<see cref="Missions.Plan"/>); none on a day of work at the base, for no caravan pens, or with no
    /// overseer.
    /// </summary>
    public Mission Mission { get; set; }

    /// <summary>
    /// Whether its overseer is out on a mission's trip, so the pens on caravan duty go with it.
    /// </summary>
    public bool Trip { get; set; }

    /// <summary>
    /// Why the desk's sale or loan has nowhere to go, for its window; null when it has (not saved: the next look sets it again).
    /// </summary>
    public string? Problem { get; set; }

    /// <summary>
    /// The mission the overseer's job gives (Work as on the desk's menu), which pens that go with the overseer follow; not saved.
    /// </summary>
    public Mission JobMission { get; set; }

    /// <summary>
    /// The town picked for each dealing mission's trips (a town record id), none for the default (<see cref="Missions"/>).
    /// </summary>
    public Dictionary<Mission, string> Towns { get; } = [];

    /// <summary>
    /// The rotation (<see cref="Missions.Plan"/>): the day it last planned, the turn of the caravan mission last run, and whether that day is a
    /// day of work at the base.
    /// </summary>
    public int Day { get; set; } = -1;

    /// <summary>
    /// The index, in the desk's caravan missions, of the one last run.
    /// </summary>
    public int Turn { get; set; } = -1;

    /// <summary>
    /// Whether the day planned last is a day of work at the base.
    /// </summary>
    public bool BaseDay { get; set; }

    /// <summary>
    /// The mission a pen's caravan behaviour gives: its own, the overseer's job's for one that goes with the overseer, none for one that stays home.
    /// </summary>
    public Mission MissionFor(Pen pen) => pen.Caravan switch
    {
        CaravanKind.Home => Mission.None,
        CaravanKind.Follow => JobMission,
        _ => Missions.MissionOf(pen.Caravan),
    };

    /// <summary>
    /// Whether a pen is on caravan duty today: it goes with the caravan and its mission is the desk's today (a pen that goes with an overseer
    /// whose job has none is on duty whenever the desk runs none).
    /// </summary>
    public bool OnDuty(Pen pen) => pen.Caravan != CaravanKind.Home && MissionFor(pen) == Mission;

    /// <summary>
    /// The caravan missions of the desk's pens, in pen order, each once (<see cref="Missions.Plan"/>).
    /// </summary>
    public List<Mission> CaravanMissions() => [.. Pens.Select(MissionFor).Where(m => m != Mission.None).Distinct()];

    /// <summary>
    /// Whether a pen's slave goes with the caravan now: the pen is on caravan duty and the desk has no mission or is on a trip.
    /// </summary>
    public bool Goes(Pen pen) => OnDuty(pen) && (Mission == Mission.None || Trip);
}

/// <summary>
/// What a pen's slave does with the overseer's caravan (docs/open-arms.md "Caravan behaviour").
/// </summary>
public enum CaravanKind : byte
{
    /// <summary>
    /// Stays home and works at the base.
    /// </summary>
    Home,

    /// <summary>
    /// Goes with the overseer: on the mission its job gives, or wherever the player sends it.
    /// </summary>
    Follow,

    /// <summary>
    /// Mines the nearest copper node.
    /// </summary>
    MineCopper,

    /// <summary>
    /// Mines the nearest stone node.
    /// </summary>
    MineStone,

    /// <summary>
    /// Mines the nearest iron node.
    /// </summary>
    MineIron,

    /// <summary>
    /// Is rented out.
    /// </summary>
    Rent,

    /// <summary>
    /// Is sold.
    /// </summary>
    Sell,

    /// <summary>
    /// Is turned in to the police.
    /// </summary>
    Police,
}

/// <summary>
/// What an overseer does next at a pen.
/// </summary>
public enum PenAction : byte
{
    /// <summary>
    /// Nothing.
    /// </summary>
    None,

    /// <summary>
    /// Unlock the cage and let its slave out to work.
    /// </summary>
    LetOut,

    /// <summary>
    /// Lock the cage on the slave inside.
    /// </summary>
    Lock,

    /// <summary>
    /// Give the slave inside something to eat.
    /// </summary>
    Feed,

    /// <summary>
    /// Fetch food from a storage (a leg of the rounds, not a pen's).
    /// </summary>
    Fetch,

    /// <summary>
    /// Take a body out of a cage and leave it in front of it (any of the player's cages in the desk's reach, not only a pen).
    /// </summary>
    Corpse,

    /// <summary>
    /// Auto-shackle the captive in the cage (a pen set to <see cref="Pen.Irons"/>): strip a prisoner's gear, lock irons on it and enslave it.
    /// </summary>
    Shackle,

    /// <summary>
    /// Take leg irons from the desk's drawer (a leg of the rounds, not a pen's).
    /// </summary>
    FetchIrons,

    /// <summary>
    /// Give a hungry captive in any of the player's cages in the base something to eat, prisoner or slave (<see cref="Captives"/>).
    /// </summary>
    FeedCaptive,

    /// <summary>
    /// The hourly walk past a pen's cage: a captive caught in the act of escaping (at its locks) is stopped and its irons locked again.
    /// </summary>
    Inspect,
}

/// <summary>
/// Where a caravan's work at a site stands.
/// </summary>
public enum CaravanWork : byte
{
    /// <summary>
    /// Over: the overseer no longer leads a caravan, or neither works the site nor walks to it.
    /// </summary>
    Dropped,

    /// <summary>
    /// The overseer walks to the site: its slaves follow it.
    /// </summary>
    Going,

    /// <summary>
    /// The overseer works the site: so do its slaves.
    /// </summary>
    Working,
}

/// <summary>
/// Where the irons for a pen's captive come from (docs/open-arms.md "Overseer desk").
/// </summary>
public enum IronsFrom : byte
{
    /// <summary>
    /// Nowhere: the captive waits.
    /// </summary>
    None,

    /// <summary>
    /// The pair it wears, whose lock is open, is locked again.
    /// </summary>
    Relock,

    /// <summary>
    /// The pair it wears is locked already: only the gear and the enslaving are left.
    /// </summary>
    Worn,

    /// <summary>
    /// A fitting pair the overseer carries.
    /// </summary>
    Pack,

    /// <summary>
    /// A fitting pair in the desk's drawer, fetched first.
    /// </summary>
    Drawer,

    /// <summary>
    /// A fitting pair in another storage of the player's in the base, fetched first.
    /// </summary>
    Store,
}

/// <summary>
/// How well a pen's slave is fed (docs/open-arms.md "Overseer desk").
/// </summary>
public enum Ration : byte
{
    /// <summary>
    /// Nothing from the overseer: the game keeps a slave from starving and no more (hunger 1, malnourished).
    /// </summary>
    Scraps,

    /// <summary>
    /// Fed when hunger falls below 2, the edge of malnourished.
    /// </summary>
    Meals,

    /// <summary>
    /// Fed when hunger falls below 2.5, as soon as a character eats at all.
    /// </summary>
    Full,
}

/// <summary>
/// Every overseer desk and its pens, saved with the game; the rules of the rounds.
/// </summary>
public sealed class OverseerBoard
{
    #region Desks

    /// <summary>
    /// The desks by site id.
    /// </summary>
    readonly SortedDictionary<string, Desk> _desks = new(StringComparer.Ordinal);

    /// <summary>
    /// The desks by site id.
    /// </summary>
    public IReadOnlyDictionary<string, Desk> Desks => _desks;

    /// <summary>
    /// A desk, made on first use.
    /// </summary>
    public Desk Of(string site)
    {
        if (!_desks.TryGetValue(site, out var desk)) _desks[site] = desk = new Desk(site);
        return desk;
    }

    /// <summary>
    /// Forgets a desk that is gone; its cages keep their settings (<see cref="Loose"/>).
    /// </summary>
    public void Remove(string site)
    {
        if (!_desks.Remove(site, out var desk)) return;

        foreach (var pen in desk.Pens) _loose[pen.Cage] = pen;
    }

    /// <summary>
    /// The desk and pen running a cage, if any.
    /// </summary>
    public (Desk Desk, Pen Pen)? PenOf(string cage)
    {
        foreach (var desk in _desks.Values)
        {
            if (desk.PenOf(cage) is { } pen) return (desk, pen);
        }

        return null;
    }

    /// <summary>
    /// The cages and poles some desk runs.
    /// </summary>
    public HashSet<string> Run() => new(_desks.Values.SelectMany(d => d.Pens).Select(p => p.Cage), StringComparer.Ordinal);

    /// <summary>
    /// Adds a cage to a desk with the settings it last had: taken off the desk that runs it, if another does. Refused when the desk is full or
    /// already runs it.
    /// </summary>
    public bool AddPen(string site, string cage)
    {
        var desk = Of(site);
        if (desk.Pens.Count >= Desk.MaxPens || desk.PenOf(cage) is not null) return false;

        desk.Pens.Add(Take(cage) ?? new Pen(cage));
        return true;
    }

    /// <summary>
    /// Takes a cage off a desk; its settings are kept for when a desk takes it again.
    /// </summary>
    public bool RemovePen(string site, string cage)
    {
        if (!_desks.TryGetValue(site, out var desk) || desk.PenOf(cage) is not { } pen) return false;

        desk.Pens.Remove(pen);
        _loose[cage] = pen;
        return true;
    }

    /// <summary>
    /// Takes a cage's pen from wherever it is kept, a desk or <see cref="Loose"/>; null for a cage never set up.
    /// </summary>
    Pen? Take(string cage)
    {
        if (_loose.Remove(cage, out var loose)) return loose;
        if (PenOf(cage) is not { } run) return null;

        run.Desk.Pens.Remove(run.Pen);
        return run.Pen;
    }

    /// <summary>
    /// Forgets every pen, on a desk or not, whose cage <paramref name="gone"/> says is gone.
    /// </summary>
    public void Prune(Func<string, bool> gone)
    {
        foreach (var desk in _desks.Values) desk.Pens.RemoveAll(p => gone(p.Cage));
        foreach (string cage in _loose.Keys.Where(gone).ToList()) _loose.Remove(cage);
    }

    /// <summary>
    /// Sets a pen's work hours, each kept to 0 to 23.
    /// </summary>
    public static void SetHours(Pen pen, int start, int stop)
    {
        pen.Start = ((start % 24) + 24) % 24;
        pen.Stop = ((stop % 24) + 24) % 24;
    }

    /// <summary>
    /// Sets a pen's ration.
    /// </summary>
    public static void SetRation(Pen pen, Ration ration)
    {
        if (Enum.IsDefined(ration)) pen.Ration = ration;
    }

    /// <summary>
    /// Whether a pen's captive needs the overseer to shackle it: the pen is set to <see cref="Pen.Irons"/> and a captive is held in its cage, alive,
    /// not wearing locked shackles or not yet the player's slave.
    /// </summary>
    public static bool IronsDue(bool irons, bool held, bool lockedIrons, bool enslaved = true) => irons && held && (!lockedIrons || !enslaved);

    /// <summary>
    /// Game hours between the overseer's walks past each pen's cage.
    /// </summary>
    public const double InspectHours = 1;

    /// <summary>
    /// Whether the overseer goes to shackle a captive that needs irons (<see cref="IronsDue"/>) now: it is new to the cage or about to be let out.
    /// In between, a captive that got out of its irons keeps the chance to pick the cage and run.
    /// </summary>
    public static bool ShackleNow(bool isNew, bool leaving) => isNew || leaving;

    /// <summary>
    /// Where a captive's irons come from: the locked pair it wears, else the open pair it wears, else a fitting pair the overseer carries, else one
    /// in the desk's drawer, else one in another storage of the player's in the base.
    /// </summary>
    public static IronsFrom IronsSource(bool relocks, bool carries, bool inDrawer, bool worn = false, bool inStore = false) =>
        worn ? IronsFrom.Worn : relocks ? IronsFrom.Relock : carries ? IronsFrom.Pack : inDrawer ? IronsFrom.Drawer
        : inStore ? IronsFrom.Store : IronsFrom.None;

    /// <summary>
    /// Whether a pen's slave is out with the caravan after this look: it joins once it is out of its cage while it follows; it stays until it is
    /// called home and the overseer is back by the desk (or gone), so it never walks home alone; one back in its cage or gone is home.
    /// </summary>
    public static bool StaysAway(bool follows, bool away, bool slaveOut, bool overseerHome)
    {
        if (!slaveOut) return false;
        if (follows) return true;

        return away && !overseerHome;
    }

    /// <summary>
    /// Where an overseer's work at a site with its caravan stands: its slaves work it only while it does.
    /// </summary>
    public static CaravanWork WorkState(bool leads, bool operatesSite, bool orderedToSite)
    {
        if (!leads) return CaravanWork.Dropped;
        if (operatesSite) return CaravanWork.Working;

        return orderedToSite ? CaravanWork.Going : CaravanWork.Dropped;
    }

    /// <summary>
    /// Whether a desk's overseer is out with the caravan, so it makes no rounds: a pen's slave is away and no slave that follows still waits to be
    /// let out.
    /// </summary>
    public static bool CaravanOut(IEnumerable<(bool Away, bool Follows, PenAction Action)> pens)
    {
        var list = pens.ToList();
        return list.Any(p => p.Away) && !list.Any(p => p.Follows && p.Action == PenAction.LetOut);
    }

    #endregion

    #region Cages

    /// <summary>
    /// The settings of cages no desk runs now, by cage: kept so a cage taken off a desk, or whose desk is gone, has them again when a desk takes it.
    /// </summary>
    readonly SortedDictionary<string, Pen> _loose = new(StringComparer.Ordinal);

    /// <summary>
    /// The settings of cages no desk runs now, by cage.
    /// </summary>
    public IReadOnlyDictionary<string, Pen> Loose => _loose;

    /// <summary>
    /// Every pen kept, on a desk or not.
    /// </summary>
    public IEnumerable<Pen> AllPens => _desks.Values.SelectMany(d => d.Pens).Concat(_loose.Values);

    /// <summary>
    /// The pen kept for a cage, on a desk or not; null for a cage never set up.
    /// </summary>
    public Pen? Kept(string cage) => _loose.GetValueOrDefault(cage) ?? PenOf(cage)?.Pen;

    /// <summary>
    /// Makes <paramref name="cage"/> the owner of <paramref name="slave"/> (a lasting id) once the slave is held in it: any other cage that owned
    /// the slave lets it go, and the cage forgets the slave it owned before. A cage never set up is kept from now on when the slave was another's.
    /// Answers whether the owner changed.
    /// </summary>
    public bool Claim(string cage, ulong slave)
    {
        var pen = Kept(cage);
        if (pen?.Slave == slave) return false;

        var before = AllPens.FirstOrDefault(p => p.Slave == slave);
        if (pen is null && before is null) return false;

        if (before is not null) before.Slave = 0;
        if (pen is null) _loose[cage] = pen = new Pen(cage);

        pen.Slave = slave;
        return true;
    }

    #endregion

    #region Rounds

    /// <summary>
    /// Whether a hungry slave in its cage is fed before anything else: only while there is food to be had. With none, waiting for it would keep the
    /// slave from work and the caravan for good, so the rounds go on as if it were fed.
    /// </summary>
    public static bool FeedsFirst(bool hungry, bool foodAtHand) => hungry && foodAtHand;

    /// <summary>
    /// What an overseer does at a pen: feed a hungry slave inside; put irons on a captive in the cage that needs them (<paramref name="ironsDue"/>,
    /// prisoner or slave); let out a slave inside during its work hours when it wears locked irons (else letting it out frees it); lock a cage left
    /// open on a slave that stays in; else walk past a cage holding a captive once an hour (<paramref name="inspect"/>).
    /// </summary>
    public static PenAction ActionAt(bool inside, bool cageLocked, bool lockedIrons, bool working, bool hungry = false, bool ironsDue = false,
        bool inspect = false)
    {
        if (inside && hungry) return PenAction.Feed;
        if (ironsDue) return PenAction.Shackle;
        if (inspect) return PenAction.Inspect;
        if (!inside) return PenAction.None;
        if (working && lockedIrons) return PenAction.LetOut;

        return cageLocked ? PenAction.None : PenAction.Lock;
    }

    /// <summary>
    /// The hunger a ration feeds below; none for <see cref="Ration.Scraps"/>.
    /// </summary>
    public static float? FeedBelow(Ration ration) => ration switch
    {
        Ration.Meals => 2f,
        Ration.Full => 2.5f,
        _ => null,
    };

    /// <summary>
    /// Whether a slave needs feeding: its hunger is under its ration's mark and it has nothing to eat on it (it eats what it carries by itself).
    /// </summary>
    public static bool Hungry(Ration ration, float hunger, bool carriesFood) => FeedBelow(ration) is { } below && hunger < below && !carriesFood;

    #endregion

    #region Saving

    /// <summary>
    /// The layout written.
    /// </summary>
    const int SaveVersion = 13;

    /// <summary>
    /// The last layout with a pen's caravan a yes or no and no rotation or towns on the desk.
    /// </summary>
    const int FollowsVersion = 12;

    /// <summary>
    /// The last layout with two work slots (now the primary work and the auto-work list).
    /// </summary>
    const int TwoWorkVersion = 11;

    /// <summary>
    /// The last layout before the hourly walks past a cage.
    /// </summary>
    const int NoInspectVersion = 10;

    /// <summary>
    /// The last layout with the rent choice (now gone: every caravan slave of a rental overseer is lent).
    /// </summary>
    const int RentVersion = 8;

    /// <summary>
    /// The layouts before lock results (a base level and a sloppy flag), before kept cage settings, before the rent choice, before irons, before
    /// missions, before loans, before caravans and before rations, still read.
    /// </summary>
    const int NoResultVersion = 9, NoLooseVersion = 7, NoRentVersion = 6, NoIronsVersion = 5, NoMissionVersion = 4, NoLoanVersion = 3, NoCaravanVersion = 2,
        NoRationVersion = 1;

    /// <summary>
    /// Writes every desk, then the settings of cages no desk runs.
    /// </summary>
    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(_desks.Count);
        foreach (var desk in _desks.Values)
        {
            w.Write(desk.Site);
            w.Write(desk.Pens.Count);
            foreach (var pen in desk.Pens) WritePen(w, pen);
            w.Write(desk.Trip);
            w.Write(desk.Day);
            w.Write(desk.Turn);
            w.Write(desk.BaseDay);
            w.Write((byte)desk.Mission);
            w.Write(desk.Towns.Count);
            foreach (var (mission, town) in desk.Towns.OrderBy(t => t.Key))
            {
                w.Write((byte)mission);
                w.Write(town);
            }
        }

        w.Write(_loose.Count);
        foreach (var pen in _loose.Values) WritePen(w, pen);
    }

    /// <summary>
    /// One pen.
    /// </summary>
    static void WritePen(BinaryWriter w, Pen pen)
    {
        w.Write(pen.Cage);
        w.Write(pen.Name);
        w.Write(pen.Primary ?? "");
        w.Write(pen.Start);
        w.Write(pen.Stop);
        w.Write((byte)pen.Lock);
        w.Write(pen.Slave);
        w.Write((byte)pen.Ration);
        w.Write((byte)pen.Caravan);
        w.Write(pen.Away);
        w.Write(pen.LoanUntil);
        w.Write(pen.Borrower);
        w.Write(pen.Irons);
        w.Write(pen.Inspected);
        w.Write(pen.Checked);
        w.Write(pen.Auto.Count);
        foreach (string site in pen.Auto) w.Write(site);
        w.Write(pen.BySkill);
    }

    /// <summary>
    /// Reads the desks (a layout before rations gives every pen meals, one before caravans keeps every slave home, one before loans has none on
    /// loan, one before missions has no desk on a trip, one before irons has every pen's irons off, one before kept cage settings keeps none for
    /// cages off a desk, one with the rent choice skips it, one before lock results takes the result from its sloppy flag, and one before the hourly
    /// walks has every cage due for one, and one with two work slots makes the first the primary work and the second its auto-work); another layout
    /// reads as none.
    /// </summary>
    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        _desks.Clear();
        _loose.Clear();
        int version = r.ReadInt32();
        if (version is < NoRationVersion or > SaveVersion) return;

        int desks = r.ReadInt32();
        for (int i = 0; i < desks; i++)
        {
            var desk = Of(r.ReadString());
            int pens = r.ReadInt32();
            for (int k = 0; k < pens; k++) desk.Pens.Add(ReadPen(r, version));
            if (version >= NoIronsVersion) desk.Trip = r.ReadBoolean();
            if (version > FollowsVersion)
            {
                (desk.Day, desk.Turn, desk.BaseDay, desk.Mission) = (r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), (Mission)r.ReadByte());
                int towns = r.ReadInt32();
                for (int t = 0; t < towns; t++) desk.Towns[(Mission)r.ReadByte()] = r.ReadString();
            }
        }

        if (version <= NoLooseVersion) return;

        int loose = r.ReadInt32();
        for (int i = 0; i < loose; i++)
        {
            var pen = ReadPen(r, version);
            _loose[pen.Cage] = pen;
        }
    }

    /// <summary>
    /// One pen.
    /// </summary>
    static Pen ReadPen(BinaryReader r, int version)
    {
        var pen = new Pen(r.ReadString()) { Name = r.ReadString() };
        pen.Primary = r.ReadString() is { Length: > 0 } primary ? primary : null;
        string second = version <= TwoWorkVersion ? r.ReadString() : "";
        pen.Start = r.ReadInt32();
        pen.Stop = r.ReadInt32();
        pen.Lock = version > NoResultVersion ? (LockResult)r.ReadByte() : OldLock(r.ReadInt32(), r.ReadBoolean());
        pen.Slave = r.ReadUInt64();
        if (version >= NoCaravanVersion) SetRation(pen, (Ration)r.ReadByte());
        if (version >= NoLoanVersion)
        {
            if (version > FollowsVersion) pen.Caravan = (CaravanKind)r.ReadByte();
            else pen.Follows = r.ReadBoolean();
            pen.Away = r.ReadBoolean();
        }

        if (version >= NoMissionVersion)
        {
            pen.LoanUntil = r.ReadDouble();
            pen.Borrower = r.ReadUInt64();
        }

        if (version >= NoRentVersion) pen.Irons = r.ReadBoolean();
        if (version is >= NoLooseVersion and <= RentVersion) r.ReadBoolean();
        if (version > NoInspectVersion)
        {
            pen.Inspected = r.ReadDouble();
            pen.Checked = r.ReadUInt64();
        }

        if (version > TwoWorkVersion)
        {
            int count = r.ReadInt32();
            var auto = new List<string>(Math.Min(count, Pen.MaxAuto));
            for (int i = 0; i < count; i++) auto.Add(r.ReadString());
            pen.SetAuto(auto);
            pen.BySkill = r.ReadBoolean();
        }
        else
        {
            if (pen.Primary is null && second.Length > 0) pen.Primary = second;
            else pen.SetAuto([second]);
        }

        return pen;
    }

    /// <summary>
    /// The result an older layout's base level and sloppy flag stand for: none before a lock was seen, else sloppy or good.
    /// </summary>
    static LockResult OldLock(int baseLevel, bool sloppy) =>
        sloppy ? LockResult.Sloppy
        : baseLevel < 0 ? LockResult.None
        : LockResult.Good;

    #endregion
}
