using System.Text.RegularExpressions;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Locks;
using OpenArms.Slavery;
using OpenArms.Strength;

namespace OpenArms.Overseeing;

/// <summary>
/// Makes the desks' window views from the world, in the slow world.
/// </summary>
public static partial class DeskViews
{
    /// <summary>
    /// The view of every desk that stands of a faction a human plays (<see cref="Played"/>), its lock odds by <paramref name="locking"/>, its
    /// captives' and fighters' strength by <paramref name="strength"/> (none without).
    /// </summary>
    public static Dictionary<string, DeskView> Of(World world, GameDatabase data, OverseerBoard board, CaptiveLedger ledger,
        Func<ulong, string?>? unrest = null, LockSettings? locking = null, Func<Desk, CaravanShown>? caravan = null, StrengthLook? strength = null)
    {
        var views = new Dictionary<string, DeskView>(StringComparer.Ordinal);
        foreach (var site in world.Buildings.All.Where(b => b.Record == DeskRecords.Desk && !b.Destroyed && Played.Faction(world, b.Owner)))
        {
            var desk = board.Desks.GetValueOrDefault(site.Id) ?? new Desk(site.Id);
            var view = Desk(world, data, board, desk, ledger, unrest, locking ?? LockSettings.Default, strength);
            views[site.Id] = caravan?.Invoke(desk) is { } shown
                ? view with { Destinations = shown.Destinations, Rotation = shown.Rotation, Today = shown.Today }
                : view;
        }

        return views;
    }

    /// <summary>
    /// One desk's view.
    /// </summary>
    static DeskView Desk(World world, GameDatabase data, OverseerBoard board, Desk desk, CaptiveLedger ledger, Func<ulong, string?>? unrest,
        LockSettings locking, StrengthLook? strength)
    {
        var at = world.Buildings.Find(desk.Site)!.Position;
        float reach = OverseerSystem.BaseReach(world, at);
        var work = Workplaces.Near(world, data, at, reach, Missions.FactionOf(world, desk)).Select(w => Workplace(world, data, w)).ToList();
        var skills = work.Select(w => w.Skill).Where(s => s != StatsEnumerated.None).Distinct().ToList();
        double? skill = OverseerSkill(world, desk.Site);
        var pens = PenSight.Of(world, desk).Select(s => Pen(world, data, s, ledger, unrest, skills, strength) with
        {
            Quality = LockCheck.QualityOf(world, data, s.Cage),
            PassChance = skill is { } k ? LockCheck.PassChance(k, LockCheck.QualityOf(world, data, s.Cage), locking.Difficulty) : null,
        }).ToList();
        var cages = Cages.Near(world, at, reach, Missions.FactionOf(world, desk)).Select(c => Cage(world, data, board, desk, c)).ToList();
        return new DeskView(desk.Site, PenSight.SiteName(world, data, desk.Site), Overseer(world, desk.Site), pens, cages, work, desk.Problem)
        {
            Fighters = Fighters(world, desk, pens, strength),
        };
    }

    /// <summary>
    /// A cage as the cage picker offers it: its name, who is held in it and which desk runs it.
    /// </summary>
    static CageChoice Cage(World world, GameDatabase data, OverseerBoard board, Desk desk, string cage)
    {
        var runner = board.PenOf(cage)?.Desk;
        string runs = runner is null ? "" : PenSight.SiteName(world, data, runner.Site);
        var held = world.Fixtures.Find(cage) is { } f && FixtureRegistry.Holds(world.Characters, f, f.Occupant) ? f.Occupant : CharacterId.None;
        string occupant = held.IsNone ? "" : world.Characters.NameOf(held);
        return new CageChoice(cage, CageName(world, data, cage), occupant, runs, runner == desk);
    }

    /// <summary>
    /// A workplace as the window offers it: its name and the skill its work uses.
    /// </summary>
    static Choice Workplace(World world, GameDatabase data, string site)
    {
        var skill = world.Buildings.Find(site) is { } building ? Workplaces.Skill(data, building.Record) : StatsEnumerated.None;
        return new Choice(site, PenSight.SiteName(world, data, site), skill);
    }

    /// <summary>
    /// A character's levels in <paramref name="skills"/>, if it is in the world.
    /// </summary>
    static Dictionary<StatsEnumerated, float>? SkillsOf(World world, CharacterId who, IReadOnlyList<StatsEnumerated> skills)
    {
        if (who.IsNone || !world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot)?.Stats is not { } stats) return null;

        return skills.ToDictionary(s => s, s => stats[s]);
    }

    /// <summary>
    /// One pen's view.
    /// </summary>
    static PenView Pen(World world, GameDatabase data, PenSight sight, CaptiveLedger ledger, Func<ulong, string?>? unrest,
        IReadOnlyList<StatsEnumerated> skills, StrengthLook? strength)
    {
        var pen = sight.Pen;
        var poled = sight.Slave.IsNone ? TravelPoles.Poled(world, pen) : CharacterId.None;
        var slave = !sight.Slave.IsNone ? sight.Slave : !poled.IsNone ? poled : Runaway(world, pen);
        var shown = slave.IsNone ? PenSight.HeldIn(world, sight.Cage) : slave;
        var record = Record(world, shown, ledger);
        var captive = Cold(world, shown);
        string status = (pen.Slave != 0 ? unrest?.Invoke(pen.Slave) : null) ?? StatusOf(world, sight, slave, poled, shown);
        var primary = pen.Primary is { } p && Workplaces.Is(world, data, p) ? Workplace(world, data, p) : null;
        var auto = pen.Auto.Where(w => Workplaces.Is(world, data, w)).Select(w => Workplace(world, data, w)).ToList();
        return new PenView(pen.Cage, PenSight.PenName(world, data, pen, sight.Cage), CustomName(world, sight.Cage), CageName(world, data, pen.Cage),
            sight.Cage.Lock?.Level ?? 0, sight.Locked, pen.Lock, world.Characters.NameOf(shown), status,
            record is null ? null : (record.Volatility, record.Resistance), record?.Yesterday, record?.DailyAverage, primary, pen.Start, pen.Stop,
            pen.Ration, HungerOf(world, shown), pen.Follows, SkillsOf(world, shown, skills), pen.Irons, !slave.IsNone)
        {
            Auto = auto,
            BySkill = pen.BySkill,
            Caravan = pen.Caravan,
            Bounties = BountiesOf(captive?.Bounties),
            Strength = strength is null ? null : CaptiveOf(world, captive, record, strength),
        };
    }

    #region Strength

    /// <summary>
    /// The desk's faction's fighters while one of its cages holds a captive, else null (docs/open-arms.md "Strength"); <see cref="FactionStrength"/>
    /// measures them at most once a game hour.
    /// </summary>
    static FactionNumbers? Fighters(World world, Desk desk, List<PenView> pens, StrengthLook? strength) =>
        strength is not null && pens.Any(p => p.Strength is not null) ? strength.Factions.Of(world, Missions.FactionOf(world, desk)) : null;

    /// <summary>
    /// The strength of the captive a pen shows, null for none: its points and, while the check is on and it has resistance, its refusal chance
    /// against the faction holding it (<see cref="CaptiveSystem.HolderOf"/>), the same the resistance tooltip shows.
    /// </summary>
    static CaptiveStrength? CaptiveOf(World world, CharacterCold? captive, CaptiveRecord? record, StrengthLook strength)
    {
        if (captive is null) return null;

        double points = CharacterScore.Value(captive);
        int holder = CaptiveSystem.HolderOf(world, captive);
        if (strength.Settings.Scale <= 0 || holder < 0 || record is not { HasResistance: true }) return new(points, null);

        return new(points, CaptiveChecks.RefusalChance(world, captive, holder, strength.Factions, strength.Settings));
    }

    #endregion

    /// <summary>
    /// A character's cold record, if it is in the world.
    /// </summary>
    static CharacterCold? Cold(World world, CharacterId who) =>
        !who.IsNone && world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Cold(slot) : null;

    /// <summary>
    /// The bounties a ledger holds that a jail would still pay, largest first: each faction's entry with an amount, not yet claimed (the engine's
    /// <c>ArrestSystem.Claim</c> pays an entry once), and not the null key no faction books (the game's bounty panel leaves it out too).
    /// </summary>
    public static List<BountyView> BountiesOf(BountyLedger? ledger) => ledger is null
        ? []
        : [.. ledger.Entries
            .Where(e => e.Amount > 0 && !e.Claimed && e.Faction != BountyLedger.NoFaction)
            .OrderByDescending(e => e.Amount)
            .ThenBy(e => e.FactionName, StringComparer.Ordinal)
            .Select(e => new BountyView(e.FactionName, e.Amount))];

    /// <summary>
    /// The status of the pen's captive: a prisoner not yet enslaved, or the slave in or out of its cage, on a travel pole, or run away.
    /// </summary>
    static string StatusOf(World world, PenSight sight, CharacterId slave, CharacterId poled, CharacterId shown)
    {
        if (slave.IsNone && !shown.IsNone && sight.Unironed is null) return NotEnslaved;
        if (slave == sight.Slave) return Status(world, sight);

        return slave == poled ? OnPole : RanAway;
    }

    /// <summary>
    /// The status of a captive in a pen set to irons that wears none yet.
    /// </summary>
    public const string WaitingForIrons = "Waiting for leg irons";

    /// <summary>
    /// The status of a captive in a pen set to irons when no pair that fits it is at hand: not on the overseer, in the desk's drawer or in a storage
    /// of the player's in the base.
    /// </summary>
    public const string NoLegIrons = "Needs leg or hive irons: none on the overseer, in the drawer or in storage", NoHiveIrons =
        "Needs hive irons: none on the overseer, in the drawer or in storage";

    /// <summary>
    /// The status of a captive waiting for irons: none at hand fit it (only hive irons for a race that wears no shoes, leg or hive irons for any
    /// other), or the overseer is on its way with a pair.
    /// </summary>
    public static string IronsStatus(bool atHand, bool noShoes) => atHand ? WaitingForIrons : noShoes ? NoHiveIrons : NoLegIrons;

    /// <summary>
    /// <see cref="IronsStatus"/> for the captive the pen's overseer is to auto-shackle.
    /// </summary>
    static string Irons(World world, PenSight sight)
    {
        var table = world.Characters;
        if (sight.Unironed is not { } who || !table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { } captive) return WaitingForIrons;

        var overseer = Caravan.OverseerOf(world, sight.Desk.Site);
        var carrier = table.TryResolveNext(overseer, out int o) ? table.Cold(o) : null;
        bool atHand = OverseerJob.IronsFor(world, sight.Desk, carrier, captive) != IronsFrom.None;
        return IronsStatus(atHand, captive.Race?.NoShoes == true);
    }

    /// <summary>
    /// The status of a prisoner in a pen that is not the player's slave and is not to be auto-shackled.
    /// </summary>
    public const string NotEnslaved = "Prisoner, not enslaved";

    /// <summary>
    /// The status of a slave kept in its cage because it can't walk (<see cref="Cripples"/>).
    /// </summary>
    public const string CantWalk = "Can't walk, kept in the cage";

    /// <summary>
    /// The status of a caravan's slave on a travel pole.
    /// </summary>
    public const string OnPole = "On a travel pole";

    /// <summary>
    /// The status of a pen's slave who ran.
    /// </summary>
    public const string RanAway = "Ran away";

    /// <summary>
    /// The statuses of a slave out with the caravan, and of one called home that follows the overseer back.
    /// </summary>
    public const string WithCaravan = "With the caravan", ComingHome = "Coming home with the caravan", WorkingWithCaravan = "Working with the caravan";

    /// <summary>
    /// Whether a character operates a machine now.
    /// </summary>
    static bool Operates(World world, CharacterId who) => world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { Operating: true };

    /// <summary>
    /// The pen's slave who ran (the game's escaping state, still the player's), or none.
    /// </summary>
    static CharacterId Runaway(World world, Pen pen)
    {
        var who = pen.Slave == 0 ? CharacterId.None : world.LastingIds.Find(new LastingId(pen.Slave));
        if (who.IsNone || !world.Characters.TryResolveNext(who, out int slot) || !world.Characters.Next[slot].Alive) return CharacterId.None;

        return world.Characters.Cold(slot) is { SlaveState: 2 } c && Played.Faction(world, c.SlaveOwner) ? who : CharacterId.None;
    }

    /// <summary>
    /// A character's hunger, if it is in the world.
    /// </summary>
    static float? HungerOf(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot)?.Medical is { } medical ? medical.Hunger : null;

    /// <summary>
    /// What the pen's slave is doing, for the window.
    /// </summary>
    public static string Status(World world, PenSight sight)
    {
        if (sight.Slave.IsNone) return sight.Unironed is null ? NoSlave : Irons(world, sight);
        if (!sight.Inside.IsNone) return InsideStatus(world, sight);
        if (sight.Pen.OnLoan) return Loans.Status(world.GameHours, sight.Pen.LoanUntil);
        if (sight.Pen.Away && Operates(world, sight.Out)) return WorkingWithCaravan;
        if (sight.Pen.Away) return sight.Desk.Goes(sight.Pen) ? WithCaravan : ComingHome;
        if (!sight.Working) return WalkingBack;

        return world.Characters.TryResolveNext(sight.Out, out int slot) && world.Characters.Cold(slot) is { Operating: true } ? Working : GoingToWork;
    }

    /// <summary>
    /// The statuses of a slave out of its cage, or of a pen without one.
    /// </summary>
    public const string NoSlave = "No slave", WalkingBack = "Walking back to the cage", Working = "Working", GoingToWork = "Going to work";

    /// <summary>
    /// The statuses of a slave in its cage.
    /// </summary>
    public const string WaitingLetOut = "Waiting to be let out", WaitingLock = "Waiting to be locked in", WaitingFeed = "Waiting to be fed",
        NeedsIronsToTravel = "Needs locked leg irons to travel", NeedsIronsToWork = "Needs locked leg irons to work", LockedIn = "Locked in",
        NoFood = "No food in the base";

    /// <summary>
    /// A status as the window shows it: the statuses stay English (the window's colours and the tests read them) and are translated here, a
    /// loan's hours included (<see cref="Loans.Status"/>).
    /// </summary>
    public static string Shown(string status)
    {
        var loan = LoanHours().Match(status);
        if (!loan.Success) return ModText.Get(status);

        string hours = loan.Groups[1].Value;
        return hours == "1" ? ModText.Format("On loan for {1} more hour", hours) : ModText.Format("On loan for {1} more hours", hours);
    }

    /// <summary>
    /// A loan's status with its hours left.
    /// </summary>
    [GeneratedRegex(@"^On loan for (\d+) more hours?$")]
    private static partial Regex LoanHours();

    /// <summary>
    /// A slave in its cage.
    /// </summary>
    static string InsideStatus(World world, PenSight sight) => sight.Action switch
    {
        PenAction.LetOut => WaitingLetOut,
        PenAction.Lock => WaitingLock,
        PenAction.Feed => WaitingFeed,
        PenAction.Shackle => Irons(world, sight),
        _ when sight.NoFood => NoFood,
        _ when sight.HeldBack => CantWalk,
        _ when sight.Desk.OnDuty(sight.Pen) && !sight.LockedIrons => NeedsIronsToTravel,
        _ when sight.Working && !sight.LockedIrons => NeedsIronsToWork,
        _ => LockedIn,
    };

    /// <summary>
    /// The ledger's record of a character, if any.
    /// </summary>
    static CaptiveRecord? Record(World world, CharacterId who, CaptiveLedger ledger) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { LastingId.IsNone: false } c
            ? ledger.Find(c.LastingId.Value)
            : null;

    /// <summary>
    /// A cage's building name.
    /// </summary>
    public static string CageName(World world, GameDatabase data, string cage) =>
        world.Fixtures.Find(cage) is { } f && PenSight.SiteName(world, data, f.Building) is { Length: > 0 } name ? name : "Cage";

    /// <summary>
    /// The player's name for a cage's building, empty for none.
    /// </summary>
    static string CustomName(World world, Fixture cage) => world.Buildings.Find(cage.Building)?.CustomName ?? "";

    /// <summary>
    /// The lock skill score of the desk's overseer (<see cref="LockCheck.SkillOf"/>), null without one.
    /// </summary>
    static double? OverseerSkill(World world, string desk) =>
        OverseerJob.HoldersAt(world, desk) is [var slot, ..] && world.Characters.Cold(slot) is { } cold ? LockCheck.SkillOf(cold) : null;

    /// <summary>
    /// The desk's overseer's name, empty for none.
    /// </summary>
    static string Overseer(World world, string desk) =>
        OverseerJob.HoldersAt(world, desk) is [var slot, ..] ? world.Characters.Cold(slot)?.Name ?? "" : "";
}
