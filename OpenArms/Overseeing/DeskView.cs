using Meitou.Data.Gameplay.Bodies;
using OpenArms.Strength;

namespace OpenArms.Overseeing;

/// <summary>
/// Something a desk's window offers to pick: an id, its shown name and, for a workplace, the skill its work uses (none: <see cref="StatsEnumerated.None"/>).
/// </summary>
public sealed record Choice(string Id, string Name, StatsEnumerated Skill = StatsEnumerated.None);

/// <summary>
/// A pen as the desk's window shows it, made in the slow world (the window must not read the world).
/// </summary>
/// <param name="Cage">The cage's fixture id.</param>
/// <param name="Name">The pen's shown name.</param>
/// <param name="Custom">The name the player gave it, empty for none.</param>
/// <param name="CageName">The cage building's name.</param>
/// <param name="LockLevel">The cage's lock level now.</param>
/// <param name="Locked">Whether the cage is locked.</param>
/// <param name="Lock">How the overseer's last lock came out.</param>
/// <param name="Slave">The name of the captive the tile shows, empty for none: the pen's slave, else the prisoner held in its cage.</param>
/// <param name="Status">What the slave is doing, for the window.</param>
/// <param name="Numbers">The captive's volatility and resistance, if the ledger knows it.</param>
/// <param name="Yesterday">Yesterday's change of both, if a day has passed.</param>
/// <param name="Average">The average daily change over the last three days, if a day has passed.</param>
/// <param name="Primary">The primary work, or null.</param>
/// <param name="Start">The work hours' start.</param>
/// <param name="Stop">The work hours' end.</param>
/// <param name="Ration">How well the slave is fed.</param>
/// <param name="Hunger">The slave's hunger (0 to 3), if it has a slave.</param>
/// <param name="Follows">Whether the slave goes with the overseer's caravan.</param>
/// <param name="Skills">The slave's levels in the skills the desk's workplaces use, if the slave is in the world.</param>
/// <param name="Irons">Whether the overseer auto-shackles the captive in the cage.</param>
/// <param name="Enslaved">Whether the captive shown is the player's slave (not a prisoner).</param>
/// <param name="Quality">The cage's quality (<see cref="LockCheck.Quality"/>).</param>
/// <param name="PassChance">The desk's overseer's chance, in percent, of locking the cage well, null without an overseer.</param>
/// <param name="Auto">The auto-work list, in order (null: empty).</param>
/// <param name="BySkill">Whether the auto-work list is tried best skill first.</param>
/// <param name="Caravan">What the slave does with the overseer's caravan.</param>
public sealed record PenView(string Cage, string Name, string Custom, string CageName, int LockLevel, bool Locked, LockResult Lock, string Slave,
    string Status, (double Volatility, double Resistance)? Numbers, (double Volatility, double Resistance)? Yesterday,
    (double Volatility, double Resistance)? Average, Choice? Primary, int Start, int Stop, Ration Ration = Ration.Meals,
    float? Hunger = null, bool Follows = false, IReadOnlyDictionary<StatsEnumerated, float>? Skills = null, bool Irons = false,
    bool Enslaved = false, int Quality = 0, double? PassChance = null, IReadOnlyList<Choice>? Auto = null, bool BySkill = false,
    CaravanKind Caravan = CaravanKind.Home)
{
    /// <summary>
    /// Whether the last lock failed the overseer's check.
    /// </summary>
    public bool Sloppy => LockCheck.Failed(Lock);

    /// <summary>
    /// The bounties on the captive shown, largest first (<see cref="DeskViews.BountiesOf"/>); none for an empty cage.
    /// </summary>
    public IReadOnlyList<BountyView> Bounties { get; init; } = [];

    /// <summary>
    /// The captive's strength, null for an empty cage or while strength isn't measured.
    /// </summary>
    public CaptiveStrength? Strength { get; init; }
}

/// <summary>
/// A captive's strength as a desk shows it (docs/open-arms.md "Strength").
/// </summary>
/// <param name="Points">Its points (<see cref="CharacterScore.Value"/>).</param>
/// <param name="Refusal">The chance, in percent, that it refuses the faction holding it for strength alone; null while the check is off.</param>
public sealed record CaptiveStrength(double Points, double? Refusal);

/// <summary>
/// One faction's bounty on a captive: the faction's name and the amount in cats.
/// </summary>
public sealed record BountyView(string Faction, int Amount);

/// <summary>
/// A desk as its window shows it.
/// </summary>
/// <param name="Site">The desk's site id.</param>
/// <param name="Name">The desk's shown name.</param>
/// <param name="Overseer">The overseer's name, empty for none.</param>
/// <param name="Pens">Its pens.</param>
/// <param name="Cages">The player's cages and poles in the desk's base, nearest first, for the cage picker.</param>
/// <param name="Workplaces">The workplaces within reach.</param>
/// <param name="Problem">Why the desk's sale or loan has nowhere to go (<see cref="Desk.Problem"/>), null when it has.</param>
public sealed record DeskView(string Site, string Name, string Overseer, IReadOnlyList<PenView> Pens, IReadOnlyList<CageChoice> Cages,
    IReadOnlyList<Choice> Workplaces, string? Problem = null)
{
    /// <summary>
    /// The towns the player may pick for each dealing mission, and the one picked; empty before the first look.
    /// </summary>
    public IReadOnlyList<Destination> Destinations { get; init; } = [];

    /// <summary>
    /// The desk's caravan missions in rotation order, the one today (none on a day of base work), and whether its pens have base work.
    /// </summary>
    public IReadOnlyList<Mission> Rotation { get; init; } = [];

    /// <summary>
    /// The caravan mission today; none on a day of base work.
    /// </summary>
    public Mission Today { get; init; }

    /// <summary>
    /// The desk's faction's fighters, measured only while one of its cages holds a captive; null otherwise.
    /// </summary>
    public FactionNumbers? Fighters { get; init; }
}

/// <summary>
/// The towns a desk's player may pick for a dealing mission's trips (Configure Caravan Behavior), nearest first, and the one picked.
/// </summary>
/// <param name="Mission">The mission: market, rent or law enforcement.</param>
/// <param name="Towns">Each town's key and its name with its distance.</param>
/// <param name="Picked">The key of the town picked, null for the default.</param>
public sealed record Destination(Mission Mission, IReadOnlyList<Choice> Towns, string? Picked);

/// <summary>
/// What a desk's view shows of its caravan (<see cref="Missions.Shown"/>).
/// </summary>
public sealed record CaravanShown(IReadOnlyList<Destination> Destinations, IReadOnlyList<Mission> Rotation, Mission Today);

/// <summary>
/// A cage or pole as the desk's cage picker offers it.
/// </summary>
/// <param name="Id">The cage's fixture id.</param>
/// <param name="Name">Its shown name: the player's name for its building, else the building's.</param>
/// <param name="Occupant">Who is held in it, empty for nobody.</param>
/// <param name="Desk">The name of the desk that runs it, empty for none.</param>
/// <param name="Here">Whether the desk shown runs it.</param>
public sealed record CageChoice(string Id, string Name, string Occupant, string Desk, bool Here);
