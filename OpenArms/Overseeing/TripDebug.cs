using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// A desk overseer as the F10 row sees it, published with the desks' views.
/// </summary>
/// <param name="Overseer">The overseer.</param>
/// <param name="Name">Its name.</param>
/// <param name="Desk">The desk's shown name.</param>
/// <param name="Mission">The mission its job gives the desk (none: the plain Overseer job).</param>
/// <param name="Trip">Whether the desk is on a trip.</param>
/// <param name="Resting">Whether the desk rests after a trip that found nothing to go to, or dealt nobody.</param>
/// <param name="Ready">The caravan slaves a trip would take (<see cref="Missions.Readies"/> and <see cref="Missions.CanLeave"/>).</param>
/// <param name="LoansOver">The loans over that a rental trip would fetch.</param>
/// <param name="WorkHours">Whether a caravan pen's work hours are on, which a mining trip works in.</param>
public sealed record MissionDebug(CharacterId Overseer, string Name, string Desk, Mission Mission, bool Trip, bool Resting, int Ready, int LoansOver,
    bool WorkHours);

/// <summary>
/// The F10 row "Open Arms: start selected overseer's trip" (docs/open-arms.md "Missions"): each selected character with a market, rental or
/// mining job at a desk sets out at once, cutting short a rest and the wait for work hours, so a sale, a loan or a mine run can be watched.
/// </summary>
public static class TripDebug
{
    /// <summary>
    /// The row's label.
    /// </summary>
    public const string Label = "Open Arms: start selected overseer's trip";

    /// <summary>
    /// Runs the row: queues the start for each selected overseer that can set out; the status line says what each does.
    /// </summary>
    public static string Run(DebugCommandContext run, IReadOnlyList<MissionDebug>? trips)
    {
        if (trips is null) return "No world is running.";
        if (run.Selected.Count == 0) return "Select an overseer first.";

        var lines = new List<string>();
        foreach (var who in run.Selected)
        {
            var trip = trips.FirstOrDefault(t => t.Overseer == who);
            if (trip is not null && Starts(trip.Mission, trip.Trip, trip.Ready, trip.LoansOver))
                run.Enqueue(new StartTripCommand(who) { Tick = run.Tick });

            lines.Add(Status(trip));
        }

        return string.Join(" ", lines.Distinct());
    }

    /// <summary>
    /// Whether a desk's trip can be started now: a mission, no trip under way, and caravan slaves to take or, for a rental, a loan to fetch.
    /// </summary>
    public static bool Starts(Mission mission, bool trip, int ready, int loansOver) =>
        mission != Mission.None && !trip && (ready > 0 || mission == Mission.Rent && loansOver > 0);

    /// <summary>
    /// What the row did for one selected character.
    /// </summary>
    public static string Status(MissionDebug? trip)
    {
        if (trip is null) return "The selected character has no overseer job at a desk.";
        if (trip.Mission == Mission.None)
            return $"{trip.Name} is the plain Overseer at {trip.Desk}: it has no trip. Give it a market, rental or mining job on the desk's menu.";
        if (trip.Trip) return $"{trip.Name} is already on its {Name(trip.Mission)} trip from {trip.Desk}.";
        if (!Starts(trip.Mission, trip.Trip, trip.Ready, trip.LoansOver))
            return $"{trip.Name} has no caravan slave ready at {trip.Desk}: tick Caravan on a pen whose slave wears locked leg irons.";

        return $"{trip.Name} sets out from {trip.Desk} on its {Name(trip.Mission)} trip with {Slaves(trip.Ready)}" + Fetches(trip) + "."
            + (trip.Resting ? " Its rest is cut short." : "") + HoursNote(trip);
    }

    /// <summary>
    /// A mission's name in the status line.
    /// </summary>
    public static string Name(Mission mission) => mission switch
    {
        Mission.Market => "market",
        Mission.Rent => "rental",
        Mission.MineCopper => "copper mining",
        Mission.MineIron => "iron mining",
        Mission.MineStone => "stone mining",
        Mission.LawEnforcement => "law enforcement",
        _ => "overseer",
    };

    /// <summary>
    /// How many slaves go.
    /// </summary>
    static string Slaves(int ready) => ready == 1 ? "1 slave" : $"{ready} slaves";

    /// <summary>
    /// The loans a rental trip fetches first.
    /// </summary>
    static string Fetches(MissionDebug trip) => trip.Mission == Mission.Rent && trip.LoansOver > 0
        ? $", fetching {trip.LoansOver} loan{(trip.LoansOver == 1 ? "" : "s")} over first"
        : "";

    /// <summary>
    /// A mining trip outside its work hours walks home once it reaches the node.
    /// </summary>
    static string HoursNote(MissionDebug trip) => Missions.Ore(trip.Mission) is not null && !trip.WorkHours
        ? " Its pens' work hours are off, so it heads home once it reaches the node."
        : "";
}
