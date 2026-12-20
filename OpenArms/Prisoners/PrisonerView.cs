using OpenArms.Network;

namespace OpenArms.Prisoners;

/// <summary>
/// What the Prisoners window shows of its records (docs/open-arms.md "Prisoners window"), published with each snapshot as <c>open.arms:prisoners</c>
/// so a joined player's game shows the same.
/// </summary>
public sealed record PrisonerView
{
    /// <summary>
    /// The view before a world runs.
    /// </summary>
    public static PrisonerView Empty { get; } = new();

    /// <summary>
    /// Today's day number (<see cref="PrisonerRecords.DayOf"/>).
    /// </summary>
    public long Today { get; init; }

    /// <summary>
    /// Each base with a desk, by outpost number.
    /// </summary>
    public IReadOnlyDictionary<int, TownHistory> Towns { get; init; } = new Dictionary<int, TownHistory>();

    /// <summary>
    /// Each played faction's money from slaves, by faction, oldest day first.
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyList<IncomeLine>> Income { get; init; } = new Dictionary<int, IReadOnlyList<IncomeLine>>();
}

/// <summary>
/// One base: its desks, its slaves' work hours by job over the kept days (most first), and its captives' mood by day (oldest first).
/// </summary>
/// <param name="Desks">The desks in the base, by site id.</param>
/// <param name="Jobs">Hours worked by job (<see cref="Prisoners.Jobs"/>), most first.</param>
/// <param name="Days">The captives' mood each day.</param>
public sealed record TownHistory(IReadOnlyList<string> Desks, IReadOnlyList<JobHours> Jobs, IReadOnlyList<MoodDay> Days)
{
    /// <summary>
    /// The captives held at the last sample.
    /// </summary>
    public int Held => Days.Count > 0 ? Days[^1].Held : 0;

    /// <summary>
    /// The slaves restless at the last sample.
    /// </summary>
    public int Restless => Days.Count > 0 ? Days[^1].Restless : 0;
}

/// <summary>
/// The hours worked at one job.
/// </summary>
public sealed record JobHours(string Job, double Hours);

/// <summary>
/// One day of a base's mood: average volatility and resistance (null: no one to read), the peak, and how many were held and restless at its end.
/// </summary>
public sealed record MoodDay(long Day, double? Volatility, double? Resistance, double Peak, int Held, int Restless, double Hours);

/// <summary>
/// One day of a faction's money from slaves.
/// </summary>
public sealed record IncomeLine(long Day, long Rent, long Sale, long Bounty)
{
    /// <summary>
    /// The day's total.
    /// </summary>
    public long Total => Rent + Sale + Bounty;
}

/// <summary>
/// How <see cref="PrisonerView"/> crosses from a server to a joined player's game.
/// </summary>
public sealed class PrisonerViewCodec : Meitou.Simulation.Network.ISnapshotExtraCodec<PrisonerView>
{
    /// <summary>
    /// The last view written and its bytes: the system keeps the view while nothing changes.
    /// </summary>
    (PrisonerView View, byte[] Bytes)? _last;

    public void Write(BinaryWriter writer, PrisonerView extra)
    {
        if (_last is not { } last || !ReferenceEquals(last.View, extra))
        {
            using var buffer = new MemoryStream();
            using (var w = new BinaryWriter(buffer, System.Text.Encoding.UTF8, leaveOpen: true)) WriteView(w, extra);
            last = (extra, buffer.ToArray());
            _last = last;
        }

        writer.Write(last.Bytes);
    }

    public PrisonerView Read(BinaryReader reader) => new()
    {
        Today = reader.ReadInt64(),
        Towns = reader.ReadMap(static r => r.ReadInt32(), ReadTown),
        Income = reader.ReadMap(static r => r.ReadInt32(), static r => (IReadOnlyList<IncomeLine>)r.ReadList(ReadIncome)),
    };

    static void WriteView(BinaryWriter w, PrisonerView view)
    {
        w.Write(view.Today);
        w.WriteMap(view.Towns, static (w, k) => w.Write(k), WriteTown);
        w.WriteMap(view.Income, static (w, k) => w.Write(k), static (w, v) => w.WriteList(v, WriteIncome));
    }

    static void WriteTown(BinaryWriter w, TownHistory t)
    {
        w.WriteList(t.Desks, static (w, s) => w.Write(s));
        w.WriteList(t.Jobs, static (w, j) =>
        {
            w.Write(j.Job);
            w.Write(j.Hours);
        });
        w.WriteList(t.Days, WriteMood);
    }

    static TownHistory ReadTown(BinaryReader r) => new(r.ReadList(static r => r.ReadString()), r.ReadList(static r => new JobHours(r.ReadString(), r.ReadDouble())),
        r.ReadList(ReadMood));

    static void WriteMood(BinaryWriter w, MoodDay d)
    {
        w.Write(d.Day);
        w.WriteMaybe(d.Volatility);
        w.WriteMaybe(d.Resistance);
        w.Write(d.Peak);
        w.Write(d.Held);
        w.Write(d.Restless);
        w.Write(d.Hours);
    }

    static MoodDay ReadMood(BinaryReader r) =>
        new(r.ReadInt64(), r.ReadMaybeDouble(), r.ReadMaybeDouble(), r.ReadDouble(), r.ReadInt32(), r.ReadInt32(), r.ReadDouble());

    static void WriteIncome(BinaryWriter w, IncomeLine line)
    {
        w.Write(line.Day);
        w.Write(line.Rent);
        w.Write(line.Sale);
        w.Write(line.Bounty);
    }

    static IncomeLine ReadIncome(BinaryReader r) => new(r.ReadInt64(), r.ReadInt64(), r.ReadInt64(), r.ReadInt64());
}

/// <summary>
/// The Prisoners view the interface reads, taken from the shown snapshot once a frame.
/// </summary>
public sealed class PrisonerFeed
{
    /// <summary>
    /// The view of the snapshot shown now.
    /// </summary>
    public PrisonerView Current { get; private set; } = PrisonerView.Empty;

    /// <summary>
    /// Takes the view out of <paramref name="snapshot"/>.
    /// </summary>
    public void Take(Meitou.Simulation.WorldSnapshot? snapshot) => Current = snapshot?.Extra<PrisonerView>() ?? PrisonerView.Empty;
}
