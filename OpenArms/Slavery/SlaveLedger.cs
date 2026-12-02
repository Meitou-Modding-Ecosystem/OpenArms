using System.Text;

namespace OpenArms.Slavery;

/// <summary>
/// Which side of slavery the player is on for one slave.
/// </summary>
public enum Bond : byte
{
    /// <summary>
    /// A player character enslaved by an NPC faction (0.4b).
    /// </summary>
    PlayerIsSlave = 0,

    /// <summary>
    /// A slave the player's faction owns (0.4a).
    /// </summary>
    OwnedByPlayer = 1,
}

/// <summary>
/// One slave as the ledger keeps it.
/// </summary>
public sealed class SlaveRecord
{
    /// <summary>
    /// Which side the player is on.
    /// </summary>
    public Bond Bond { get; set; }

    /// <summary>
    /// The game hour the ledger first saw it enslaved.
    /// </summary>
    public double Since { get; set; }

    /// <summary>
    /// Game hours spent enslaved so far.
    /// </summary>
    public double Hours { get; set; }

    /// <summary>
    /// How readily it does as it is told, 0 to 100.
    /// </summary>
    public double Obedience { get; set; } = SlaveLedger.StartObedience;

    /// <summary>
    /// How much it still believes it will be free, 0 to 100.
    /// </summary>
    public double Hope { get; set; } = SlaveLedger.StartHope;

    /// <summary>
    /// Times it has run (the game's escaping slave state), counted on each change into it.
    /// </summary>
    public int Escapes { get; set; }

    /// <summary>
    /// It was escaping at the last step.
    /// </summary>
    public bool Escaping { get; set; }
}

/// <summary>
/// One enslaved character a step saw: its lasting id, its side, and whether the game has it escaping.
/// </summary>
public readonly record struct SlaveSeen(ulong Id, Bond Bond, bool Escaping);

/// <summary>
/// The slavery framework's state (docs/open-arms.md "Slavery"): a record per slave the player is involved with, by lasting id. Time spent
/// enslaved slowly raises obedience and wears hope down; the 0.4a and 0.4b features move them with <see cref="Adjust"/> and listen to the
/// changes. Pure data, so it is tested without a world; <see cref="SlaverySystem"/> feeds it.
/// </summary>
public sealed class SlaveLedger
{
    #region Records

    /// <summary>
    /// Where obedience and hope start.
    /// </summary>
    public const double StartObedience = 20, StartHope = 60;

    /// <summary>
    /// How much each game hour enslaved adds to obedience and takes from hope.
    /// </summary>
    public const double ObediencePerHour = 0.5, HopePerHour = 0.25;

    /// <summary>
    /// The records, by lasting id.
    /// </summary>
    readonly SortedDictionary<ulong, SlaveRecord> _records = [];

    /// <summary>
    /// The game hour of the last step; NaN before the first.
    /// </summary>
    double _lastHour = double.NaN;

    /// <summary>
    /// A character became a slave the player is involved with.
    /// </summary>
    public event Action<ulong, SlaveRecord>? Enslaved;

    /// <summary>
    /// A slave ran (the game set it escaping).
    /// </summary>
    public event Action<ulong, SlaveRecord>? Escaped;

    /// <summary>
    /// A slave is a slave no longer (freed, sold on, gone); its record is dropped after this.
    /// </summary>
    public event Action<ulong, SlaveRecord>? Freed;

    /// <summary>
    /// The records, by lasting id.
    /// </summary>
    public IReadOnlyDictionary<ulong, SlaveRecord> Records => _records;

    /// <summary>
    /// The record of a lasting id, or null.
    /// </summary>
    public SlaveRecord? Find(ulong id) => _records.GetValueOrDefault(id);

    /// <summary>
    /// Brings the ledger up to <paramref name="now"/> (game hours) with the slaves seen now: new ones are added, everyone's time counts and
    /// drifts, a change into escaping is counted, and those not seen are freed.
    /// </summary>
    public void Step(double now, IReadOnlyCollection<SlaveSeen> seen)
    {
        double hours = double.IsNaN(_lastHour) ? 0 : Math.Max(0, now - _lastHour);
        _lastHour = now;

        var present = new HashSet<ulong>();
        foreach (var slave in seen)
        {
            present.Add(slave.Id);
            See(now, hours, slave);
        }

        foreach (var id in _records.Keys.Where(id => !present.Contains(id)).ToList()) Free(id);
    }

    /// <summary>
    /// Moves a slave's obedience and hope, each kept within 0 to 100. False when the ledger has no such slave.
    /// </summary>
    public bool Adjust(ulong id, double obedience, double hope)
    {
        if (!_records.TryGetValue(id, out var record)) return false;

        record.Obedience = Math.Clamp(record.Obedience + obedience, 0, 100);
        record.Hope = Math.Clamp(record.Hope + hope, 0, 100);
        return true;
    }

    /// <summary>
    /// One slave seen by a step.
    /// </summary>
    void See(double now, double hours, SlaveSeen slave)
    {
        if (!_records.TryGetValue(slave.Id, out var record))
        {
            record = new SlaveRecord { Bond = slave.Bond, Since = now, Escaping = slave.Escaping };
            _records[slave.Id] = record;
            Enslaved?.Invoke(slave.Id, record);
            return;
        }

        record.Bond = slave.Bond;
        record.Hours += hours;
        Adjust(slave.Id, ObediencePerHour * hours, -HopePerHour * hours);
        if (slave.Escaping && !record.Escaping)
        {
            record.Escapes++;
            Escaped?.Invoke(slave.Id, record);
        }
        record.Escaping = slave.Escaping;
    }

    /// <summary>
    /// Drops a slave no longer seen.
    /// </summary>
    void Free(ulong id)
    {
        var record = _records[id];
        _records.Remove(id);
        Freed?.Invoke(id, record);
    }

    #endregion

    #region Saving

    /// <summary>
    /// The save layout's version.
    /// </summary>
    const int SaveVersion = 1;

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
            w.Write((byte)r.Bond);
            w.Write(r.Since);
            w.Write(r.Hours);
            w.Write(r.Obedience);
            w.Write(r.Hope);
            w.Write(r.Escapes);
            w.Write(r.Escaping);
        }
    }

    /// <summary>
    /// Reads a ledger <see cref="Write"/> wrote, replacing this one; a newer layout leaves it empty.
    /// </summary>
    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        _records.Clear();
        _lastHour = double.NaN;
        if (r.ReadInt32() is < 1 or > SaveVersion) return;

        _lastHour = r.ReadDouble();
        int count = r.ReadInt32();
        for (int i = 0; i < count; i++) _records[r.ReadUInt64()] = ReadRecord(r);
    }

    /// <summary>
    /// One record.
    /// </summary>
    static SlaveRecord ReadRecord(BinaryReader r) => new()
    {
        Bond = (Bond)r.ReadByte(),
        Since = r.ReadDouble(),
        Hours = r.ReadDouble(),
        Obedience = r.ReadDouble(),
        Hope = r.ReadDouble(),
        Escapes = r.ReadInt32(),
        Escaping = r.ReadBoolean(),
    };

    #endregion
}
