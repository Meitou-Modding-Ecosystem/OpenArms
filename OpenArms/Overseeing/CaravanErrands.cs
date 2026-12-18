using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// What a caravan slave is being taken to do (docs/open-arms.md "Missions"), as its talk tells it: the value of dialogue condition 5233.
/// </summary>
public enum Errand
{
    /// <summary>
    /// Not on a mission's trip.
    /// </summary>
    None = 0,

    /// <summary>
    /// Being taken to market to be sold.
    /// </summary>
    Market = 1,

    /// <summary>
    /// Being taken to be lent out, or along while the overseer fetches slaves back from a loan.
    /// </summary>
    Rent = 2,

    /// <summary>
    /// Being taken to a node to mine, or mining there.
    /// </summary>
    Mine = 3,

    /// <summary>
    /// Walking home with the overseer.
    /// </summary>
    Home = 4,

    /// <summary>
    /// Being taken to a jail to be handed in.
    /// </summary>
    Law = 5,
}

/// <summary>
/// One desk's trip as shown: its mission, leg, the town it heads for, the slaver or borrower it walks to, and whether it still gathers its caravan
/// at home.
/// </summary>
/// <param name="Mission">The desk's mission.</param>
/// <param name="Leg">The trip's leg.</param>
/// <param name="Town">The town the leg heads for (<see cref="Trip.Place"/>), or null.</param>
/// <param name="Dealer">The name of the slaver or borrower it walks to, or null.</param>
/// <param name="Gathering">Whether the overseer still waits at home for its caravan to be let out.</param>
public sealed record CaravanTrip(Mission Mission, TripLeg Leg, string? Town, string? Dealer, bool Gathering)
{
    /// <summary>
    /// What the caravan's slaves are taken to do: home on the way back, a loan while fetching, else the mission's own.
    /// </summary>
    public Errand Errand => Leg switch
    {
        TripLeg.Returning => Errand.Home,
        TripLeg.Fetching => Errand.Rent,
        _ => Mission switch
        {
            Mission.Market => Errand.Market,
            Mission.Rent => Errand.Rent,
            Mission.MineCopper or Mission.MineIron or Mission.MineStone => Errand.Mine,
            Mission.LawEnforcement => Errand.Law,
            _ => Errand.None,
        },
    };
}

/// <summary>
/// The desks out on trips, published by the overseers' system for the interface and the dialogue (docs/open-arms.md "Missions"): the overseer's
/// status in its character panel ("Caravan: Taking slaves to market in Stack"), condition 5233 that picks a caravan slave's lines about its errand,
/// and the <c>/OPENARMS_TOWN/</c> token those lines name the town with. Replaced whole each step, so any thread reads one consistent copy.
/// </summary>
/// <param name="overseers">Each trip by its overseer.</param>
/// <param name="slaves">Each trip by the lasting id of each slave that goes with it.</param>
/// <param name="loans">Each slave on loan, by character, with what its status says (<see cref="OnLoan"/>); none when null.</param>
public sealed class CaravanErrands(IReadOnlyDictionary<CharacterId, CaravanTrip> overseers, IReadOnlyDictionary<ulong, CaravanTrip> slaves,
    IReadOnlyDictionary<CharacterId, string>? loans = null)
{
    #region Reading

    /// <summary>
    /// No trips.
    /// </summary>
    public static CaravanErrands Empty { get; } = new(new Dictionary<CharacterId, CaravanTrip>(), new Dictionary<ulong, CaravanTrip>());

    /// <summary>
    /// Each trip by its overseer.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, CaravanTrip> Overseers { get; } = overseers;

    /// <summary>
    /// Each trip by the lasting id of each slave that goes with it.
    /// </summary>
    public IReadOnlyDictionary<ulong, CaravanTrip> Slaves { get; } = slaves;

    /// <summary>
    /// Each slave on loan, by character, with what its status says.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, string> Loans { get; } = loans ?? new Dictionary<CharacterId, string>();

    /// <summary>
    /// The errand of the slave with lasting id <paramref name="slave"/>; none when it goes with no trip.
    /// </summary>
    public Errand ErrandOf(ulong slave) => Slaves.TryGetValue(slave, out var trip) ? trip.Errand : Errand.None;

    #endregion

    #region Status

    /// <summary>
    /// The status's label in the overseer's character panel.
    /// </summary>
    public static readonly string Label = ModText.Mark("Caravan");

    /// <summary>
    /// The status's tooltip.
    /// </summary>
    public static readonly string Tip = ModText.Mark("This overseer is out on its mission with the caravan. It goes back to the trip after any order you "
        + "give, until you turn its jobs off or take the job away.");

    /// <summary>
    /// What the overseer is doing on its trip, beside the status's label.
    /// </summary>
    public static string Doing(CaravanTrip trip)
    {
        string ore = OreShown(trip.Mission);
        return trip switch
        {
            { Leg: TripLeg.Returning } => ModText.Get("Heading home with the caravan"),
            { Leg: TripLeg.Fetching, Town: { } town } => ModText.Format("Fetching rented slaves back from {1}", town),
            { Leg: TripLeg.Fetching } => ModText.Get("Fetching slaves back from a loan"),
            { Leg: TripLeg.Working } => ModText.Format("Mining {1} with the slaves", ore),
            { Gathering: true } => Gathering(trip.Mission, ore),
            _ => Going(trip, ore),
        };
    }

    /// <summary>
    /// The ore a mining trip digs, as the panel shows it.
    /// </summary>
    static string OreShown(Mission mission) => mission switch
    {
        Mission.MineCopper => ModText.Get("copper"),
        Mission.MineIron => ModText.Get("iron"),
        Mission.MineStone => ModText.Get("stone"),
        _ => ModText.Get("ore"),
    };

    /// <summary>
    /// The overseer waiting at home for its caravan.
    /// </summary>
    static string Gathering(Mission mission, string ore) => mission switch
    {
        Mission.Market => ModText.Get("Gathering slaves for market"),
        Mission.Rent => ModText.Get("Gathering slaves to rent out"),
        Mission.LawEnforcement => ModText.Get("Gathering prisoners for the law"),
        _ => ModText.Format("Gathering slaves to mine {1}", ore),
    };

    /// <summary>
    /// The overseer on its way: the town it heads for, else the dealer it walks to, else what it looks for.
    /// </summary>
    static string Going(CaravanTrip trip, string ore) => trip.Mission switch
    {
        Mission.Market when trip.Town is { } town => ModText.Format("Taking slaves to market in {1}", town),
        Mission.Market when trip.Dealer is { } dealer => ModText.Format("Taking slaves to {1}", dealer),
        Mission.Market => ModText.Get("Looking for a slaver"),
        Mission.Rent when trip.Town is { } town => ModText.Format("Renting slaves out in {1}", town),
        Mission.Rent when trip.Dealer is { } dealer => ModText.Format("Renting slaves out to {1}", dealer),
        Mission.Rent => ModText.Get("Looking for someone to rent slaves to"),
        Mission.LawEnforcement when trip.Town is { } town => ModText.Format("Taking prisoners to the jail in {1}", town),
        Mission.LawEnforcement => ModText.Get("Looking for a jail"),
        _ => ModText.Format("Taking slaves to mine {1}", ore),
    };

    /// <summary>
    /// The status label of a slave on loan.
    /// </summary>
    public static readonly string LoanLabel = ModText.Mark("Loan");

    /// <summary>
    /// The tooltip of a slave on loan's status.
    /// </summary>
    public static readonly string LoanTip = ModText.Mark("Rented out by its overseer. The slave stays yours and goes with the borrower until the loan is "
        + "over, then the overseer walks out to fetch it home.");

    /// <summary>
    /// What a slave on loan's status says: whom it is lent to and until when (<paramref name="until"/> in game hours).
    /// </summary>
    public static string OnLoan(string? borrower, double until)
    {
        int day = (int)Math.Floor(until / 24);
        int minutes = (int)Math.Round((until - day * 24.0) * 60);
        if (minutes >= 24 * 60) (day, minutes) = (day + 1, 0);

        return ModText.Format("On loan to {1} until day {2}, {3}", borrower ?? ModText.Get("a borrower"), day, $"{minutes / 60:00}:{minutes % 60:00}");
    }

    /// <summary>
    /// The status of a character the panel shows: an overseer out on a trip, or a slave on loan; null for anyone else.
    /// </summary>
    public UiCharacterStatus? StatusOf(CharacterId character) =>
        Overseers.TryGetValue(character, out var trip) ? new UiCharacterStatus(Label, Doing(trip), Tip)
        : Loans.TryGetValue(character, out var loan) ? new UiCharacterStatus(LoanLabel, loan, LoanTip)
        : null;

    #endregion

    #region Dialogue

    /// <summary>
    /// Dialogue condition: the subject is a slave on a caravan trip, its <see cref="Errand"/> compared with the value (0 none).
    /// </summary>
    public const int OnErrand = 5233;

    /// <summary>
    /// The dialogue token a caravan slave's lines name the town with (<c>/OPENARMS_TOWN/</c>).
    /// </summary>
    public const string TownToken = "OPENARMS_TOWN";

    /// <summary>
    /// What <see cref="TownToken"/> reads when the trip has no town: the lines are written so that it fits ("to be sold in town").
    /// </summary>
    public const string NoTown = "town";

    /// <summary>
    /// Registers condition 5233; <paramref name="errands"/> gives the errands published last.
    /// </summary>
    public static void Register(ModContext context, Func<CaravanErrands> errands) =>
        context.AddDialogueCondition(OnErrand, check => check.Compare((int)ErrandOf(check.World, check.Subject, errands())));

    /// <summary>
    /// The errand of a character already given a lasting id (a condition only reads, so it never gives one); none for any other.
    /// </summary>
    static Errand ErrandOf(World world, CharacterId character, CaravanErrands errands)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(character, out int slot) || table.Cold(slot) is not { LastingId.IsNone: false } c) return Errand.None;

        return errands.ErrandOf(c.LastingId.Value);
    }

    /// <summary>
    /// The text of <see cref="TownToken"/> said by <paramref name="speaker"/> (a lasting id): its trip's town, else <see cref="NoTown"/>; null for
    /// any other token, so other mods' tokens are left to them.
    /// </summary>
    public string? Token(string token, ulong speaker)
    {
        if (token != TownToken) return null;

        return Slaves.TryGetValue(speaker, out var trip) && trip.Town is { } town ? town : NoTown;
    }

    #endregion
}
