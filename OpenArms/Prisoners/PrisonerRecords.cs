namespace OpenArms.Prisoners;

/// <summary>
/// One captive as a sample of a base's mood: its volatility (a slave's only) and resistance, if the ledger has them.
/// </summary>
public readonly record struct Captive(double? Volatility, double? Resistance);

/// <summary>
/// A base's day: the hours its slaves worked by job, and its captives' mood sampled through the day.
/// </summary>
public sealed class TownDay
{
    /// <summary>
    /// Hours worked by job (<see cref="Jobs"/>).
    /// </summary>
    public Dictionary<string, double> Hours { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The sum of each sample's average volatility, and how many samples had a slave.
    /// </summary>
    public double VolatilitySum { get; set; }

    /// <summary>
    /// How many samples had a slave with a volatility.
    /// </summary>
    public int VolatilitySamples { get; set; }

    /// <summary>
    /// The sum of each sample's average resistance.
    /// </summary>
    public double ResistanceSum { get; set; }

    /// <summary>
    /// How many samples had a captive with a resistance.
    /// </summary>
    public int ResistanceSamples { get; set; }

    /// <summary>
    /// The highest volatility of any slave seen that day.
    /// </summary>
    public double Peak { get; set; }

    /// <summary>
    /// The captives held at the day's last sample.
    /// </summary>
    public int Held { get; set; }

    /// <summary>
    /// The slaves past <see cref="Slavery.CaptiveRules.RebellionThreshold"/> at the day's last sample.
    /// </summary>
    public int Restless { get; set; }

    /// <summary>
    /// The day's average volatility, null with no slave seen.
    /// </summary>
    public double? Volatility => VolatilitySamples > 0 ? VolatilitySum / VolatilitySamples : null;

    /// <summary>
    /// The day's average resistance, null with no captive seen.
    /// </summary>
    public double? Resistance => ResistanceSamples > 0 ? ResistanceSum / ResistanceSamples : null;
}

/// <summary>
/// A played faction's day of money from its slaves, by <see cref="Income"/>.
/// </summary>
public sealed class IncomeDay
{
    /// <summary>
    /// The cats of each kind.
    /// </summary>
    public long[] Cats { get; } = new long[3];
}

/// <summary>
/// The Prisoners window's records (docs/open-arms.md "Prisoners window"): for each of the player's bases (by outpost number) the last
/// <see cref="KeptDays"/> days of slave work hours by job and the captives' mood, and for each played faction its money from slaves by day. Saved
/// with the game.
/// </summary>
public sealed class PrisonerRecords
{
    /// <summary>
    /// How many days are kept, today included.
    /// </summary>
    public const int KeptDays = 30;

    /// <summary>
    /// The layout <see cref="Write"/> writes.
    /// </summary>
    const byte SaveVersion = 1;

    /// <summary>
    /// The bases' days, by outpost number, then by day.
    /// </summary>
    readonly Dictionary<int, SortedDictionary<long, TownDay>> _towns = [];

    /// <summary>
    /// The factions' money, by faction, then by day.
    /// </summary>
    readonly Dictionary<int, SortedDictionary<long, IncomeDay>> _income = [];

    /// <summary>
    /// The bases' days, by outpost number, then by day.
    /// </summary>
    public IReadOnlyDictionary<int, SortedDictionary<long, TownDay>> Towns => _towns;

    /// <summary>
    /// The factions' money, by faction, then by day.
    /// </summary>
    public IReadOnlyDictionary<int, SortedDictionary<long, IncomeDay>> Income => _income;

    /// <summary>
    /// The day a game hour falls on.
    /// </summary>
    public static long DayOf(double gameHours) => (long)Math.Floor(gameHours / 24);

    #region Recording

    /// <summary>
    /// Books <paramref name="hours"/> of <paramref name="job"/> to a base's day.
    /// </summary>
    public void Worked(int town, long day, string job, double hours)
    {
        if (hours <= 0 || job.Length == 0) return;

        var hoursByJob = Day(town, day).Hours;
        hoursByJob[job] = hoursByJob.GetValueOrDefault(job) + hours;
    }

    /// <summary>
    /// Books one sample of a base's captives to its day: the averages, the peak, and how many are held and restless now.
    /// </summary>
    public void Sample(int town, long day, IReadOnlyCollection<Captive> captives)
    {
        var d = Day(town, day);
        var volatilities = captives.Where(c => c.Volatility.HasValue).Select(c => c.Volatility!.Value).ToList();
        var resisting = captives.Where(c => c.Resistance.HasValue).Select(c => c.Resistance!.Value).ToList();
        if (volatilities.Count > 0)
        {
            d.VolatilitySum += volatilities.Average();
            d.VolatilitySamples++;
            d.Peak = Math.Max(d.Peak, volatilities.Max());
        }

        if (resisting.Count > 0)
        {
            d.ResistanceSum += resisting.Average();
            d.ResistanceSamples++;
        }

        d.Held = captives.Count;
        d.Restless = volatilities.Count(Restless);
    }

    /// <summary>
    /// Whether a slave's volatility is past the rebellion threshold (<see cref="Slavery.CaptiveRules.RebellionThreshold"/>).
    /// </summary>
    public static bool Restless(double volatility) => volatility > Slavery.CaptiveRules.RebellionThreshold;

    /// <summary>
    /// Books money a faction was paid for slaves.
    /// </summary>
    public void Earned(int faction, long day, Income kind, long cats)
    {
        if (faction < 0 || cats <= 0) return;

        if (!_income.TryGetValue(faction, out var days)) _income[faction] = days = [];
        if (!days.TryGetValue(day, out var d)) days[day] = d = new IncomeDay();
        d.Cats[(int)kind] += cats;
    }

    /// <summary>
    /// Forgets the days older than the last <see cref="KeptDays"/> up to <paramref name="today"/>, and bases with none left.
    /// </summary>
    public void Trim(long today)
    {
        long first = today - KeptDays + 1;
        Trim(_towns, first);
        Trim(_income, first);
    }

    /// <summary>
    /// A base's day, made when new.
    /// </summary>
    TownDay Day(int town, long day)
    {
        if (!_towns.TryGetValue(town, out var days)) _towns[town] = days = [];
        if (!days.TryGetValue(day, out var d)) days[day] = d = new TownDay();
        return d;
    }

    /// <summary>
    /// Drops the days before <paramref name="first"/> of each key, and keys left with none.
    /// </summary>
    static void Trim<T>(Dictionary<int, SortedDictionary<long, T>> table, long first)
    {
        foreach (var (key, days) in table.ToList())
        {
            foreach (long day in days.Keys.Where(d => d < first).ToList()) days.Remove(day);
            if (days.Count == 0) table.Remove(key);
        }
    }

    #endregion

    #region Saving

    /// <summary>
    /// Writes the records.
    /// </summary>
    public void Write(BinaryWriter w)
    {
        w.Write(SaveVersion);
        w.Write(_towns.Count);
        foreach (var (town, days) in _towns)
        {
            w.Write(town);
            w.Write(days.Count);
            foreach (var (day, d) in days) WriteDay(w, day, d);
        }

        w.Write(_income.Count);
        foreach (var (faction, days) in _income)
        {
            w.Write(faction);
            w.Write(days.Count);
            foreach (var (day, d) in days)
            {
                w.Write(day);
                foreach (long cats in d.Cats) w.Write(cats);
            }
        }
    }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote; a newer layout leaves the records empty.
    /// </summary>
    public void Read(BinaryReader r)
    {
        _towns.Clear();
        _income.Clear();
        if (r.ReadByte() != SaveVersion) return;

        int towns = r.ReadInt32();
        for (int i = 0; i < towns; i++)
        {
            var days = _towns[r.ReadInt32()] = [];
            int count = r.ReadInt32();
            for (int k = 0; k < count; k++) ReadDay(r, days);
        }

        int factions = r.ReadInt32();
        for (int i = 0; i < factions; i++)
        {
            var days = _income[r.ReadInt32()] = [];
            int count = r.ReadInt32();
            for (int k = 0; k < count; k++)
            {
                var d = days[r.ReadInt64()] = new IncomeDay();
                for (int c = 0; c < d.Cats.Length; c++) d.Cats[c] = r.ReadInt64();
            }
        }
    }

    static void WriteDay(BinaryWriter w, long day, TownDay d)
    {
        w.Write(day);
        w.Write(d.Hours.Count);
        foreach (var (job, hours) in d.Hours)
        {
            w.Write(job);
            w.Write(hours);
        }

        w.Write(d.VolatilitySum);
        w.Write(d.VolatilitySamples);
        w.Write(d.ResistanceSum);
        w.Write(d.ResistanceSamples);
        w.Write(d.Peak);
        w.Write(d.Held);
        w.Write(d.Restless);
    }

    static void ReadDay(BinaryReader r, SortedDictionary<long, TownDay> days)
    {
        var d = days[r.ReadInt64()] = new TownDay();
        int jobs = r.ReadInt32();
        for (int i = 0; i < jobs; i++) d.Hours[r.ReadString()] = r.ReadDouble();

        d.VolatilitySum = r.ReadDouble();
        d.VolatilitySamples = r.ReadInt32();
        d.ResistanceSum = r.ReadDouble();
        d.ResistanceSamples = r.ReadInt32();
        d.Peak = r.ReadDouble();
        d.Held = r.ReadInt32();
        d.Restless = r.ReadInt32();
    }

    #endregion
}
