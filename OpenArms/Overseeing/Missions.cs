using System.Globalization;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using OpenArms.Captivity;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// What a desk's overseer does with the slaves on caravan duty (docs/open-arms.md "Missions").
/// </summary>
public enum Mission : byte
{
    /// <summary>
    /// The plain overseer job: the caravan goes when the player sends it.
    /// </summary>
    None,

    /// <summary>
    /// Takes them to the nearest slaver and sells them.
    /// </summary>
    Market,

    /// <summary>
    /// Lends them to police, barracks or a merchant of a town within 11 km, and fetches them back when the loan is over.
    /// </summary>
    Rent,

    /// <summary>
    /// Works the nearest copper node with them in their work hours.
    /// </summary>
    MineCopper,

    /// <summary>
    /// Works the nearest iron node with them in their work hours.
    /// </summary>
    MineIron,

    /// <summary>
    /// Works the nearest stone node with them in their work hours.
    /// </summary>
    MineStone,

    /// <summary>
    /// Hands them in at the nearest jail of a faction not hostile to the player's, for their bounties (<see cref="Jails"/>).
    /// </summary>
    LawEnforcement,
}

/// <summary>
/// Where an overseer stands on a mission's trip.
/// </summary>
public enum TripLeg : byte
{
    /// <summary>
    /// Walking to the slaver, the borrower, the node or the jail.
    /// </summary>
    Going,

    /// <summary>
    /// Working the node with the caravan.
    /// </summary>
    Working,

    /// <summary>
    /// Walking to a slave on loan whose loan is over, to take it back.
    /// </summary>
    Fetching,

    /// <summary>
    /// Walking home to the desk.
    /// </summary>
    Returning,
}

/// <summary>
/// How an overseer on a leg keeps its caravan together.
/// </summary>
public enum Pace : byte
{
    /// <summary>
    /// Walks on: every slave is close.
    /// </summary>
    Lead,

    /// <summary>
    /// Stands and waits for a slave that fell behind.
    /// </summary>
    Wait,

    /// <summary>
    /// Walks back to a slave that fell far behind.
    /// </summary>
    GoBack,
}

/// <summary>
/// A trip stepped on the last step: its desk, its overseer and the slaves out with it, not lent.
/// </summary>
/// <param name="Site">The desk's site id.</param>
/// <param name="Overseer">The overseer.</param>
/// <param name="Slaves">The slaves out with it.</param>
/// <param name="Trip">The trip.</param>
public sealed record TripOut(string Site, CharacterId Overseer, IReadOnlyList<CharacterId> Slaves, Trip Trip);

/// <summary>
/// One desk's trip: its leg, what it walks to and when it set out on the leg.
/// </summary>
/// <param name="Leg">The leg.</param>
/// <param name="Since">The game hour the leg began.</param>
public sealed record Trip(TripLeg Leg, double Since)
{
    /// <summary>
    /// The slaver or borrower it walks to, if any.
    /// </summary>
    public CharacterId? Target { get; init; }

    /// <summary>
    /// The node it works, if any.
    /// </summary>
    public string? Node { get; init; }

    /// <summary>
    /// The jail cage it walks to, to hand its prisoners in there, if any.
    /// </summary>
    public string? Jail { get; init; }

    /// <summary>
    /// The town it walks to for a slaver or borrower, with none loaded near enough to choose (<see cref="DealerTowns"/>), if any.
    /// </summary>
    public DealerTown? Town { get; init; }

    /// <summary>
    /// The game hour it last looked for a slaver or borrower on the way to <see cref="Town"/>.
    /// </summary>
    public double Looked { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// Where it was last sent, to send it again once its target moves.
    /// </summary>
    public Vector3 SentTo { get; set; }

    /// <summary>
    /// The game hour it was last sent.
    /// </summary>
    public double SentAt { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// How it keeps its caravan together now.
    /// </summary>
    public Pace Pace { get; set; }

    /// <summary>
    /// The game hour it began waiting for, or walking back to, a slave behind.
    /// </summary>
    public double GatherSince { get; set; }

    /// <summary>
    /// The slaves it gave up gathering on this trip: they could not catch up, nor could it reach them.
    /// </summary>
    public HashSet<CharacterId> LeftBehind { get; } = [];

    /// <summary>
    /// The slave it fetches or carries (<see cref="SlaveCarry"/>), if any.
    /// </summary>
    public Carry? Carry { get; set; }

    /// <summary>
    /// Whether the overseer is fighting off an attack, so the leg waits and sends it on once the fight is over.
    /// </summary>
    public bool Fighting { get; set; }

    /// <summary>
    /// Whether the overseer stands still for a medic treating it or the slave it carries (<see cref="Missions.Tends"/>), so the leg waits.
    /// </summary>
    public bool Tended { get; set; }

    /// <summary>
    /// Why the leg last waited at home for its caravan, as logged; null while the caravan is out.
    /// </summary>
    public string? Waiting { get; set; }

    /// <summary>
    /// The town the leg heads for, as shown on the overseer's status and in its caravan's talk (<see cref="CaravanErrands"/>): the town it seeks,
    /// or the town its slaver or borrower stands in; null when there is none.
    /// </summary>
    public string? Place { get; set; }

    /// <summary>
    /// The town the overseer last called out on the road (<see cref="Missions.AnnounceHours"/>), kept from leg to leg.
    /// </summary>
    public string? Announced { get; set; }

    /// <summary>
    /// The game hour it last called out where it heads.
    /// </summary>
    public double AnnouncedAt { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The game hour KenZzz's Auto-Sleep last wanted the overseer in bed or had it there (<see cref="Missions.Sleeps"/>); NaN while it is up.
    /// </summary>
    public double BedtimeSince { get; set; } = double.NaN;

    /// <summary>
    /// Whether Auto-Sleep found the overseer no bed on this leg, so it heads home and sleeps there.
    /// </summary>
    public bool NoBed { get; set; }
}

/// <summary>
/// What a trip does about KenZzz's bedtime for its overseer (<see cref="Missions.BedtimeFor"/>).
/// </summary>
public enum BedStep : byte
{
    /// <summary>
    /// The overseer is up: the leg goes on.
    /// </summary>
    Up,

    /// <summary>
    /// Auto-Sleep wants it in bed: the trip's order is dropped, so Auto-Sleep can send it.
    /// </summary>
    Stop,

    /// <summary>
    /// On its way to bed, in bed, or waiting for Auto-Sleep to find one: the leg gives no order.
    /// </summary>
    Wait,

    /// <summary>
    /// Auto-Sleep found it no bed within <see cref="Missions.BedSearchHours"/>: it heads home.
    /// </summary>
    NoBed,
}

/// <summary>
/// What a trip does about a fight its overseer is in (<see cref="Missions.DefenceFor"/>).
/// </summary>
public enum Defence : byte
{
    /// <summary>
    /// No fight: the leg goes on.
    /// </summary>
    None,

    /// <summary>
    /// Attacked while walking or working on the trip's order: the order is dropped, so the overseer fights back as the game's AI does.
    /// </summary>
    Stop,

    /// <summary>
    /// Fighting: the leg gives no order until the fight is over.
    /// </summary>
    Wait,

    /// <summary>
    /// The fight is over: the leg sends the overseer on at once.
    /// </summary>
    Resume,
}

/// <summary>
/// Overseer missions (docs/open-arms.md "Missions"): besides the plain overseer job, the desk offers one job per mission, so the player, or Fiefdom's
/// Work tab, which lists every mod's job offers, can give an overseer a standing errand. The overseer takes the pens on caravan duty out when there
/// is work, walks them to a slaver, a borrower or a node, does the work and brings them home.
/// </summary>
/// <param name="data">The merged game data.</param>
/// <param name="population">The running world's population data (its factions' relations and dialogue), once made.</param>
/// <param name="caravan">The caravans, to work a node with the slaves.</param>
public sealed class Missions(GameDatabase data, Func<PopulationData?> population, Caravan caravan)
{
    #region Log

    /// <summary>
    /// Where each trip's decisions are written (the game's log.txt), one line each: setting out, the dealer chosen, a deal, a rest and why, the
    /// wait for its caravan, the trip's end. None: not written.
    /// </summary>
    public Action<string>? Log { get; init; }

    /// <summary>
    /// Writes one of the overseer's trip decisions.
    /// </summary>
    void Note(World world, CharacterId overseer, string what) => Log?.Invoke($"trip: {world.Characters.NameOf(overseer)} {what}");

    /// <summary>
    /// A distance in game units, in metres for the log.
    /// </summary>
    static string Metres(float units) => $"{units / 10:0} m";

    #endregion

    #region Jobs

    /// <summary>
    /// The mission jobs' types (README "Numbers"), in <see cref="Mission"/> order from <see cref="Mission.Market"/>.
    /// </summary>
    public const int MarketType = 5224, RentType = 5225, MineCopperType = 5226, MineIronType = 5227, MineStoneType = 5228, LawType = 5238;

    /// <summary>
    /// Each mission's job type, its name in the jobs panel and its caption on the desk's menu (at most <see cref="ModJobOffer.MaxCaption"/>
    /// characters, or the game refuses the offer and the mod does not start).
    /// </summary>
    public static readonly IReadOnlyList<(Mission Mission, TaskType Type, string Name, string Caption)> Jobs =
    [
        (Mission.Market, (TaskType)MarketType, ModText.Mark("Overseer: take slaves to market"), ModText.Mark("Work as: market overseer")),
        (Mission.Rent, (TaskType)RentType, ModText.Mark("Overseer: rent out slaves"), ModText.Mark("Work as: rental overseer")),
        (Mission.MineCopper, (TaskType)MineCopperType, ModText.Mark("Overseer: mine copper"), ModText.Mark("Work as: copper overseer")),
        (Mission.MineIron, (TaskType)MineIronType, ModText.Mark("Overseer: mine iron"), ModText.Mark("Work as: iron overseer")),
        (Mission.MineStone, (TaskType)MineStoneType, ModText.Mark("Overseer: mine stone"), ModText.Mark("Work as: stone overseer")),
        (Mission.LawEnforcement, (TaskType)LawType, ModText.Mark("Overseer: hand prisoners to the law"), ModText.Mark("Work as: law enforcement")),
    ];

    /// <summary>
    /// Whether a job type is the overseer job or a mission's.
    /// </summary>
    public static bool IsOverseer(TaskType type) => type == OverseerJob.Type || Jobs.Any(j => j.Type == type);

    /// <summary>
    /// The mission a job type gives; none for any other.
    /// </summary>
    public static Mission MissionOf(TaskType type) => Jobs.FirstOrDefault(j => j.Type == type).Mission;

    /// <summary>
    /// The mission a pen's caravan behaviour names; none for staying home or going with the overseer (<see cref="Desk.MissionFor"/>).
    /// </summary>
    public static Mission MissionOf(CaravanKind kind) => kind switch
    {
        CaravanKind.MineCopper => Mission.MineCopper,
        CaravanKind.MineStone => Mission.MineStone,
        CaravanKind.MineIron => Mission.MineIron,
        CaravanKind.Rent => Mission.Rent,
        CaravanKind.Sell => Mission.Market,
        CaravanKind.Police => Mission.LawEnforcement,
        _ => Mission.None,
    };

    /// <summary>
    /// The offers on the desk's menu, one per mission.
    /// </summary>
    public static IEnumerable<ModJobOffer> Offers() => Jobs.Select(j => new ModJobOffer(j.Type, [DeskRecords.Desk], j.Caption, ModJobTakers.People));

    #endregion

    #region Rules

    /// <summary>
    /// How far from the desk a renting overseer looks for a borrower: 11 km, the reach of the game's merchant visits (FACTION_CAMPAIGN
    /// <c>range far</c> 11000); with none there, the nearest.
    /// </summary>
    public const float RentRange = 110000;

    /// <summary>
    /// How near its slaver or borrower the overseer must be to deal: 20 m, so its caravan, following within a few metres, stands within the
    /// 50 m the sale and the loan reach.
    /// </summary>
    public const float DealReach = 200;

    /// <summary>
    /// How near a node the overseer is sent before it is told to work it: 30 m.
    /// </summary>
    public const float NodeReach = 300;

    /// <summary>
    /// How far its target may move before the overseer is sent again: 10 m; and how often it is sent again regardless, in game hours.
    /// </summary>
    public const float ResendDistance = 100;

    /// <summary>
    /// How often an overseer on a leg is sent again regardless, in game hours (a walk that was cut short).
    /// </summary>
    public const double ResendHours = 1;

    /// <summary>
    /// How long after its last send an overseer found standing (no walk under way: a player's order finished, or its walk was cut short) is sent
    /// on again, in game hours: long enough for the send's walk to have begun.
    /// </summary>
    public const double StoodHours = 0.02;

    /// <summary>
    /// How long a leg may take, in game hours, before the overseer gives it up and heads home: two days.
    /// </summary>
    public const double LegHours = 48;

    /// <summary>
    /// How long a desk whose trip found no slaver, borrower or node stays home before it looks again, in game hours.
    /// </summary>
    public const double RestHours = 24;

    /// <summary>
    /// How far the farthest slave of its caravan may fall behind before a leading overseer stops and waits: 15 m.
    /// </summary>
    public const float WaitDistance = 150;

    /// <summary>
    /// How far behind a slave must fall before the waiting overseer walks back to it: 30 m.
    /// </summary>
    public const float BackDistance = 300;

    /// <summary>
    /// How close the farthest slave must come before the overseer walks on again: 8 m.
    /// </summary>
    public const float GatherDistance = 80;

    /// <summary>
    /// How long an overseer waits for, or walks back to, a slave behind before it leaves that slave behind for the rest of the trip, in game
    /// hours: a quarter of an hour. A slave on a spot no walk leaves, or one the overseer cannot reach, would hold the caravan for good.
    /// </summary>
    public const double GatherHours = 0.25;

    /// <summary>
    /// Whether an overseer that has waited for, or walked back to, a slave since <paramref name="since"/> gives up on it now.
    /// </summary>
    public static bool GivesUp(double since, double now) => now - since > GatherHours;

    /// <summary>
    /// How an overseer keeps its caravan together, from how far behind its farthest slave is and how it kept it so far: it stops past
    /// <see cref="WaitDistance"/>, walks back past <see cref="BackDistance"/>, and walks on once the slave is within <see cref="GatherDistance"/>.
    /// </summary>
    public static Pace PaceFor(float farthest, Pace was) => was switch
    {
        Pace.Lead => farthest > BackDistance ? Pace.GoBack : farthest > WaitDistance ? Pace.Wait : Pace.Lead,
        Pace.Wait => farthest > BackDistance ? Pace.GoBack : farthest <= GatherDistance ? Pace.Lead : Pace.Wait,
        _ => farthest <= GatherDistance ? Pace.Lead : Pace.GoBack,
    };

    /// <summary>
    /// Whether a desk with this mission should set out now: slaves on caravan duty to sell, lend or hand in, a loan to fetch, or work hours at the
    /// node.
    /// </summary>
    public static bool ShouldSetOut(Mission mission, int ready, int loansOver, bool workHours) => mission switch
    {
        Mission.Market => ready > 0,
        Mission.Rent => ready > 0 || loansOver > 0,
        Mission.MineCopper or Mission.MineIron or Mission.MineStone => ready > 0 && workHours,
        Mission.LawEnforcement => ready > 0,
        _ => false,
    };

    /// <summary>
    /// The word a node's output names for a mining mission, or null for another mission.
    /// </summary>
    public static string? Ore(Mission mission) => mission switch
    {
        Mission.MineCopper => "copper",
        Mission.MineIron => "iron",
        Mission.MineStone => "stone",
        _ => null,
    };

    /// <summary>
    /// Whether an output item, by its name, is the ore a mining mission digs.
    /// </summary>
    public static bool Digs(Mission mission, string item) => Ore(mission) is { } ore && item.Contains(ore, StringComparison.OrdinalIgnoreCase);

    #endregion

    #region Trips

    /// <summary>
    /// Each desk's trip under way, by site id.
    /// </summary>
    readonly Dictionary<string, Trip> _trips = [];

    /// <summary>
    /// The random draw of the borrower's town.
    /// </summary>
    readonly Random _random = new(5225);

    /// <summary>
    /// Whether each dialogue carries the sale's or the loan's effect.
    /// </summary>
    readonly Dictionary<(DialogueSet, int), bool> _deals = [];

    /// <summary>
    /// The barks about slaves who can't walk.
    /// </summary>
    public Cripples Cripples { get; } = new();

    /// <summary>
    /// The game hour until which a desk whose last trip found nothing to go to stays home, by site id.
    /// </summary>
    readonly Dictionary<string, double> _resting = [];

    /// <summary>
    /// Whether a mission leads the desk's overseer now, so it makes no rounds: on a trip and its caravan out, or fetching a loan, or heading home.
    /// </summary>
    public bool Leads(Desk desk) => desk.Trip && _trips.TryGetValue(desk.Site, out var trip) && trip.Leg != TripLeg.Going;

    /// <summary>
    /// Sets each desk's mission for the day (<see cref="Plan"/>), and steps its trip.
    /// </summary>
    public void Step(World world, OverseerBoard board, IReadOnlyList<PenSight> sights, Func<Desk, bool> caravanOut)
    {
        _pacing.Clear();
        _out.Clear();
        foreach (var desk in board.Desks.Values)
        {
            var overseer = Caravan.OverseerOf(world, desk.Site);
            bool on = !overseer.IsNone && JobsOn(world, overseer);
            desk.JobMission = on ? MissionAt(world, overseer, desk.Site) : Mission.None;
            desk.Mission = on ? Plan(world, desk) : Mission.None;
            if (!Deals(desk.Mission) && Ore(desk.Mission) is null) desk.Problem = null;
            if (desk.Mission == Mission.None) Drop(world, desk, overseer);
            else StepDesk(world, board, desk, overseer, sights.Where(s => s.Desk == desk).ToList(), caravanOut(desk));
        }
    }

    /// <summary>
    /// The desk's caravan mission today (docs/open-arms.md "Caravan behaviour"): the one under way while on a trip; a rental's while a loan is
    /// over and its slave waits to be fetched; otherwise the rotation's (<see cref="Next"/>), moved on once a day. Its caravan missions are those of
    /// its pens, in pen order (<see cref="Desk.CaravanMissions"/>).
    /// </summary>
    Mission Plan(World world, Desk desk)
    {
        if (desk.Trip) return desk.Mission == Mission.None ? desk.JobMission : desk.Mission;

        var missions = desk.CaravanMissions();
        if (missions.Count == 0) return Mission.None;
        if (LoansOver(world, desk) > 0) return Mission.Rent;

        int day = Day(world.GameHours);
        if (day != desk.Day)
        {
            desk.Day = day;
            (desk.Turn, desk.BaseDay) = Next(desk.Turn, desk.BaseDay, missions.Count, desk.Pens.Any(p => Workplaces.Has(world, p)));
        }

        return desk.BaseDay || desk.Turn < 0 ? Mission.None : missions[desk.Turn % missions.Count];
    }

    /// <summary>
    /// The rotation's next day, from the last (<paramref name="turn"/> the index of the caravan mission last run, -1 for none yet): with pens that
    /// have work at the base, a day of base work follows each caravan day and the caravan missions take their turns in between; without, each day
    /// is the next caravan mission's.
    /// </summary>
    public static (int Turn, bool BaseDay) Next(int turn, bool baseDay, int missions, bool baseWork)
    {
        if (missions == 0) return (turn, true);
        if (baseWork && !baseDay) return (turn, true);

        return ((Math.Max(turn, -1) + 1) % missions, false);
    }

    /// <summary>
    /// One desk with a mission: sets out when there is work, then walks its legs.
    /// </summary>
    void StepDesk(World world, OverseerBoard board, Desk desk, CharacterId overseer, List<PenSight> sights, bool caravanOut)
    {
        bool workHours = sights.Any(s => desk.OnDuty(s.Pen) && s.Pen.Working(world.GameHours));
        if (!desk.Trip)
        {
            bool resting = _resting.TryGetValue(desk.Site, out double until) && world.GameHours < until;
            int ready = Ready(world, desk, sights), over = LoansOver(world, desk);
            Tell(world, desk, overseer);
            if (resting) return;
            if (TooTired(world, overseer) is { } tired)
            {
                desk.Problem = tired;
                return;
            }

            if (!ShouldSetOut(desk.Mission, ready, over, workHours))
            {
                desk.Problem = StaysHome(desk.Mission, sights.Any(s => Readies(desk, s.Pen)), ready, workHours);
                return;
            }

            if (NoDealer(world, desk, overseer, over)) return;

            desk.Problem = null;
            SetOut(world, desk);
            Note(world, overseer, $"sets out ({desk.Mission}): {ready} caravan slaves ready, {over} loans over");
            return;
        }

        var trip = _trips.GetValueOrDefault(desk.Site) ?? Start(world, desk);
        _out.Add(new TripOut(desk.Site, overseer, Away(sights), trip));
        if (Defends(world, overseer, trip)) return;
        if (Sleeps(world, desk, overseer, trip)) return;
        if (Tends(world, overseer, trip)) return;
        if (world.GameHours - trip.Since > LegHours && trip.Leg != TripLeg.Returning)
        {
            Note(world, overseer, $"has been on its {trip.Leg} leg over {LegHours} h and heads home");
            trip = Leg(desk, TripLeg.Returning, world);
        }

        if (Waits(world, desk, overseer, trip, sights, caravanOut)) return;
        if (trip.Leg != TripLeg.Working && Gathers(world, overseer, trip, sights)) return;

        switch (trip.Leg)
        {
            case TripLeg.Going: Go(world, board, desk, overseer, trip, sights); break;
            case TripLeg.Working: Work(world, desk, overseer, trip, workHours); break;
            case TripLeg.Fetching: Fetch(world, desk, overseer, trip, sights); break;
            case TripLeg.Returning: Return(world, desk, overseer, trip); break;
        }
    }

    /// <summary>
    /// Whether the trip's first leg waits at home for its caravan, which is not out yet (<see cref="OverseerBoard.CaravanOut"/>): the overseer makes
    /// its rounds meanwhile and lets the slaves out. A change of why is logged.
    /// </summary>
    bool Waits(World world, Desk desk, CharacterId overseer, Trip trip, List<PenSight> sights, bool caravanOut)
    {
        string? why = trip.Leg == TripLeg.Going && !caravanOut ? WaitsFor(sights.Select(s => (desk.Goes(s.Pen), s.Pen.Away, s.Action))) : null;
        if (why != trip.Waiting) Note(world, overseer, why is null ? "leads its caravan out" : "waits at home: " + why);

        trip.Waiting = why;
        return why is not null;
    }

    /// <summary>
    /// Why a trip's caravan is not out yet: slaves on caravan duty still to be let out, else none of them out of its cage.
    /// </summary>
    public static string WaitsFor(IEnumerable<(bool Goes, bool Away, PenAction Action)> pens)
    {
        var list = pens.ToList();
        int letOut = list.Count(p => p.Goes && p.Action == PenAction.LetOut);
        if (letOut > 0) return $"{letOut} caravan slaves still to be let out";

        return list.Any(p => p.Away) ? "its caravan is not out" : "no caravan slave is out of its cage";
    }

    /// <summary>
    /// Ends the trip of a desk whose overseer holds no mission job at it any more.
    /// </summary>
    void Drop(World world, Desk desk, CharacterId overseer)
    {
        if (desk.Trip) Note(world, overseer, "has its jobs turned off or no mission job at its desk any more: trip over");
        EndTrip(desk);
    }

    /// <summary>
    /// Starts a trip: the pens on caravan duty go with the overseer, and a desk with loans to fetch walks to them first.
    /// </summary>
    void SetOut(World world, Desk desk)
    {
        desk.Trip = true;
        Start(world, desk);
    }

    /// <summary>
    /// The trip's first leg.
    /// </summary>
    Trip Start(World world, Desk desk) => Leg(desk, LoansOver(world, desk) > 0 ? TripLeg.Fetching : TripLeg.Going, world);

    /// <summary>
    /// Begins a leg.
    /// </summary>
    Trip Leg(Desk desk, TripLeg leg, World world, CharacterId? target = null, string? node = null, DealerTown? town = null, string? place = null,
        string? jail = null)
    {
        var trip = new Trip(leg, world.GameHours) { Target = target, Node = node, Town = town, Place = place ?? town?.Name, Jail = jail };
        if (_trips.TryGetValue(desk.Site, out var last))
        {
            trip.LeftBehind.UnionWith(last.LeftBehind);
            trip.Carry = last.Carry;
            trip.Fighting = last.Fighting;
            trip.Tended = last.Tended;
            trip.Announced = last.Announced;
            trip.AnnouncedAt = last.AnnouncedAt;
        }

        _trips[desk.Site] = trip;
        return trip;
    }

    /// <summary>
    /// Ends a desk's trip: the pens on caravan duty stay home again.
    /// </summary>
    void EndTrip(Desk desk)
    {
        desk.Trip = false;
        _trips.Remove(desk.Site);
    }

    #endregion

    #region Shown

    /// <summary>
    /// Each desk out on a trip, as the overseer's status and its caravan's talk show it (<see cref="CaravanErrands"/>): by overseer, and by the
    /// lasting id of each slave that goes with it and is not on loan.
    /// </summary>
    public CaravanErrands Errands(World world, OverseerBoard board)
    {
        var overseers = new Dictionary<CharacterId, CaravanTrip>();
        var slaves = new Dictionary<ulong, CaravanTrip>();
        foreach (var desk in board.Desks.Values)
        {
            if (!desk.Trip || !_trips.TryGetValue(desk.Site, out var trip)) continue;

            var dealer = trip.Target is { } target ? world.Characters.NameOf(target) : null;
            var shown = new CaravanTrip(desk.Mission, trip.Leg, trip.Place, dealer, trip.Waiting is not null);
            var overseer = Caravan.OverseerOf(world, desk.Site);
            if (!overseer.IsNone) overseers[overseer] = shown;
            foreach (var pen in desk.Pens.Where(p => desk.Goes(p) && p.Slave != 0 && !p.OnLoan)) slaves[pen.Slave] = shown;
        }

        return new CaravanErrands(overseers, slaves, Lent(world, board));
    }

    /// <summary>
    /// Each slave on loan that is in the world, with whom it is lent to and until when (<see cref="CaravanErrands.OnLoan"/>).
    /// </summary>
    static Dictionary<CharacterId, string> Lent(World world, OverseerBoard board)
    {
        var lent = new Dictionary<CharacterId, string>();
        foreach (var pen in board.Desks.Values.SelectMany(d => d.Pens).Where(p => p.OnLoan && p.Slave != 0))
        {
            var slave = world.LastingIds.Find(new LastingId(pen.Slave));
            if (slave.IsNone) continue;

            var borrower = Loans.BorrowerOf(world, pen) is { } b ? world.Characters.NameOf(b) : null;
            lent[slave] = CaravanErrands.OnLoan(borrower, pen.LoanUntil);
        }

        return lent;
    }

    #endregion

    #region Debug

    /// <summary>
    /// Sets out at once the trip of the desk <paramref name="overseer"/> runs with a mission, cutting short a rest, when it has slaves to take or
    /// a loan to fetch (<see cref="TripDebug.Starts"/>); the work hours and the 24 hour rest are skipped. Asked by the F10 row.
    /// </summary>
    public void StartNow(World world, OverseerBoard board, CharacterId overseer)
    {
        var desk = board.Desks.Values.FirstOrDefault(d => d.Mission != Mission.None && !d.Trip && Caravan.OverseerOf(world, d.Site) == overseer);
        if (desk is null || !TripDebug.Starts(desk.Mission, desk.Trip, ReadyAt(world, desk), LoansOver(world, desk))) return;

        _resting.Remove(desk.Site);
        SetOut(world, desk);
    }

    /// <summary>
    /// Each desk with an overseer: its mission, whether it is on a trip or resting, and what a trip would take.
    /// </summary>
    public List<MissionDebug> Debug(World world, OverseerBoard board, IReadOnlyList<PenSight> sights)
    {
        var list = new List<MissionDebug>();
        foreach (var desk in board.Desks.Values)
        {
            var overseer = Caravan.OverseerOf(world, desk.Site);
            if (overseer.IsNone) continue;

            var own = sights.Where(s => s.Desk == desk).ToList();
            bool resting = _resting.TryGetValue(desk.Site, out double until) && world.GameHours < until;
            bool workHours = own.Any(s => desk.OnDuty(s.Pen) && s.Pen.Working(world.GameHours));
            list.Add(new MissionDebug(overseer, world.Characters.NameOf(overseer), PenSight.SiteName(world, data, desk.Site), desk.Mission, desk.Trip,
                resting, Ready(world, desk, own), LoansOver(world, desk), workHours));
        }

        return list;
    }

    /// <summary>
    /// <see cref="Ready"/> for a desk from the world now.
    /// </summary>
    static int ReadyAt(World world, Desk desk) => Ready(world, desk, PenSight.Of(world, desk));

    #endregion

    #region No dealer

    /// <summary>
    /// How often a desk with no dealer to go to looks again, in game hours.
    /// </summary>
    public const double LookAgainHours = 1;

    /// <summary>
    /// The morning, in hours of the day, when an overseer by its desk says it has nobody to deal with: from 6 to noon.
    /// </summary>
    public const double MorningFrom = 6, MorningTo = 12;

    /// <summary>
    /// The day an overseer last said so, by desk site.
    /// </summary>
    readonly Dictionary<string, int> _told = [];

    /// <summary>
    /// Whether a mission sells, lends or hands in to someone it must find first: market, rent and law enforcement.
    /// </summary>
    public static bool Deals(Mission mission) => mission is Mission.Market or Mission.Rent or Mission.LawEnforcement;

    /// <summary>
    /// Whether a desk about to set out on a sale, loan or hand-in finds nobody to go to: no slaver or borrower loaded that is friendly to the
    /// overseer, or no jail loaded, and no town that keeps one. Then the desk shows why (<see cref="Desk.Problem"/>) and looks again in
    /// <see cref="LookAgainHours"/>. A desk that first fetches its loans back sets out anyway.
    /// </summary>
    bool NoDealer(World world, Desk desk, CharacterId overseer, int loansOver)
    {
        if (!Deals(desk.Mission) || loansOver > 0) return false;
        if (Finds(world, desk, overseer) || Town(world, desk, overseer) is not null) return false;

        if (desk.Problem is null) Note(world, overseer, "stays home: nobody to deal with");
        desk.Problem = Problem(desk.Mission);
        _resting[desk.Site] = world.GameHours + LookAgainHours;
        return true;
    }

    /// <summary>
    /// Whether the mission's dealer, or jail, is loaded near enough to choose.
    /// </summary>
    bool Finds(World world, Desk desk, CharacterId overseer) =>
        desk.Mission == Mission.LawEnforcement ? Jail(world, desk, overseer) is not null : Choose(world, desk, overseer) is not null;

    /// <summary>
    /// What the desk's window says when its mission has nobody to deal with.
    /// </summary>
    public static string Problem(Mission mission) => mission switch
    {
        Mission.Market => ModText.Mark("No slaver to sell to. No slaver friendly to your overseer is near, and no town of a faction not hostile to you keeps one."),
        Mission.LawEnforcement => ModText.Mark("No jail to hand prisoners in at. No police station or barracks of a lawful faction not hostile to you is near, "
            + "and no town of one keeps a jail. A faction with a bounty on your overseer doesn't count."),
        _ => ModText.Mark("No one to rent slaves to. No borrower friendly to your overseer is near, and no town of a faction not hostile to you keeps one."),
    };

    /// <summary>
    /// Why a mining desk's caravan stays home, for the desk window: no pen on caravan duty, none of their slaves able to leave, or outside their
    /// work hours; null when it goes, and for any other mission.
    /// </summary>
    public static string? StaysHome(Mission mission, bool caravanPens, int ready, bool workHours)
    {
        if (Ore(mission) is null) return null;
        if (!caravanPens) return ModText.Mark("No slave goes mining. Pick a mining behavior under Configure Caravan Behavior on a cage.");
        if (ready == 0) return ModText.Mark("No caravan slave can go mining. It needs to be your slave in locked leg irons, or already out of its cage.");

        return workHours ? null : ModText.Mark("Mining waits for the work hours of the pens on caravan duty.");
    }

    /// <summary>
    /// What the desk window says while a mining overseer rests for want of a node of its ore.
    /// </summary>
    public static string? NoNode(Mission mission) => mission switch
    {
        Mission.MineCopper => ModText.Mark("No copper to mine. No copper node of yours or nobody's is near. The overseer looks again in a day."),
        Mission.MineIron => ModText.Mark("No iron to mine. No iron node of yours or nobody's is near. The overseer looks again in a day."),
        Mission.MineStone => ModText.Mark("No stone to mine. No stone node of yours or nobody's is near. The overseer looks again in a day."),
        _ => null,
    };

    /// <summary>
    /// Once each morning, an overseer by a desk with nobody to deal with says so (<see cref="Lines.OverseerNoSlaver"/>,
    /// <see cref="Lines.OverseerNoBorrower"/>, <see cref="Lines.OverseerNoJail"/>).
    /// </summary>
    void Tell(World world, Desk desk, CharacterId overseer)
    {
        if (!Deals(desk.Mission) || desk.Problem is null || !Tells(world.GameHours, _told.GetValueOrDefault(desk.Site, -1))) return;
        if (Distance(world, overseer, DeskSpot.Of(world, desk.Site)) > OverseerSystem.DeskReach) return;

        _told[desk.Site] = Day(world.GameHours);
        var lines = desk.Mission switch
        {
            Mission.Market => Lines.OverseerNoSlaver,
            Mission.LawEnforcement => Lines.OverseerNoJail,
            _ => Lines.OverseerNoBorrower,
        };
        world.Bark(overseer, ModText.Get(CaptiveWorld.Pick(lines, (ulong)world.Tick)));
    }

    /// <summary>
    /// Whether it is morning at <paramref name="hours"/> and the overseer has not said it today (it last did on day <paramref name="toldDay"/>).
    /// </summary>
    public static bool Tells(double hours, int toldDay)
    {
        double hour = hours - Day(hours) * 24.0;
        return hour >= MorningFrom && hour < MorningTo && Day(hours) != toldDay;
    }

    /// <summary>
    /// The day of a game hour.
    /// </summary>
    static int Day(double hours) => (int)Math.Floor(hours / 24);

    /// <summary>
    /// Whether the dealer <paramref name="dealer"/> and the overseer take each other for friends: neither regards the other as an enemy (the
    /// game's enemy test, its squad memory and faction relations, MeitouClient <c>CharacterFacts.RegardsEnemy</c>). True for anyone not in the
    /// world, which the other tests leave out.
    /// </summary>
    bool Friendly(World world, CharacterId overseer, CharacterId dealer) => Friendly(world, population()?.Relations, overseer, dealer);

    /// <summary>
    /// <see cref="Friendly(World, CharacterId, CharacterId)"/> with the faction relations <paramref name="relations"/>.
    /// </summary>
    public static bool Friendly(World world, FactionRelations? relations, CharacterId overseer, CharacterId dealer)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(overseer, out int o) || table.Cold(o) is not { } oc) return true;
        if (!table.TryResolveNext(dealer, out int d) || table.Cold(d) is not { } dc) return true;

        var memory = world.Systems.OfType<Meitou.Simulation.Dialogue.DialogueSystem>().FirstOrDefault()?.Memory;
        return !CharacterFacts.RegardsEnemy(world, memory, relations, d, dc, o, oc)
            && !CharacterFacts.RegardsEnemy(world, memory, relations, o, oc, d, dc);
    }

    #endregion

    #region Legs

    /// <summary>
    /// Walks to the slaver, the borrower, the node or the jail, and deals, starts work or hands its prisoners in there; with none to go to, heads
    /// home.
    /// </summary>
    void Go(World world, OverseerBoard board, Desk desk, CharacterId overseer, Trip trip, List<PenSight> sights)
    {
        if (Ore(desk.Mission) is not null)
        {
            GoMine(world, desk, overseer, trip);
            return;
        }

        if (desk.Mission == Mission.LawEnforcement)
        {
            GoJail(world, desk, overseer, trip, sights);
            return;
        }

        var target = trip.Target is { } chosen && Alive(world, chosen) && Friendly(world, overseer, chosen) ? chosen
            : Looks(world, trip) ? Choose(world, desk, overseer)
            : null;
        if (target is not { } them)
        {
            Seek(world, desk, overseer, trip);
            return;
        }

        var at = PositionOf(world, them);
        if (trip.Target != them)
        {
            trip = Leg(desk, TripLeg.Going, world, them, place: TownAt(at) ?? trip.Place);
            Note(world, overseer, $"heads for {world.Characters.NameOf(them)}, {Metres(Distance(world, overseer, at))} away");
        }

        if (Distance(world, overseer, at) > DealReach)
        {
            Announce(world, desk, overseer, trip);
            Send(world, overseer, trip, at);
            return;
        }

        Deal(world, board, desk, overseer, trip, them);
    }

    /// <summary>
    /// How often a trip on its way to a town looks again for a slaver or borrower loaded near enough, in game hours.
    /// </summary>
    public const double LookHours = 0.1;

    /// <summary>
    /// The towns that keep slavers or borrowers.
    /// </summary>
    readonly DealerTowns _towns = new();

    /// <summary>
    /// Whether the trip looks for a loaded slaver or borrower now: always before it heads for a town, then every <see cref="LookHours"/>.
    /// </summary>
    static bool Looks(World world, Trip trip)
    {
        if (trip.Town is null) return true;
        if (world.GameHours - trip.Looked < LookHours) return false;

        trip.Looked = world.GameHours;
        return true;
    }

    /// <summary>
    /// With no slaver or borrower loaded near enough, walks to the town that keeps one (<see cref="DealerTowns"/>), where its people load; rests
    /// when there is none, or once there and still none.
    /// </summary>
    void Seek(World world, Desk desk, CharacterId overseer, Trip trip)
    {
        string dealer = Dealer(desk.Mission);
        var town = trip.Town ?? Town(world, desk, overseer);
        if (town is null)
        {
            desk.Problem = Problem(desk.Mission);
            Rest(world, desk, overseer, $"no {dealer} is near, and no town of a faction not hostile to you keeps one");
            return;
        }

        if (trip.Town is null)
        {
            trip = Leg(desk, TripLeg.Going, world, town: town);
            Note(world, overseer, $"heads for {town.Name} to find a {dealer}, {Metres(Distance(world, overseer, town.At))} away");
        }

        if (Distance(world, overseer, town.At) > town.Reach)
        {
            Announce(world, desk, overseer, trip);
            Send(world, overseer, trip, town.At);
        }
        else Rest(world, desk, overseer, $"reached {town.Name} and found no {dealer} of a faction not hostile to you there");
    }

    /// <summary>
    /// What the mission looks for, as its log names it.
    /// </summary>
    static string Dealer(Mission mission) => mission switch
    {
        Mission.Market => "slaver",
        Mission.LawEnforcement => "jail",
        _ => "borrower",
    };

    /// <summary>
    /// The town a trip walks to for its mission's dealer: for a sale or a hand-in the nearest to the overseer, for a loan one drawn within
    /// <see cref="RentRange"/> of the desk.
    /// </summary>
    DealerTown? Town(World world, Desk desk, CharacterId overseer)
    {
        if (population() is not { } pop) return null;
        if (Picked(world, desk, overseer) is { } picked) return picked;
        if (desk.Mission == Mission.LawEnforcement) return JailTown(world, pop, overseer);

        bool market = desk.Mission == Mission.Market;
        var towns = _towns.Of(data, pop, FactionOf(world, desk), market ? SlaveSale.Sell : Loans.Lend);
        var from = market ? PositionOf(world, overseer) : world.Buildings.Find(desk.Site)?.Position ?? Vector3.Zero;
        return DealerTowns.Choose(towns, from, market ? null : RentRange, _random);
    }

    /// <summary>
    /// How many towns the caravan screen offers for a trip, and how far from the desk they may stand: the rental reach, 11 km (the nearest one is
    /// offered whatever its distance).
    /// </summary>
    public const int MostTowns = 12;

    /// <summary>
    /// The towns a desk's player may pick for a dealing mission's trips (Configure Caravan Behavior): those that keep its dealer (a slaver, a
    /// borrower, or a jail it may hand prisoners in at), within <see cref="RentRange"/> of the desk and the nearest always, nearest first.
    /// </summary>
    public List<DealerTown> Destinations(World world, Desk desk, Mission mission)
    {
        if (!Deals(mission) || population() is not { } pop || world.Buildings.Find(desk.Site) is not { } site) return [];

        var towns = mission == Mission.LawEnforcement ? LawTowns(world, pop, Caravan.OverseerOf(world, desk.Site), FactionOf(world, desk))
            : _towns.Of(data, pop, FactionOf(world, desk), mission == Mission.Market ? SlaveSale.Sell : Loans.Lend);
        return DealerTowns.InRange(towns, site.Position, RentRange, MostTowns);
    }

    /// <summary>
    /// The towns offered for each dealing mission, by desk and mission, and the game hour they were read (<see cref="Shown"/>).
    /// </summary>
    readonly Dictionary<(string Desk, Mission Mission), (double At, List<DealerTown> Towns)> _offered = [];

    /// <summary>
    /// How long the towns offered stand before they are read again, in game hours.
    /// </summary>
    const double OfferedHours = 1;

    /// <summary>
    /// What the desk's window shows of its caravan: the towns offered for each dealing mission with the one picked (read at most once an hour),
    /// the rotation's missions and today's.
    /// </summary>
    public CaravanShown Shown(World world, Desk desk)
    {
        var at = world.Buildings.Find(desk.Site)?.Position ?? Vector3.Zero;
        var destinations = new List<Destination>();
        foreach (var mission in (Mission[])[Mission.Market, Mission.Rent, Mission.LawEnforcement])
        {
            if (!_offered.TryGetValue((desk.Site, mission), out var offered) || world.GameHours - offered.At >= OfferedHours || world.GameHours < offered.At)
                _offered[(desk.Site, mission)] = offered = (world.GameHours, Destinations(world, desk, mission));

            var towns = offered.Towns.Select(t => new Choice(t.Id, $"{t.Name} ({Vector3.Distance(t.At, at) / 10000:0.0} km)")).ToList();
            destinations.Add(new Destination(mission, towns, desk.Towns.GetValueOrDefault(mission)));
        }

        return new CaravanShown(destinations, desk.CaravanMissions(), desk.Mission);
    }

    /// <summary>
    /// The town the player picked for the desk's mission today, while it still keeps the mission's dealer; null for the default.
    /// </summary>
    DealerTown? Picked(World world, Desk desk, CharacterId overseer)
    {
        if (!desk.Towns.TryGetValue(desk.Mission, out string? key) || population() is not { } pop) return null;

        var towns = desk.Mission == Mission.LawEnforcement ? LawTowns(world, pop, overseer, FactionOf(world, desk))
            : _towns.Of(data, pop, FactionOf(world, desk), desk.Mission == Mission.Market ? SlaveSale.Sell : Loans.Lend);
        return towns.FirstOrDefault(t => t.Id == key);
    }

    /// <summary>
    /// The faction a desk works for: the played faction that owns it (<see cref="Played"/>), else the host's.
    /// </summary>
    public static int FactionOf(World world, Desk desk) => FactionOf(world, desk.Site);

    /// <summary>
    /// The faction the desk at <paramref name="site"/> works for: the played faction that owns it (<see cref="Played"/>), else the host's.
    /// </summary>
    public static int FactionOf(World world, string site) =>
        world.Buildings.Find(site) is { Owner: var owner } && Played.Faction(world, owner) ? owner : world.Player.Faction;

    /// <summary>
    /// The name of the town standing at <paramref name="at"/> (<see cref="DealerTowns.At"/>), or null.
    /// </summary>
    string? TownAt(Vector3 at) => population() is { } pop ? DealerTowns.At(DealerTowns.All(pop), at) : null;

    /// <summary>
    /// How often an overseer on its way to a town calls out where it heads, in game hours.
    /// </summary>
    public const double AnnounceHours = 1;

    /// <summary>
    /// The overseer calls out the town it walks its caravan to (<see cref="Lines.OverseerToMarket"/>, <see cref="Lines.OverseerToRent"/>,
    /// <see cref="Lines.OverseerToJail"/>), or the town it fetches slaves back from (<see cref="Lines.OverseerToFetch"/>), when it first heads there
    /// and again every <see cref="AnnounceHours"/> on the road.
    /// </summary>
    static void Announce(World world, Desk desk, CharacterId overseer, Trip trip)
    {
        if (!Announces(trip.Place, trip.Announced, world.GameHours - trip.AnnouncedAt)) return;

        trip.Announced = trip.Place;
        trip.AnnouncedAt = world.GameHours;
        var lines = trip.Leg == TripLeg.Fetching ? Lines.OverseerToFetch
            : desk.Mission == Mission.Market ? Lines.OverseerToMarket
            : desk.Mission == Mission.LawEnforcement ? Lines.OverseerToJail
            : Lines.OverseerToRent;
        world.Bark(overseer, string.Format(ModText.Get(CaptiveWorld.Pick(lines, (ulong)world.Tick)), trip.Place));
    }

    /// <summary>
    /// Whether an overseer heading for <paramref name="place"/> calls it out now: it has a town to name, and it named another or none, or named
    /// this one <see cref="AnnounceHours"/> or more ago.
    /// </summary>
    public static bool Announces(string? place, string? announced, double since) =>
        place is not null && (place != announced || since >= AnnounceHours);

    /// <summary>
    /// Sells or lends the caravan's slaves to the dealer it reached, the one on the overseer's shoulder too, then heads home; rests when the dealer
    /// took nobody. One the dealer did not take is put down.
    /// </summary>
    void Deal(World world, OverseerBoard board, Desk desk, CharacterId overseer, Trip trip, CharacterId them)
    {
        long dealt = desk.Mission == Mission.Market ? SlaveSale.SellTo(world, them, FactionOf(world, desk))
            : Loans.LendTo(world, board, them, population()?.Relations, FactionOf(world, desk));
        PutDown(world, overseer, trip);
        string dealer = world.Characters.NameOf(them);
        if (RestsAfter(dealt))
        {
            Rest(world, desk, overseer, $"{dealer} took nobody (no slave of yours within {Metres(SlaveSale.Reach)} of them, or they can't deal)");
            return;
        }

        Leg(desk, TripLeg.Returning, world);
        Note(world, overseer, desk.Mission == Mission.Market ? $"sold to {dealer} for {dealt} cats and heads home"
            : $"lent {dealt} slaves to {dealer} and heads home");
    }

    /// <summary>
    /// Walks to the nearest node of the mission's ore and sets the overseer, and with it the caravan, to work it.
    /// </summary>
    void GoMine(World world, Desk desk, CharacterId overseer, Trip trip)
    {
        string? site = trip.Node is { } kept && world.Machines.Find(kept) is not null ? kept : Node(world, desk);
        if (site is null || world.Machines.Find(site) is not { } node)
        {
            desk.Problem = NoNode(desk.Mission);
            Rest(world, desk, overseer, $"no {Ore(desk.Mission)} node of yours or nobody's");
            return;
        }

        if (trip.Node != site) trip = Leg(desk, TripLeg.Going, world, node: site);
        if (Distance(world, overseer, node.Position) > NodeReach)
        {
            Send(world, overseer, trip, node.Position);
            return;
        }

        caravan.Assign(world, overseer, site);
        Leg(desk, TripLeg.Working, world, node: site).SentAt = world.GameHours;
    }

    /// <summary>
    /// Works the node while a pen on caravan duty is in its work hours; then heads home.
    /// </summary>
    void Work(World world, Desk desk, CharacterId overseer, Trip trip, bool workHours)
    {
        if (!workHours || trip.Node is not { } node)
        {
            Leg(desk, TripLeg.Returning, world);
            return;
        }

        if (caravan.Nodes.GetValueOrDefault(desk.Site) == node || world.GameHours - trip.SentAt < ResendHours) return;

        caravan.Assign(world, overseer, node);
        trip.SentAt = world.GameHours;
    }

    /// <summary>
    /// Walks to the first slave on loan whose loan is over; taking it back is <see cref="Loans.Collect"/>'s, within 10 m. With none left, goes on
    /// to deal with the slaves at hand, or heads home.
    /// </summary>
    void Fetch(World world, Desk desk, CharacterId overseer, Trip trip, List<PenSight> sights)
    {
        var over = NextLoan(world, desk, trip);
        if (over is null || Loans.SlaveSlot(world, over) is not { } slot)
        {
            Leg(desk, Ready(world, desk, sights) > 0 ? TripLeg.Going : TripLeg.Returning, world);
            return;
        }

        if (Crippled(world, over)) Cripples.Say(world, overseer, world.Characters.IdOf(slot));
        var at = world.Characters.Next[slot].Position;
        trip.Place = TownAt(at);
        Announce(world, desk, overseer, trip);
        Send(world, overseer, trip, at);
    }

    /// <summary>
    /// The next loan over to fetch: one whose slave can walk, else one who can't while the overseer can carry it and carries nobody yet.
    /// </summary>
    static Pen? NextLoan(World world, Desk desk, Trip trip)
    {
        var over = Over(world, desk).Where(p => Loans.SlaveSlot(world, p) is not null).ToList();
        if (over.FirstOrDefault(p => !Crippled(world, p)) is { } walks) return walks;

        return trip.Carry is null && OverseerCarries(world, desk) ? over.FirstOrDefault() : null;
    }

    /// <summary>
    /// Whether the overseer rests at home after a deal that sold, lent or handed in nobody (its slaves were not near the dealer, or the dealer or
    /// jail could not take them), rather than setting out to the same one again at once.
    /// </summary>
    public static bool RestsAfter(long dealt) => dealt <= 0;

    /// <summary>
    /// Walks home; once by the desk the trip ends and the slaves go back to their cages.
    /// </summary>
    void Return(World world, Desk desk, CharacterId overseer, Trip trip)
    {
        var home = DeskSpot.Of(world, desk.Site);
        if (Distance(world, overseer, home) > OverseerSystem.DeskReach)
        {
            Send(world, overseer, trip, home);
            return;
        }

        if (!Cages(world, desk, overseer, trip)) PutDown(world, overseer, trip);
        EndTrip(desk);
        Note(world, overseer, "is back by its desk: trip over");
    }

    /// <summary>
    /// Whether the character's permanent jobs are on (the jobs toggle of its panel): turning them off, or cancelling the mission job, is what ends a
    /// trip; any other order only interrupts it (<see cref="Resends"/>).
    /// </summary>
    public static bool JobsOn(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot)
        && world.Characters.Cold(slot) is { } c && (c.Orders & Meitou.Simulation.Player.CharacterOrders.Jobs) != 0;

    /// <summary>
    /// Heads home with nothing to go to, and stays there <see cref="RestHours"/> before setting out again.
    /// </summary>
    void Rest(World world, Desk desk, CharacterId overseer, string why)
    {
        _resting[desk.Site] = world.GameHours + RestHours;
        Note(world, overseer, $"heads home and rests {RestHours} h: {why}");
        Leg(desk, TripLeg.Returning, world);
    }

    /// <summary>
    /// Sends the overseer to a point, again once the point moved or a while passed.
    /// </summary>
    static void Send(World world, CharacterId overseer, Trip trip, Vector3 to)
    {
        bool moved = Vector3.Distance(trip.SentTo, to) > ResendDistance;
        double since = world.GameHours - trip.SentAt;
        if (!Resends(moved, since, Walking(world, overseer))) return;

        world.GiveOrder(overseer, TaskType.MoveCusOrdered, point: to);
        trip.SentTo = to;
        trip.SentAt = world.GameHours;
    }

    /// <summary>
    /// Whether an overseer on a leg is sent (again): its goal moved, it was last sent <see cref="ResendHours"/> ago, or it stands with no walk under
    /// way <see cref="StoodHours"/> after the last send, so a trip goes on by itself after the player's own order or anything else stopped it.
    /// </summary>
    public static bool Resends(bool moved, double since, bool walking) => moved || since >= ResendHours || !walking && since >= StoodHours;

    /// <summary>
    /// Whether the character is walking now (a walk task, its own or the player's order).
    /// </summary>
    static bool Walking(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Next[slot].Task == (byte)Meitou.Simulation.Movement.CharacterTask.GoTo;

    /// <summary>
    /// Keeps the caravan together on a leg (<see cref="PaceFor"/>): true while the overseer waits for, or walks back to, a slave that fell
    /// behind, so the leg doesn't send it on.
    /// </summary>
    bool Gathers(World world, CharacterId overseer, Trip trip, List<PenSight> sights)
    {
        if (Carries(world, overseer, trip, sights)) return true;

        var straggler = Farthest(world, overseer, sights, trip.LeftBehind);
        var was = trip.Pace;
        trip.Pace = straggler is { } far ? PaceFor(far.Distance, was) : Pace.Lead;
        if (trip.Pace != Pace.Lead && was == Pace.Lead) trip.GatherSince = world.GameHours;
        if (trip.Pace != Pace.Lead && GivesUp(trip.GatherSince, world.GameHours))
        {
            GiveUp(world, trip, straggler!.Value.Id);
            return true;
        }

        switch (trip.Pace)
        {
            case Pace.Wait when was != Pace.Wait:
                Hold(world, overseer, trip);
                return true;
            case Pace.Wait:
                return true;
            case Pace.GoBack:
                Send(world, overseer, trip, straggler!.Value.At);
                return true;
        }

        if (was != Pace.Lead) trip.SentAt = double.NegativeInfinity;
        _pacing.Add((overseer, Walkers(sights, trip.LeftBehind)));
        return false;
    }

    /// <summary>
    /// The overseers leading their caravans on this step, with the slaves out with each, for <see cref="CaravanPace"/>.
    /// </summary>
    readonly List<(CharacterId Overseer, IReadOnlyList<CharacterId> Slaves)> _pacing = [];

    /// <summary>
    /// The overseers leading their caravans on the last step (not waiting, walking back, carrying or at work), with the slaves out with each.
    /// </summary>
    public IReadOnlyList<(CharacterId Overseer, IReadOnlyList<CharacterId> Slaves)> Pacing => _pacing;

    /// <summary>
    /// The trips stepped on the last step, with their overseers and the slaves out with each.
    /// </summary>
    readonly List<TripOut> _out = [];

    /// <summary>
    /// The trips stepped on the last step, with their overseers and the slaves out with each (not lent), for <see cref="GuardCarry"/>.
    /// </summary>
    public IReadOnlyList<TripOut> Out => _out;

    /// <summary>
    /// Whether a caravan guard has taken a downed slave to carry (<see cref="GuardCarry"/>), so its overseer leaves the slave to it.
    /// </summary>
    public Func<CharacterId, bool> GuardTakes { get; set; } = _ => false;

    /// <summary>
    /// The slaves out with a caravan, not lent.
    /// </summary>
    static List<CharacterId> Away(List<PenSight> sights) =>
        sights.Where(s => s.Pen.Away && !s.Pen.OnLoan && !s.Out.IsNone).Select(s => s.Out).ToList();

    /// <summary>
    /// The slaves out with a caravan that count toward keeping it together: not lent and not left behind.
    /// </summary>
    static List<CharacterId> Walkers(List<PenSight> sights, HashSet<CharacterId> left) =>
        sights.Where(s => s.Pen.Away && !s.Pen.OnLoan && !s.Out.IsNone && !left.Contains(s.Out)).Select(s => s.Out).ToList();

    /// <summary>
    /// The slave of the caravan farthest from the overseer, and where it stands; null with none out with it. Slaves left behind on this trip
    /// don't count.
    /// </summary>
    static (CharacterId Id, float Distance, Vector3 At)? Farthest(World world, CharacterId overseer, List<PenSight> sights, HashSet<CharacterId> left)
    {
        if (!world.Characters.TryResolveNext(overseer, out int lead)) return null;

        var from = world.Characters.Next[lead].Position;
        (CharacterId Id, float Distance, Vector3 At)? farthest = null;
        foreach (var sight in sights.Where(s => s.Pen.Away && !s.Pen.OnLoan && !s.Out.IsNone && !left.Contains(s.Out)))
        {
            if (!world.Characters.TryResolveNext(sight.Out, out int slave) || !world.Characters.Next[slave].Alive) continue;

            var at = world.Characters.Next[slave].Position;
            float distance = Vector3.Distance(from, at);
            if (farthest is null || distance > farthest.Value.Distance) farthest = (sight.Out, distance, at);
        }

        return farthest;
    }

    /// <summary>
    /// Stops the overseer where it stands.
    /// </summary>
    static void Hold(World world, CharacterId overseer, Trip trip)
    {
        if (!world.Characters.TryResolveNext(overseer, out int slot)) return;

        var here = world.Characters.Next[slot].Position;
        world.GiveOrder(overseer, TaskType.MoveCusOrdered, point: here);
        trip.SentTo = here;
        trip.SentAt = world.GameHours;
    }

    #endregion

    #region Law

    /// <summary>
    /// The towns that keep jails.
    /// </summary>
    readonly Jails _jails = new();

    /// <summary>
    /// Walks the caravan to the nearest jail loaded (<see cref="Jails"/>) and hands its prisoners in there; with none loaded, walks to a town that
    /// keeps one (<see cref="Seek"/>).
    /// </summary>
    void GoJail(World world, Desk desk, CharacterId overseer, Trip trip, List<PenSight> sights)
    {
        var cage = trip.Jail is { } kept && OpenCell(world, overseer, kept) is { } still ? still
            : Looks(world, trip) ? Jail(world, desk, overseer)
            : null;
        if (cage is null)
        {
            Seek(world, desk, overseer, trip);
            return;
        }

        if (trip.Jail != cage.Id)
        {
            trip = Leg(desk, TripLeg.Going, world, jail: cage.Id, place: TownAt(cage.Position) ?? trip.Place);
            Note(world, overseer, $"heads for the jail in {trip.Place ?? "a town"}, {Metres(Distance(world, overseer, cage.Position))} away");
        }

        if (Flat(world, overseer, cage.Position) > Jails.Reach)
        {
            Announce(world, desk, overseer, trip);
            Send(world, overseer, trip, cage.Position);
            return;
        }

        HandIn(world, desk, overseer, trip, cage, sights);
    }

    /// <summary>
    /// The cage <paramref name="id"/> while it is still a free jail cage the overseer may use; null otherwise.
    /// </summary>
    Fixture? OpenCell(World world, CharacterId overseer, string id)
    {
        if (population() is not { } pop || world.Fixtures.Find(id) is not { } cage || !FixtureRegistry.IsFree(world.Characters, cage)) return null;

        return Jails.IsJail(world, pop.Relations, cage, ColdOf(world, overseer)) ? cage : null;
    }

    /// <summary>
    /// The free jail cage nearest the overseer, in the town picked for the desk's hand-ins if there is one; null with none loaded.
    /// </summary>
    Fixture? Jail(World world, Desk desk, CharacterId overseer)
    {
        if (population() is not { } pop) return null;
        if (Picked(world, desk, overseer) is not { } picked) return Jails.Nearest(world, pop.Relations, PositionOf(world, overseer), ColdOf(world, overseer));

        return Jails.Nearest(world, pop.Relations, picked.At, ColdOf(world, overseer)) is { } cage && picked.Holds(cage.Position) ? cage : null;
    }

    /// <summary>
    /// The nearest town to the overseer that keeps a jail it may hand prisoners in at (<see cref="Jails.Of"/>).
    /// </summary>
    DealerTown? JailTown(World world, PopulationData pop, CharacterId overseer) =>
        DealerTowns.Choose(LawTowns(world, pop, overseer, Played.Of(world, overseer)), PositionOf(world, overseer), null, _random);

    /// <summary>
    /// The towns that keep a jail the overseer may hand prisoners in at, for side <paramref name="side"/> (<see cref="Jails.Of"/>).
    /// </summary>
    List<DealerTown> LawTowns(World world, PopulationData pop, CharacterId overseer, int side)
    {
        var cold = ColdOf(world, overseer);
        var law = world.SystemOf<Meitou.Simulation.Crime.CrimeSystem>();
        return _jails.Of(data, pop, side, f => cold is not null && law?.IsWantedBy(cold, f) == true);
    }

    /// <summary>
    /// Hands the caravan's prisoners in at the jail (<see cref="Jails.HandOver"/>), the one on the overseer's shoulder too, then heads home; rests
    /// when the jail took nobody. One the jail did not take is put down.
    /// </summary>
    void HandIn(World world, Desk desk, CharacterId overseer, Trip trip, Fixture cage, List<PenSight> sights)
    {
        if (population() is not { } pop || !world.Characters.TryResolveNext(overseer, out int slot)) return;

        var prisoners = sights.Where(s => desk.Goes(s.Pen) && s.Pen.Away && !s.Pen.OnLoan && !s.Out.IsNone).Select(s => s.Out).ToList();
        var (jailed, paid) = Jails.HandOver(world, pop, pop.Relations, slot, cage, prisoners);
        PutDown(world, overseer, trip);
        string place = trip.Place ?? "town";
        if (RestsAfter(jailed))
        {
            Rest(world, desk, overseer, $"the jail in {place} took nobody (no prisoner of yours within {Metres(Jails.HandReach)}, or no free cell)");
            return;
        }

        world.Bark(overseer, ModText.Get(CaptiveWorld.Pick(Lines.OverseerJailed, (ulong)world.Tick)));
        Leg(desk, TripLeg.Returning, world);
        Note(world, overseer, $"handed {jailed} prisoners in at the jail in {place} for {paid} cats in bounties and heads home");
    }

    /// <summary>
    /// A character's cold record; null when it is not in the world.
    /// </summary>
    static CharacterCold? ColdOf(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Cold(slot) : null;

    /// <summary>
    /// How far a character stands from a point on the ground, height left out; infinity when it is not in the world.
    /// </summary>
    static float Flat(World world, CharacterId who, Vector3 at)
    {
        if (!world.Characters.TryResolveNext(who, out int slot)) return float.PositiveInfinity;

        var here = world.Characters.Next[slot].Position;
        return Vector2.Distance(new Vector2(here.X, here.Z), new Vector2(at.X, at.Z));
    }

    #endregion

    #region Fighting

    /// <summary>
    /// The trip's orders, which a fight takes over from: the walk of a leg, working a node, and lifting a slave.
    /// </summary>
    static readonly TaskType[] TripOrders = [TaskType.MoveCusOrdered, TaskType.OperateMachinery, TaskType.LiftPersonPlayerOrder, TaskType.FirstAidOrder];

    /// <summary>
    /// Lets the overseer fight back when attacked (<see cref="DefenceFor"/>): true while the leg must leave it alone. A player's move order makes
    /// the game ignore attackers, so a trip that kept sending one walked its overseer on through a fight.
    /// </summary>
    static bool Defends(World world, CharacterId overseer, Trip trip)
    {
        if (!world.Characters.TryResolveNext(overseer, out int slot) || world.Characters.Cold(slot) is not { } cold) return false;

        bool attacked = CharacterFacts.UnderMeleeAttack(world, slot) || cold.InCombat;
        bool ordered = cold.OrderQueue.Front is { } front && Array.IndexOf(TripOrders, front.Row) >= 0;
        switch (DefenceFor(attacked, trip.Fighting, ordered))
        {
            case Defence.Stop:
                PutDown(world, overseer, trip);
                PlayerOrders.Stop(world, slot, cold);
                trip.Fighting = true;
                return true;
            case Defence.Wait:
                trip.Fighting = true;
                return true;
            case Defence.Resume:
                trip.Fighting = false;
                trip.SentAt = double.NegativeInfinity;
                return false;
            default:
                return false;
        }
    }

    #region Bedtime with KenZzz

    /// <summary>
    /// Game hours a trip waits for KenZzz's Auto-Sleep to send its overseer to a bed before it heads home: Auto-Sleep's own retry.
    /// </summary>
    public const double BedSearchHours = 1;

    /// <summary>
    /// The default of the least stamina an overseer leads a caravan out with (Open Arms setting "Overseer Caravan Minimum Stamina").
    /// </summary>
    public const int DefaultCaravanStamina = 50;

    /// <summary>
    /// KenZzz, when loaded (<see cref="KenZzzLink.Loaded"/>); tests give their own.
    /// </summary>
    public Func<KenZzzLink?> KenZzz { get; init; } = () => KenZzzLink.Loaded;

    /// <summary>
    /// The least stamina an overseer leads a caravan out with, with KenZzz loaded.
    /// </summary>
    public Func<int> CaravanStamina { get; init; } = () => DefaultCaravanStamina;

    /// <summary>
    /// Why the overseer stays home with KenZzz loaded: Auto-Sleep has it in bed or on its way, or its stamina is under the minimum; null when it may
    /// set out, and always without KenZzz.
    /// </summary>
    string? TooTired(World world, CharacterId overseer)
    {
        if (KenZzz() is not { } link) return null;
        if (link.SentToBed(world, overseer)) return ModText.Mark("The overseer is asleep. The caravan sets out once it is up.");

        int minimum = CaravanStamina();
        if (!TooTired(link.Stamina(world, overseer), minimum)) return null;

        return ModText.Format("The overseer is too tired to lead a caravan: stamina {1}, it needs {2}.",
            Math.Ceiling(link.Stamina(world, overseer) ?? 0).ToString("0", CultureInfo.InvariantCulture), minimum.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Whether an overseer with <paramref name="stamina"/> is under <paramref name="minimum"/>; one KenZzz does not track (a robot) never is.
    /// </summary>
    public static bool TooTired(float? stamina, int minimum) => stamina is { } s && s < minimum;

    /// <summary>
    /// Leaves the overseer to KenZzz's Auto-Sleep on a trip (docs/open-arms.md "With KenZzz"): true while the leg must give no order. Once Auto-Sleep
    /// wants it in bed the trip's order is dropped (and a carried slave put down), since Auto-Sleep sends only a member with no order queued; the
    /// leg waits while it walks to bed and sleeps, and goes on once it is up. Without a bed within <see cref="BedSearchHours"/> it heads home.
    /// </summary>
    bool Sleeps(World world, Desk desk, CharacterId overseer, Trip trip)
    {
        if (trip.NoBed || KenZzz() is not { } link) return false;

        bool sent = link.SentToBed(world, overseer);
        bool wants = sent || link.WantsInBed(world, overseer);
        switch (BedtimeFor(sent, wants, world.GameHours - trip.BedtimeSince))
        {
            case BedStep.Stop:
                StopForBed(world, overseer, trip);
                return true;
            case BedStep.Wait:
                if (sent) trip.BedtimeSince = world.GameHours;
                return true;
            case BedStep.NoBed:
                Note(world, overseer, $"found no bed within {BedSearchHours} h and heads home to sleep");
                trip.NoBed = true;
                Leg(desk, TripLeg.Returning, world).NoBed = true;
                return false;
            default:
                Up(world, overseer, trip);
                return false;
        }
    }

    /// <summary>
    /// What a trip does about bedtime: <paramref name="sent"/> to bed by Auto-Sleep, Auto-Sleep <paramref name="wants"/> it in bed, and
    /// <paramref name="since"/> game hours since bedtime began (NaN: not yet).
    /// </summary>
    public static BedStep BedtimeFor(bool sent, bool wants, double since)
    {
        if (sent) return BedStep.Wait;
        if (!wants) return BedStep.Up;
        if (double.IsNaN(since)) return BedStep.Stop;

        return since >= BedSearchHours ? BedStep.NoBed : BedStep.Wait;
    }

    /// <summary>
    /// Drops the trip's order and puts a carried slave down, so Auto-Sleep sends the overseer to bed.
    /// </summary>
    void StopForBed(World world, CharacterId overseer, Trip trip)
    {
        trip.BedtimeSince = world.GameHours;
        Note(world, overseer, "stops for the night: KenZzz's Auto-Sleep wants it in bed");
        if (!world.Characters.TryResolveNext(overseer, out int slot) || world.Characters.Cold(slot) is not { } cold) return;

        PutDown(world, overseer, trip);
        bool ordered = cold.OrderQueue.Front is { } front && Array.IndexOf(TripOrders, front.Row) >= 0;
        if (ordered) PlayerOrders.Stop(world, slot, cold);
    }

    /// <summary>
    /// The overseer is up after bedtime: the leg sends it on at once.
    /// </summary>
    void Up(World world, CharacterId overseer, Trip trip)
    {
        if (double.IsNaN(trip.BedtimeSince)) return;

        Note(world, overseer, "is up again and goes on");
        trip.BedtimeSince = double.NaN;
        trip.SentAt = double.NegativeInfinity;
    }

    #endregion

    /// <summary>
    /// The characters medics are treating now, and their carriers.
    /// </summary>
    readonly Patients _patients = new();

    /// <summary>
    /// The trip's orders a medic's treatment stops: all but the overseer's own first aid, which stands it still anyway.
    /// </summary>
    static readonly TaskType[] WalkOrders = [TaskType.MoveCusOrdered, TaskType.OperateMachinery, TaskType.LiftPersonPlayerOrder];

    /// <summary>
    /// Lets a medic treat the overseer or the slave it carries (docs/open-arms.md "First aid comes first"): the game asks the overseer to stand
    /// still, but the trip's order wins over that, so the order is dropped (the slave stays on its shoulder) and the leg waits; once no medic is
    /// at it, the leg sends it on at once. True while the leg must leave it alone.
    /// </summary>
    bool Tends(World world, CharacterId overseer, Trip trip)
    {
        if (!world.Characters.TryResolveNext(overseer, out int slot) || world.Characters.Cold(slot) is not { } cold) return false;

        bool sought = _patients.Sought(world, overseer);
        bool ordered = cold.OrderQueue.Front is { } front && Array.IndexOf(WalkOrders, front.Row) >= 0;
        switch (DefenceFor(sought, trip.Tended, ordered))
        {
            case Defence.Stop:
                PlayerOrders.Stop(world, slot, cold);
                if (!trip.Tended) Note(world, overseer, "stands still for first aid");
                trip.Tended = true;
                return true;
            case Defence.Wait:
                trip.Tended = true;
                return true;
            case Defence.Resume:
                trip.Tended = false;
                trip.SentAt = double.NegativeInfinity;
                Note(world, overseer, "is done with first aid and goes on");
                return false;
            default:
                return false;
        }
    }

    /// <summary>
    /// What a trip does about a fight: an attacked overseer on one of the trip's orders drops it, one already fighting is left to fight, and once
    /// the fight is over the leg sends it on at once.
    /// </summary>
    public static Defence DefenceFor(bool attacked, bool fighting, bool ordered) =>
        attacked ? ordered ? Defence.Stop : Defence.Wait
        : fighting ? Defence.Resume
        : Defence.None;

    #endregion

    #region Carrying

    /// <summary>
    /// Stops gathering a slave it could not bring in a quarter of an hour: one running away is left behind, any other fetched
    /// (<see cref="SlaveCarry"/>).
    /// </summary>
    static void GiveUp(World world, Trip trip, CharacterId slave)
    {
        bool runs = world.Characters.TryResolveNext(slave, out int slot) && SlaveCarry.Runs(world, slot);
        if (runs || trip.Carry is not null) trip.LeftBehind.Add(slave);
        else trip.Carry = new Carry(slave, world.GameHours);

        trip.Pace = Pace.Lead;
        trip.SentAt = double.NegativeInfinity;
    }

    /// <summary>
    /// Steps the trip's carry, first starting one for a caravan slave that is down: true while the overseer fetches the slave, so the leg doesn't
    /// send it on; false with no carry or while it carries the slave on with the caravan. A slave lent meanwhile is put down and left to its borrower.
    /// </summary>
    bool Carries(World world, CharacterId overseer, Trip trip, List<PenSight> sights)
    {
        if (!world.Characters.TryResolveNext(overseer, out int lead)) return false;

        trip.Carry ??= DownedSlave(world, lead, sights, trip.LeftBehind, GuardTakes) is { } down ? new Carry(down, world.GameHours) : null;
        if (trip.Carry is not { } carry) return false;
        if (carry.LiftedAt is null && Cripples.Crippled(world, carry.Slave)) Cripples.Say(world, overseer, carry.Slave);
        if (Lent(sights, carry.Slave))
        {
            PutDown(world, overseer, trip);
            return Ended(trip);
        }

        if (!Carriable(world, carry.Slave, out int slave)) return Ended(trip);
        if (SlaveCarry.Holds(world, lead, carry.Slave))
        {
            Carried(world, lead, slave, trip, carry);
            return false;
        }

        return carry.LiftedAt is null ? Fetch(world, overseer, lead, slave, trip, carry) : Ended(trip);
    }

    /// <summary>
    /// A caravan slave out with the overseer that is knocked out or crawling and nobody carries or goes to carry, while the overseer can carry;
    /// none otherwise.
    /// </summary>
    static CharacterId? DownedSlave(World world, int lead, List<PenSight> sights, HashSet<CharacterId> left, Func<CharacterId, bool> guarded)
    {
        if (!SlaveCarry.CanCarry(world, lead)) return null;

        var table = world.Characters;
        foreach (var sight in sights.Where(s => s.Pen.Away && !s.Pen.OnLoan && !s.Out.IsNone && !left.Contains(s.Out)))
        {
            if (!table.TryResolveNext(sight.Out, out int slot) || !table.Next[slot].Alive) continue;
            if (SlaveCarry.Downed(world, slot) && table.Cold(slot)?.CarriedBy.IsNone == true && !guarded(sight.Out)) return sight.Out;
        }

        return null;
    }

    /// <summary>
    /// Whether a slave was lent since the overseer started fetching or carrying it: it keeps by its borrower now, so the carry ends.
    /// </summary>
    static bool Lent(List<PenSight> sights, CharacterId slave) => Lent(sights.Select(s => (s.Out, s.Pen.OnLoan)), slave);

    /// <summary>
    /// Whether <paramref name="slave"/> is the let-out slave of a pen on loan.
    /// </summary>
    public static bool Lent(IEnumerable<(CharacterId Out, bool OnLoan)> pens, CharacterId slave) => pens.Any(p => p.OnLoan && p.Out == slave);

    /// <summary>
    /// Whether the slave of a carry is still one to carry: in the world, alive and not running away.
    /// </summary>
    static bool Carriable(World world, CharacterId who, out int slot) =>
        world.Characters.TryResolveNext(who, out slot) && world.Characters.Next[slot].Alive && !SlaveCarry.Runs(world, slot);

    /// <summary>
    /// Walks to the slave and picks it up; when that does not happen in time, or cannot, moves the slave beside the overseer, or leaves it behind
    /// when it is too far (<see cref="SlaveCarry.StepFor"/>).
    /// </summary>
    static bool Fetch(World world, CharacterId overseer, int lead, int slave, Trip trip, Carry carry)
    {
        if (SlaveCarry.Lifting(world, lead)) return true;
        if (Bandages(world, overseer, lead, slave, trip, ref carry)) return true;

        var next = world.Characters.Next;
        float distance = Vector3.Distance(next[lead].Position, next[slave].Position);
        double hours = SlaveCarry.CanCarry(world, lead) ? world.GameHours - carry.Since : double.PositiveInfinity;
        var step = SlaveCarry.StepFor(hours, distance, carry.Moved);
        if (step == CarryStep.Lift && SlaveCarry.Lift(world, overseer, carry.Slave)) return true;
        if (step == CarryStep.Lift) step = SlaveCarry.StepFor(double.PositiveInfinity, distance, carry.Moved);

        switch (step)
        {
            case CarryStep.Move:
                SlaveCarry.Move(world, lead, slave);
                trip.Carry = carry with { Since = world.GameHours, Moved = true };
                return true;
            case CarryStep.Leave:
            case CarryStep.End when SlaveCarry.Downed(world, slave):
                trip.LeftBehind.Add(carry.Slave);
                break;
        }

        return Ended(trip);
    }

    /// <summary>
    /// Bandages a slave who can't walk before lifting it (<see cref="SlaveCarry.BandageFor"/>): true while the overseer bandages it. Without a
    /// first aid kit the order is refused and the overseer lifts it at once.
    /// </summary>
    static bool Bandages(World world, CharacterId overseer, int lead, int slave, Trip trip, ref Carry carry)
    {
        var cold = world.Characters.Cold(slave);
        bool needsAid = cold is not null && FirstAidSystem.NeedsFirstAid(world, cold);
        bool treats = world.Characters.Cold(lead)?.OrderQueue.Front is { Row: TaskType.FirstAidOrder } front && front.Target == carry.Slave;
        bool crippled = cold?.Medical is { } medical && Cripples.Crippled(medical);
        switch (SlaveCarry.BandageFor(carry.Bandaged, carry.Treating, world.GameHours, crippled, needsAid, treats))
        {
            case BandageStep.Start when world.GiveOrder(overseer, TaskType.FirstAidOrder, carry.Slave).CanRun:
                trip.Carry = carry with { Treating = world.GameHours };
                return true;
            case BandageStep.Wait:
                return true;
            case BandageStep.Start or BandageStep.Done:
                trip.Carry = carry = carry with { Bandaged = true, Since = world.GameHours };
                return false;
            default:
                return false;
        }
    }

    /// <summary>
    /// Carries the slave on, and puts it down once it can walk and is off the spot it was lifted from (<see cref="SlaveCarry.PutsDown"/>).
    /// </summary>
    static void Carried(World world, int lead, int slave, Trip trip, Carry carry)
    {
        var here = world.Characters.Next[lead].Position;
        carry.LiftedAt ??= here;
        if (!SlaveCarry.PutsDown(!SlaveCarry.Downed(world, slave), Vector3.Distance(here, carry.LiftedAt.Value))) return;

        SlaveCarry.PutDown(world, lead, slave);
        Ended(trip);
    }

    /// <summary>
    /// Puts down the slave the overseer carries home at the end of a trip.
    /// </summary>
    static void PutDown(World world, CharacterId overseer, Trip trip)
    {
        if (trip.Carry is not { } carry || !world.Characters.TryResolveNext(overseer, out int lead)) return;
        if (SlaveCarry.Holds(world, lead, carry.Slave) && world.Characters.TryResolveNext(carry.Slave, out int slave))
            SlaveCarry.PutDown(world, lead, slave);

        trip.Carry = null;
    }

    /// <summary>
    /// Puts the slave the overseer carries home into its own cage when it is missing a leg (<see cref="SlaveCarry.Cage"/>): true when it was
    /// ordered to.
    /// </summary>
    static bool Cages(World world, Desk desk, CharacterId overseer, Trip trip)
    {
        if (trip.Carry is not { } carry || !world.Characters.TryResolveNext(overseer, out int lead)) return false;
        if (!SlaveCarry.Holds(world, lead, carry.Slave) || !SlaveCarry.Cage(world, desk, overseer, carry.Slave)) return false;

        trip.Carry = null;
        return true;
    }

    /// <summary>
    /// Ends the trip's carry: the overseer leads on and the leg sends it again. False, so a step may return it.
    /// </summary>
    static bool Ended(Trip trip)
    {
        trip.Carry = null;
        trip.Pace = Pace.Lead;
        trip.SentAt = double.NegativeInfinity;
        return false;
    }

    #endregion

    #region Finding

    /// <summary>
    /// The mission of the overseer's job at the desk.
    /// </summary>
    static Mission MissionAt(World world, CharacterId overseer, string desk)
    {
        if (!world.Characters.TryResolveNext(overseer, out int slot) || world.Characters.Cold(slot)?.Jobs is not { } jobs) return Mission.None;

        return jobs.Where(j => j.Site == desk).Select(j => MissionOf(j.Type)).FirstOrDefault(m => m != Mission.None);
    }

    /// <summary>
    /// The slaver or borrower to walk to: the nearest slaver to the overseer, or a borrower drawn among those within <see cref="RentRange"/> of
    /// the desk (the nearest with none there); none of a faction hostile to the player's.
    /// </summary>
    CharacterId? Choose(World world, Desk desk, CharacterId overseer)
    {
        int effect = desk.Mission == Mission.Market ? SlaveSale.Sell : Loans.Lend;
        var from = desk.Mission == Mission.Market ? PositionOf(world, overseer) : world.Buildings.Find(desk.Site)?.Position ?? Vector3.Zero;
        var picked = Picked(world, desk, overseer);
        var found = Dealers(world, effect, overseer)
            .Where(d => picked is null || picked.Holds(d.At))
            .Select(d => (d.Id, Distance: Vector3.Distance(d.At, from)))
            .OrderBy(d => d.Distance)
            .ToList();
        if (found.Count == 0) return null;
        if (desk.Mission == Mission.Market) return found[0].Id;

        var near = found.Where(d => d.Distance <= RentRange).ToList();
        return near.Count > 0 ? near[_random.Next(near.Count)].Id : found[0].Id;
    }

    /// <summary>
    /// The living characters of other factions, not hostile to the player's, whose dialogue carries <paramref name="effect"/> (Open Arms' sale or
    /// loan, which the late data pass put on every slaver's and every merchant's, policeman's and recruiter's choices), and that neither take
    /// <paramref name="overseer"/> for an enemy nor are taken for one (<see cref="Friendly(World, CharacterId, CharacterId)"/>). A borrower is
    /// one of a squad that stays put (<see cref="Roaming"/>): a patrol or caravan would walk off with the slaves it borrowed.
    /// </summary>
    IEnumerable<(CharacterId Id, Vector3 At)> Dealers(World world, int effect, CharacterId overseer)
    {
        if (population() is not { } pop) yield break;

        var roaming = effect == Loans.Lend ? Roaming(world) : [];
        var table = world.Characters;
        int player = Played.Of(world, overseer);
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: false, SlaveState: 0, IsImprisoned: false } c) continue;
            if (c.Faction < 0 || Played.Faction(world, c.Faction) || pop.Relations.IsHostile(c.Faction, player)) continue;
            if (roaming.Contains(c.SquadId)) continue;
            if (!Deals(SlaveSale.DialogueOf(world, pop, c, slot), effect) || !Friendly(world, overseer, table.IdOf(slot))) continue;

            yield return (table.IdOf(slot), table.Next[slot].Position);
        }
    }

    /// <summary>
    /// The squads that travel from town to town: those of a roaming platoon the game has not pinned in place (MeitouClient <c>Platoon</c>, which a
    /// save marks <c>meitou roams</c>), such as patrols and caravans.
    /// </summary>
    public static HashSet<int> Roaming(World world) =>
        [.. world.Platoons.All.Where(p => p is { SquadId: >= 0, Pinned: false }).Select(p => p.SquadId)];

    /// <summary>
    /// Whether a dialogue carries the effect, remembered per dialogue.
    /// </summary>
    bool Deals(DialogueSet set, int effect)
    {
        if (_deals.TryGetValue((set, effect), out bool known)) return known;

        return _deals[(set, effect)] = set.HasEffect(effect);
    }

    /// <summary>
    /// The nearest node to the desk whose output is the mission's ore, no other faction's.
    /// </summary>
    string? Node(World world, Desk desk)
    {
        var at = world.Buildings.Find(desk.Site)?.Position ?? Vector3.Zero;
        return world.Machines.All
            .Where(m => m.Data.Function == MachineData.MineFunction && m.Data.Output is { } output && Digs(desk.Mission, data.Find(output.Item)?.Name ?? ""))
            .Where(m => world.Buildings.Find(m.Site) is { Destroyed: false } b && (b.Owner < 0 || b.Owner == FactionOf(world, desk)))
            .OrderBy(m => Vector3.Distance(m.Position, at))
            .Select(m => m.Site)
            .FirstOrDefault();
    }

    /// <summary>
    /// How many pens on caravan duty hold a slave of the player's the mission can deal (<see cref="Readies"/>) and that can come along
    /// (<see cref="CanLeave"/>; of the slaves who can't walk, only the one the trip carries, <see cref="Cripples"/>).
    /// </summary>
    static int Ready(World world, Desk desk, List<PenSight> sights) =>
        sights.Count(s => Readies(desk, s.Pen) && (!s.Crippled || s.Carried) && CanLeave(!s.Out.IsNone, s.LockedIrons) && PlayersSlave(world, s.Pen));

    /// <summary>
    /// Whether a pen's slave can come along on a trip: it is out of its cage already, or wears locked shackles, so the overseer lets it out
    /// (<see cref="OverseerBoard.ActionAt"/>). A slave without them stays in, and a trip set out for it would wait for its caravan in vain.
    /// </summary>
    public static bool CanLeave(bool outAlready, bool lockedIrons) => outAlready || lockedIrons;

    /// <summary>
    /// Whether a pen's slave counts toward setting out: it is on the desk's caravan duty today and is not on loan (a rental overseer lends every
    /// one of them).
    /// </summary>
    public static bool Readies(Desk desk, Pen pen) => desk.OnDuty(pen) && !pen.OnLoan;

    /// <summary>
    /// How many of the desk's slaves on loan have a loan that is over.
    /// </summary>
    static int LoansOver(World world, Desk desk) => Cripples.Fetchable(Over(world, desk).Select(p => Crippled(world, p)), OverseerCarries(world, desk));

    /// <summary>
    /// The desk's pens whose loan is over, their slave alive and the player's.
    /// </summary>
    static IEnumerable<Pen> Over(World world, Desk desk) => desk.Pens.Where(p => p.OnLoan && world.GameHours >= p.LoanUntil && PlayersSlave(world, p));

    /// <summary>
    /// Whether a pen's slave out of its cage can't walk.
    /// </summary>
    static bool Crippled(World world, Pen pen) => Loans.SlaveSlot(world, pen) is { } slot && world.Characters.Cold(slot)?.Medical is { } medical
        && Cripples.Crippled(medical);

    /// <summary>
    /// Whether the desk's overseer can pick up and carry someone now.
    /// </summary>
    static bool OverseerCarries(World world, Desk desk) =>
        world.Characters.TryResolveNext(Caravan.OverseerOf(world, desk.Site), out int slot) && SlaveCarry.CanCarry(world, slot);

    /// <summary>
    /// Whether a pen's slave lives and is the player's.
    /// </summary>
    static bool PlayersSlave(World world, Pen pen) =>
        Loans.SlaveSlot(world, pen) is { } slot && world.Characters.Cold(slot) is { } c && PenSight.IsPlayersSlave(world, c);

    /// <summary>
    /// Whether a character is alive in the world.
    /// </summary>
    static bool Alive(World world, CharacterId who) => world.Characters.TryResolveNext(who, out int slot) && world.Characters.Next[slot].Alive;

    /// <summary>
    /// Where a character stands; the origin when it is not in the world.
    /// </summary>
    static Vector3 PositionOf(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Next[slot].Position : Vector3.Zero;

    /// <summary>
    /// How far a character stands from a point; infinity when it is not in the world.
    /// </summary>
    static float Distance(World world, CharacterId who, Vector3 at) =>
        world.Characters.TryResolveNext(who, out int slot) ? Vector3.Distance(world.Characters.Next[slot].Position, at) : float.PositiveInfinity;

    #endregion
}
