using System.Text;

namespace OpenArms.Slavery;

/// <summary>
/// The player's part in one captive's story.
/// </summary>
public enum Bond : byte
{
    /// <summary>
    /// A player character enslaved by an NPC faction (0.4b): tracked, no volatility or resistance.
    /// </summary>
    PlayerIsSlave = 0,

    /// <summary>
    /// A slave the player's faction owns (0.4a): volatility and resistance.
    /// </summary>
    OwnedByPlayer = 1,

    /// <summary>
    /// A prisoner, no slave, held in a cage or on a pole of the player's faction: resistance only.
    /// </summary>
    HeldByPlayer = 2,
}

/// <summary>
/// How fed a captive is, as the six-hourly check reads it.
/// </summary>
public enum Fed : byte
{
    /// <summary>
    /// Fed enough.
    /// </summary>
    Fed = 0,

    /// <summary>
    /// Hungry for a while: below "well fed".
    /// </summary>
    Malnourished = 1,

    /// <summary>
    /// Starving.
    /// </summary>
    Starving = 2,
}

/// <summary>
/// One captive as a step sees it in the world.
/// </summary>
/// <param name="Id">Its lasting id.</param>
/// <param name="Bond">The player's part.</param>
/// <param name="Escaping">The game has it escaping (slave state 2).</param>
/// <param name="Healthy">At <see cref="CaptiveRules.HealthyShare"/> of its health or more.</param>
/// <param name="Fed">How fed it is.</param>
/// <param name="Down">Knocked out or unable to walk.</param>
/// <param name="CombatStat">Its best combat stat.</param>
/// <param name="Near">The lasting ids of other captives within looting distance.</param>
public readonly record struct CaptiveSeen(ulong Id, Bond Bond, bool Escaping = false, bool Healthy = false, Fed Fed = Fed.Fed, bool Down = false,
    double CombatStat = 0, IReadOnlyList<ulong>? Near = null, bool Overseen = false, double ResistanceFloor = 0);

/// <summary>
/// One captive as the ledger keeps it.
/// </summary>
public sealed class CaptiveRecord
{
    /// <summary>
    /// The player's part.
    /// </summary>
    public Bond Bond { get; set; }

    /// <summary>
    /// The game hour the ledger first saw it.
    /// </summary>
    public double Since { get; set; }

    /// <summary>
    /// Game hours held so far.
    /// </summary>
    public double Hours { get; set; }

    /// <summary>
    /// How close it is to escaping or fighting back.
    /// </summary>
    public double Volatility { get; set; } = CaptiveRules.StartVolatility;

    /// <summary>
    /// How far it still is from accepting recruitment.
    /// </summary>
    public double Resistance { get; set; } = CaptiveRules.StartResistance;

    /// <summary>
    /// The lowest its resistance falls to now: its holder's warden floor with its faction (docs/open-arms.md "Warden experience"), set at each
    /// look and not saved.
    /// </summary>
    public double ResistanceFloor { get; set; }

    /// <summary>
    /// Times it has run (the game's escaping slave state), counted on each change into it.
    /// </summary>
    public int Escapes { get; set; }

    /// <summary>
    /// It was escaping at the last step.
    /// </summary>
    public bool Escaping { get; set; }

    /// <summary>
    /// The game hour of the last talk; minus infinity before the first.
    /// </summary>
    public double LastTalk { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The game day of the last talk that lowered resistance; -1 before the first.
    /// </summary>
    public long LastSwayDay { get; set; } = -1;

    /// <summary>
    /// The game day it last practised on a lock for being restless (<see cref="CaptiveRules.Restless"/>); -1 before the first.
    /// </summary>
    public long LastPracticeDay { get; set; } = -1;

    /// <summary>
    /// The other slaves it has met today.
    /// </summary>
    public SortedSet<ulong> MetToday { get; } = [];

    /// <summary>
    /// Volatility and resistance as the current game day began.
    /// </summary>
    public (double Volatility, double Resistance) DayStart { get; set; } = (CaptiveRules.StartVolatility, CaptiveRules.StartResistance);

    /// <summary>
    /// How much each of the last <see cref="CaptiveRules.HistoryDays"/> whole days moved volatility and resistance, yesterday first.
    /// </summary>
    public List<(double Volatility, double Resistance)> Days { get; } = [];

    /// <summary>
    /// Yesterday's change, or none before a whole day has passed.
    /// </summary>
    public (double Volatility, double Resistance)? Yesterday => Days.Count > 0 ? Days[0] : null;

    /// <summary>
    /// The average daily change over the last days kept, or none before a whole day has passed.
    /// </summary>
    public (double Volatility, double Resistance)? DailyAverage =>
        Days.Count > 0 ? (Days.Average(d => d.Volatility), Days.Average(d => d.Resistance)) : null;

    /// <summary>
    /// Volatility moves for a slave the player owns.
    /// </summary>
    public bool HasVolatility => Bond == Bond.OwnedByPlayer;

    /// <summary>
    /// Resistance moves for a slave or prisoner the player holds.
    /// </summary>
    public bool HasResistance => Bond is Bond.OwnedByPlayer or Bond.HeldByPlayer;
}

/// <summary>
/// The answer to a talk.
/// </summary>
public enum TalkResult
{
    /// <summary>
    /// Too soon after the last, or no such captive: nothing changed.
    /// </summary>
    TooSoon,

    /// <summary>
    /// Volatility fell.
    /// </summary>
    Calmed,

    /// <summary>
    /// Volatility fell, and resistance too (the day's first talk).
    /// </summary>
    Swayed,
}

/// <summary>
/// The captives the player is involved with (docs/open-arms.md "Volatility and resistance"), by lasting id: the time they are held, the six-hourly
/// and daily checks, and what happens to them (damage, knockouts, meals, work, talks) move their volatility and resistance. Pure data, tested without
/// a world; <see cref="CaptiveSystem"/> feeds it.
/// </summary>
public sealed class CaptiveLedger
{
    #region Records

    /// <summary>
    /// The records, by lasting id.
    /// </summary>
    readonly SortedDictionary<ulong, CaptiveRecord> _records = [];

    /// <summary>
    /// The game hour of the last step; NaN before the first.
    /// </summary>
    double _lastHour = double.NaN;

    /// <summary>
    /// A character became a captive the player is involved with.
    /// </summary>
    public event Action<ulong, CaptiveRecord>? Taken;

    /// <summary>
    /// A slave ran (the game set it escaping).
    /// </summary>
    public event Action<ulong, CaptiveRecord>? Escaped;

    /// <summary>
    /// A captive is held no longer (freed, recruited, sold, gone); its record is dropped after this.
    /// </summary>
    public event Action<ulong, CaptiveRecord>? Released;

    /// <summary>
    /// The records, by lasting id.
    /// </summary>
    public IReadOnlyDictionary<ulong, CaptiveRecord> Records => _records;

    /// <summary>
    /// The record of a lasting id, or null.
    /// </summary>
    public CaptiveRecord? Find(ulong id) => _records.GetValueOrDefault(id);

    /// <summary>
    /// Brings the ledger up to <paramref name="now"/> (game hours) with the captives seen now: new ones are added, everyone's time counts with the
    /// checks it crossed, a change into escaping is counted, and those not seen are released.
    /// </summary>
    public void Step(double now, IReadOnlyCollection<CaptiveSeen> seen) => Step(now, seen, null);

    /// <summary>
    /// <see cref="Step(double, IReadOnlyCollection{CaptiveSeen})"/>, releasing of those not seen only the ones <paramref name="gone"/> names (null:
    /// all of them); the others keep their records, as a captive out of the loaded world or not yet loaded does.
    /// </summary>
    public void Step(double now, IReadOnlyCollection<CaptiveSeen> seen, Func<ulong, bool>? gone)
    {
        double last = _lastHour;
        _lastHour = now;

        var present = new HashSet<ulong>();
        foreach (var captive in seen)
        {
            present.Add(captive.Id);
            See(last, now, captive);
        }

        foreach (var id in _records.Keys.Where(id => !present.Contains(id) && gone?.Invoke(id) != false).ToList()) Release(id);
    }

    /// <summary>
    /// One captive seen by a step.
    /// </summary>
    void See(double last, double now, CaptiveSeen captive)
    {
        if (!_records.TryGetValue(captive.Id, out var record))
        {
            record = new CaptiveRecord { Bond = captive.Bond, Since = now, Escaping = captive.Escaping, ResistanceFloor = captive.ResistanceFloor };
            record.DayStart = (record.Volatility, record.Resistance);
            _records[captive.Id] = record;
            Taken?.Invoke(captive.Id, record);
            return;
        }

        record.Bond = captive.Bond;
        record.ResistanceFloor = captive.ResistanceFloor;
        if (!double.IsNaN(last) && now > last) Pass(record, last, now, captive);
        Meet(record, captive);
        Run(captive.Id, record, captive.Escaping);
    }

    /// <summary>
    /// Time from <paramref name="last"/> to <paramref name="now"/>: the hours, resistance's slow fall, each six-hourly check and each day crossed.
    /// </summary>
    static void Pass(CaptiveRecord record, double last, double now, CaptiveSeen captive)
    {
        double hours = now - last;
        record.Hours += hours;
        Move(record, 0, CaptiveRules.ResistancePerDay * hours / CaptiveRules.DayHours);

        long checks = Crossed(last, now, CaptiveRules.CheckHours);
        for (long i = 0; i < checks; i++) Move(record, SixHourly(captive), 0);

        long days = Crossed(last, now, CaptiveRules.DayHours);
        if (days == 0) return;

        CloseDay(record);
        Move(record, days * captive.CombatStat / CaptiveRules.CombatStatPerPoint, 0);
        record.MetToday.Clear();
    }

    /// <summary>
    /// Keeps the day that ended as yesterday's change and starts a new one.
    /// </summary>
    static void CloseDay(CaptiveRecord record)
    {
        record.Days.Insert(0, (record.Volatility - record.DayStart.Volatility, record.Resistance - record.DayStart.Resistance));
        if (record.Days.Count > CaptiveRules.HistoryDays) record.Days.RemoveAt(record.Days.Count - 1);
        record.DayStart = (record.Volatility, record.Resistance);
    }

    /// <summary>
    /// How many multiples of <paramref name="period"/> lie in (last, now].
    /// </summary>
    static long Crossed(double last, double now, double period) => (long)Math.Floor(now / period) - (long)Math.Floor(last / period);

    /// <summary>
    /// The volatility a six-hourly check adds: health, hunger and being down.
    /// </summary>
    static double SixHourly(CaptiveSeen captive)
    {
        double change = captive.Healthy ? CaptiveRules.Healthy : 0;
        if (captive.Overseen) change += CaptiveRules.Overseen;
        change += captive.Fed switch
        {
            Fed.Malnourished => CaptiveRules.Malnourished,
            Fed.Starving => CaptiveRules.Starving,
            _ => 0,
        };
        return captive.Down ? change + CaptiveRules.Down : change;
    }

    /// <summary>
    /// Other slaves nearby that it hasn't met today: each meeting raises volatility once.
    /// </summary>
    void Meet(CaptiveRecord record, CaptiveSeen captive)
    {
        foreach (var other in captive.Near ?? [])
        {
            if (other == captive.Id || Find(other) is not { HasVolatility: true }) continue;
            if (record.MetToday.Add(other)) Move(record, CaptiveRules.MeetingSlave, 0);
        }
    }

    /// <summary>
    /// Counts a change into escaping.
    /// </summary>
    void Run(ulong id, CaptiveRecord record, bool escaping)
    {
        if (escaping && !record.Escaping)
        {
            record.Escapes++;
            Escaped?.Invoke(id, record);
        }
        record.Escaping = escaping;
    }

    /// <summary>
    /// Drops a captive no longer seen.
    /// </summary>
    void Release(ulong id)
    {
        var record = _records[id];
        _records.Remove(id);
        Released?.Invoke(id, record);
    }

    /// <summary>
    /// Moves a record's numbers, each only where it applies to the record and kept within bounds.
    /// </summary>
    static void Move(CaptiveRecord record, double volatility, double resistance)
    {
        if (record.HasVolatility) record.Volatility = Math.Clamp(record.Volatility + volatility, CaptiveRules.Floor, CaptiveRules.Ceiling);
        if (record.HasResistance) record.Resistance = Math.Clamp(record.Resistance + resistance, LowestOf(record), CaptiveRules.Ceiling);
    }

    /// <summary>
    /// The lowest a record's resistance falls to: its warden floor, within the bounds.
    /// </summary>
    static double LowestOf(CaptiveRecord record) => Math.Clamp(record.ResistanceFloor, CaptiveRules.Floor, CaptiveRules.Ceiling);

    #endregion

    #region Happenings

    /// <summary>
    /// Damage taken (flesh lost): volatility and resistance fall with it.
    /// </summary>
    public void Damaged(ulong id, double damage) => With(id, r => Move(r, -damage / CaptiveRules.DamagePerVolatility,
        -damage / CaptiveRules.DamagePerResistance));

    /// <summary>
    /// Knocked out: resistance falls.
    /// </summary>
    public void KnockedOut(ulong id) => With(id, r => Move(r, 0, CaptiveRules.KnockoutResistance));

    /// <summary>
    /// A meal of this much nutrition: resistance falls.
    /// </summary>
    public void Ate(ulong id, double nutrition) => With(id, r => Move(r, 0, -nutrition / CaptiveRules.NutritionPerResistance));

    /// <summary>
    /// Game hours of slave work: volatility rises, resistance falls.
    /// </summary>
    public void Worked(ulong id, double hours) => With(id, r => Move(r, hours * CaptiveRules.WorkHourVolatility,
        -hours / CaptiveRules.WorkHoursPerResistance));

    /// <summary>
    /// Whether the captive can be talked with at <paramref name="now"/>: once each six game hours.
    /// </summary>
    public bool CanTalk(ulong id, double now) => Find(id) is { HasResistance: true } r && now - r.LastTalk >= CaptiveRules.CheckHours;

    /// <summary>
    /// A talk at <paramref name="now"/>: volatility falls, and on the day's first talk resistance too.
    /// </summary>
    public TalkResult Talk(ulong id, double now)
    {
        if (!CanTalk(id, now)) return TalkResult.TooSoon;

        var record = _records[id];
        record.LastTalk = now;
        long day = (long)Math.Floor(now / CaptiveRules.DayHours);
        bool sway = record.LastSwayDay != day;
        if (sway) record.LastSwayDay = day;

        Move(record, CaptiveRules.TalkVolatility, sway ? CaptiveRules.TalkResistance : 0);
        return sway ? TalkResult.Swayed : TalkResult.Calmed;
    }

    /// <summary>
    /// The slaves restless at <paramref name="now"/> (<see cref="CaptiveRules.Restless"/>) that have not practised on a lock yet this game day,
    /// each marked as having practised today.
    /// </summary>
    public IReadOnlyList<ulong> Practise(double now)
    {
        long day = (long)Math.Floor(now / CaptiveRules.DayHours);
        var due = _records.Where(r => CaptiveRules.Restless(r.Value) && r.Value.LastPracticeDay != day).Select(r => r.Key).ToList();
        foreach (var id in due) _records[id].LastPracticeDay = day;
        return due;
    }

    /// <summary>
    /// Runs a change on a known captive.
    /// </summary>
    void With(ulong id, Action<CaptiveRecord> change)
    {
        if (_records.TryGetValue(id, out var record)) change(record);
    }

    #endregion

    #region Saving

    /// <summary>
    /// The save layout's version.
    /// </summary>
    const int SaveVersion = 4;

    /// <summary>
    /// The layout before the day of practice, still read.
    /// </summary>
    const int NoPracticeVersion = 3;

    /// <summary>
    /// The layout before the daily history, still read.
    /// </summary>
    const int NoHistoryVersion = 2;

    /// <summary>
    /// Writes the ledger.
    /// </summary>
    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(_lastHour);
        w.Write(_records.Count);
        foreach (var (id, r) in _records)
        {
            w.Write(id);
            WriteRecord(w, r);
        }
    }

    /// <summary>
    /// One record.
    /// </summary>
    static void WriteRecord(BinaryWriter w, CaptiveRecord r)
    {
        w.Write((byte)r.Bond);
        w.Write(r.Since);
        w.Write(r.Hours);
        w.Write(r.Volatility);
        w.Write(r.Resistance);
        w.Write(r.Escapes);
        w.Write(r.Escaping);
        w.Write(r.LastTalk);
        w.Write(r.LastSwayDay);
        w.Write(r.MetToday.Count);
        foreach (var met in r.MetToday) w.Write(met);

        w.Write(r.DayStart.Volatility);
        w.Write(r.DayStart.Resistance);
        w.Write(r.Days.Count);
        foreach (var (volatility, resistance) in r.Days)
        {
            w.Write(volatility);
            w.Write(resistance);
        }

        w.Write(r.LastPracticeDay);
    }

    /// <summary>
    /// Reads a ledger <see cref="Write"/> wrote, replacing this one; another layout (the 0.3.1 beta's, or a newer one) leaves it empty.
    /// </summary>
    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        _records.Clear();
        _lastHour = double.NaN;
        int version = r.ReadInt32();
        if (version is not (SaveVersion or NoPracticeVersion or NoHistoryVersion)) return;

        _lastHour = r.ReadDouble();
        int count = r.ReadInt32();
        for (int i = 0; i < count; i++) _records[r.ReadUInt64()] = ReadRecord(r, version);
    }

    /// <summary>
    /// One record.
    /// </summary>
    static CaptiveRecord ReadRecord(BinaryReader r, int version)
    {
        var record = new CaptiveRecord
        {
            Bond = (Bond)r.ReadByte(),
            Since = r.ReadDouble(),
            Hours = r.ReadDouble(),
            Volatility = r.ReadDouble(),
            Resistance = r.ReadDouble(),
            Escapes = r.ReadInt32(),
            Escaping = r.ReadBoolean(),
            LastTalk = r.ReadDouble(),
            LastSwayDay = r.ReadInt64(),
        };
        int met = r.ReadInt32();
        for (int i = 0; i < met; i++) record.MetToday.Add(r.ReadUInt64());

        record.DayStart = (record.Volatility, record.Resistance);
        if (version == NoHistoryVersion) return record;

        record.DayStart = (r.ReadDouble(), r.ReadDouble());
        int days = r.ReadInt32();
        for (int i = 0; i < days; i++) record.Days.Add((r.ReadDouble(), r.ReadDouble()));
        if (version == NoPracticeVersion) return record;

        record.LastPracticeDay = r.ReadInt64();
        return record;
    }

    #endregion
}
