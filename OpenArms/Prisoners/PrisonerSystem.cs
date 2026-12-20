using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Prisoners;

/// <summary>
/// Keeps the Prisoners window's records (docs/open-arms.md "Prisoners window"): every <see cref="SampleEveryTicks"/> it books the hours each desk's
/// let-out slaves spent at work, samples the captives' volatility and resistance, and books the money slaves earned (<see cref="Earnings"/>); it
/// publishes <see cref="PrisonerView"/>. Saved with the game.
/// </summary>
/// <param name="overseers">The overseer desks' system of the world running now, or null.</param>
/// <param name="ledger">The captive ledger of the world running now.</param>
public sealed class PrisonerSystem(Func<OverseerSystem?> overseers, Func<CaptiveLedger> ledger) : ISnapshotSource, IModSaveData
{
    /// <summary>
    /// Ticks between samples.
    /// </summary>
    public const int SampleEveryTicks = 30;

    /// <summary>
    /// The records.
    /// </summary>
    public PrisonerRecords Records { get; } = new();

    /// <summary>
    /// The game hour of the last sample; NaN before the first.
    /// </summary>
    double _lastHour = double.NaN;

    /// <summary>
    /// The view published last, replaced whole at each sample.
    /// </summary>
    volatile PrisonerView _view = PrisonerView.Empty;

    public void SlowWorld(World world)
    {
        if (world.Tick % SampleEveryTicks != 0) return;

        double hours = double.IsNaN(_lastHour) ? 0 : Math.Clamp(world.GameHours - _lastHour, 0, 1);
        _lastHour = world.GameHours;
        long today = PrisonerRecords.DayOf(world.GameHours);
        foreach (var (faction, kind, cats) in Earnings.Take(world)) Records.Earned(faction, today, kind, cats);

        var desks = DesksByTown(world);
        if (overseers() is { } system) Sample(world, system, desks, today, hours);

        Records.Trim(today);
        _view = Views.Of(Records, today, desks.ToDictionary(t => t.Key, t => (IReadOnlyList<string>)t.Value));
    }

    public object? Publish(World world) => _view;

    /// <summary>
    /// The overseer desks of each base a human plays, by outpost number, as site ids; desks in no base left out.
    /// </summary>
    public static Dictionary<int, List<string>> DesksByTown(World world)
    {
        var towns = new Dictionary<int, List<string>>();
        foreach (var site in world.Buildings.All)
        {
            if (site is not { Record: DeskRecords.Desk, Destroyed: false } || !Played.Faction(world, site.Owner)) continue;
            if (TownLookup.MemberTown(world, site) is not { } town) continue;

            if (!towns.TryGetValue(town.Number, out var list)) towns[town.Number] = list = [];
            list.Add(site.Id);
        }

        return towns;
    }

    /// <summary>
    /// Books each base's work hours since the last sample and samples its captives.
    /// </summary>
    void Sample(World world, OverseerSystem system, Dictionary<int, List<string>> desks, long today, double hours)
    {
        var book = ledger();
        foreach (var (town, sites) in desks)
        {
            var captives = new List<Captive>();
            var run = sites.Select(system.Board.Desks.GetValueOrDefault).OfType<Desk>();
            foreach (var sight in run.SelectMany(d => PenSight.Of(world, d)))
            {
                if (JobOf(world, system.Errands, sight) is { } job) Records.Worked(town, today, job, hours);
                if (CaptiveOf(world, book, sight) is { } captive) captives.Add(captive);
            }

            Records.Sample(town, today, captives);
        }
    }

    /// <summary>
    /// What a pen's let-out slave works at now (<see cref="Jobs"/>): time on loan, the building it operates, or its caravan's mission while it
    /// operates something that is no building; null when it is not at work.
    /// </summary>
    static string? JobOf(World world, CaravanErrands errands, PenSight sight)
    {
        if (sight.Out.IsNone || !world.Characters.TryResolveNext(sight.Out, out int slot) || world.Characters.Cold(slot) is not { } c) return null;
        if (sight.Pen.OnLoan) return Jobs.Loan;
        if (!c.Operating || c.OperateSite is not { } site) return null;

        if (world.Buildings.Find(site) is { } building) return Jobs.Building(building.Record);
        return errands.Slaves.TryGetValue(sight.Pen.Slave, out var trip) ? Jobs.Of(trip.Mission) : null;
    }

    /// <summary>
    /// The pen's captive as a mood sample: its slave (in or out) or the prisoner held in its cage, with what the ledger knows of it.
    /// </summary>
    static Captive? CaptiveOf(World world, CaptiveLedger book, PenSight sight)
    {
        var who = sight.Slave.IsNone ? PenSight.HeldIn(world, sight.Cage) : sight.Slave;
        if (who.IsNone || !world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } c) return null;

        var record = c.LastingId.IsNone ? null : book.Find(c.LastingId.Value);
        return new Captive(record is { HasVolatility: true } ? record.Volatility : null, record is { HasResistance: true } ? record.Resistance : null);
    }

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        Records.Write(w);
    }

    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        Records.Read(r);
    }
}

/// <summary>
/// Makes <see cref="PrisonerView"/> from the records.
/// </summary>
public static class Views
{
    /// <summary>
    /// The view of <paramref name="records"/> on <paramref name="today"/>, for the bases with desks (<paramref name="desks"/>, by outpost number).
    /// </summary>
    public static PrisonerView Of(PrisonerRecords records, long today, IReadOnlyDictionary<int, IReadOnlyList<string>> desks)
    {
        var towns = new Dictionary<int, TownHistory>();
        foreach (var (town, sites) in desks) towns[town] = Town(records.Towns.GetValueOrDefault(town), sites);

        var income = records.Income.ToDictionary(f => f.Key, f => (IReadOnlyList<IncomeLine>)f.Value
            .Select(d => new IncomeLine(d.Key, d.Value.Cats[(int)Income.Rent], d.Value.Cats[(int)Income.Sale], d.Value.Cats[(int)Income.Bounty]))
            .ToList());
        return new PrisonerView { Today = today, Towns = towns, Income = income };
    }

    /// <summary>
    /// One base's history.
    /// </summary>
    static TownHistory Town(SortedDictionary<long, TownDay>? days, IReadOnlyList<string> desks)
    {
        if (days is null) return new TownHistory(desks, [], []);

        var jobs = days.Values
            .SelectMany(d => d.Hours)
            .GroupBy(h => h.Key, StringComparer.Ordinal)
            .Select(g => new JobHours(g.Key, g.Sum(h => h.Value)))
            .OrderByDescending(j => j.Hours)
            .ThenBy(j => j.Job, StringComparer.Ordinal)
            .ToList();
        var moods = days
            .Select(d => new MoodDay(d.Key, d.Value.Volatility, d.Value.Resistance, d.Value.Peak, d.Value.Held, d.Value.Restless, d.Value.Hours.Values.Sum()))
            .ToList();
        return new TownHistory(desks, jobs, moods);
    }
}
