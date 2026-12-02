using System.Text;

namespace OpenArms.Overseeing;

/// <summary>
/// One cage or pole an overseer desk runs (docs/open-arms.md "Overseer desk"): its name, its slave's two workplaces and work hours, the lock level
/// its cage had when first seen, and the slave last seen in it.
/// </summary>
/// <param name="cage">The cage's or pole's fixture id.</param>
public sealed class Pen(string cage)
{
    /// <summary>
    /// Workplaces a pen's slave can have.
    /// </summary>
    public const int Workplaces = 2;

    /// <summary>
    /// The work hours a new pen gets: 7 to 19.
    /// </summary>
    public const int DefaultStart = 7, DefaultStop = 19;

    /// <summary>
    /// The cage's or pole's fixture id.
    /// </summary>
    public string Cage { get; } = cage;

    /// <summary>
    /// The name the player gave it; empty for the cage's own.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The slave's workplaces (building site ids), the first tried first; null for none.
    /// </summary>
    public string?[] Work { get; } = new string?[Workplaces];

    /// <summary>
    /// The game hour work starts (0 to 23).
    /// </summary>
    public int Start { get; set; } = DefaultStart;

    /// <summary>
    /// The game hour work stops (0 to 23); before <see cref="Start"/> for a shift through midnight.
    /// </summary>
    public int Stop { get; set; } = DefaultStop;

    /// <summary>
    /// The cage's lock level when the pen was first seen, -1 before: a sloppy lock lowers it from this, a good one puts it back.
    /// </summary>
    public int BaseLevel { get; set; } = -1;

    /// <summary>
    /// Whether the last lock failed the overseer's dexterity check.
    /// </summary>
    public bool Sloppy { get; set; }

    /// <summary>
    /// The lasting id of the slave last seen in the cage, 0 for none: it is followed while let out.
    /// </summary>
    public ulong Slave { get; set; }

    /// <summary>
    /// Whether <paramref name="gameHours"/> lies in the work hours; no hours when start and stop are the same.
    /// </summary>
    public bool Working(double gameHours)
    {
        int hour = (int)Math.Floor(gameHours % 24);
        if (Start == Stop) return false;

        return Start < Stop ? hour >= Start && hour < Stop : hour >= Start || hour < Stop;
    }
}

/// <summary>
/// One overseer desk: the pens it runs, at most <see cref="MaxPens"/>.
/// </summary>
/// <param name="site">The desk's building site id.</param>
public sealed class Desk(string site)
{
    /// <summary>
    /// The cages and poles one desk runs.
    /// </summary>
    public const int MaxPens = 5;

    /// <summary>
    /// The desk's building site id.
    /// </summary>
    public string Site { get; } = site;

    /// <summary>
    /// Its pens, in the order the player added them.
    /// </summary>
    public List<Pen> Pens { get; } = [];

    /// <summary>
    /// The pen of a cage, or null.
    /// </summary>
    public Pen? PenOf(string cage) => Pens.Find(p => p.Cage == cage);
}

/// <summary>
/// What an overseer does next at a pen.
/// </summary>
public enum PenAction : byte
{
    /// <summary>
    /// Nothing.
    /// </summary>
    None,

    /// <summary>
    /// Unlock the cage and let its slave out to work.
    /// </summary>
    LetOut,

    /// <summary>
    /// Lock the cage on the slave inside.
    /// </summary>
    Lock,
}

/// <summary>
/// Every overseer desk and its pens, saved with the game; the rules of the rounds.
/// </summary>
public sealed class OverseerBoard
{
    #region Desks

    /// <summary>
    /// The desks by site id.
    /// </summary>
    readonly SortedDictionary<string, Desk> _desks = new(StringComparer.Ordinal);

    /// <summary>
    /// The desks by site id.
    /// </summary>
    public IReadOnlyDictionary<string, Desk> Desks => _desks;

    /// <summary>
    /// A desk, made on first use.
    /// </summary>
    public Desk Of(string site)
    {
        if (!_desks.TryGetValue(site, out var desk)) _desks[site] = desk = new Desk(site);
        return desk;
    }

    /// <summary>
    /// Forgets a desk that is gone.
    /// </summary>
    public void Remove(string site) => _desks.Remove(site);

    /// <summary>
    /// The desk and pen running a cage, if any.
    /// </summary>
    public (Desk Desk, Pen Pen)? PenOf(string cage)
    {
        foreach (var desk in _desks.Values)
        {
            if (desk.PenOf(cage) is { } pen) return (desk, pen);
        }

        return null;
    }

    /// <summary>
    /// Adds a cage to a desk: refused when the desk is full or another desk runs the cage.
    /// </summary>
    public bool AddPen(string site, string cage)
    {
        var desk = Of(site);
        if (desk.Pens.Count >= Desk.MaxPens || PenOf(cage) is not null) return false;

        desk.Pens.Add(new Pen(cage));
        return true;
    }

    /// <summary>
    /// Takes a cage off a desk.
    /// </summary>
    public bool RemovePen(string site, string cage) => _desks.TryGetValue(site, out var desk) && desk.Pens.RemoveAll(p => p.Cage == cage) > 0;

    /// <summary>
    /// Sets a pen's work hours, each kept to 0 to 23.
    /// </summary>
    public static void SetHours(Pen pen, int start, int stop)
    {
        pen.Start = ((start % 24) + 24) % 24;
        pen.Stop = ((stop % 24) + 24) % 24;
    }

    #endregion

    #region Rounds

    /// <summary>
    /// What an overseer does at a pen: let out a slave inside during its work hours when it wears locked irons (else letting it out frees it);
    /// lock a cage left open on a slave that stays in.
    /// </summary>
    public static PenAction ActionAt(bool inside, bool cageLocked, bool lockedIrons, bool working)
    {
        if (!inside) return PenAction.None;
        if (working && lockedIrons) return PenAction.LetOut;

        return cageLocked ? PenAction.None : PenAction.Lock;
    }

    /// <summary>
    /// The lock level an overseer leaves: the cage's own on a good lock, <see cref="SloppyLock"/> less (at least 1) on a sloppy one.
    /// </summary>
    public static int LockLevel(int baseLevel, bool good) => good ? baseLevel : Math.Max(1, baseLevel - SloppyLock);

    /// <summary>
    /// Whether a lock is good: a roll (0 to 99) under half the overseer's dexterity plus 50, so a clumsy overseer locks well half the time.
    /// </summary>
    public static bool GoodLock(int roll, double dexterity) => roll < 50 + dexterity / 2;

    /// <summary>
    /// How much a sloppy lock lowers the cage's lock level.
    /// </summary>
    public const int SloppyLock = 20;

    #endregion

    #region Saving

    /// <summary>
    /// The layout written.
    /// </summary>
    const int SaveVersion = 1;

    /// <summary>
    /// Writes every desk.
    /// </summary>
    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(_desks.Count);
        foreach (var desk in _desks.Values)
        {
            w.Write(desk.Site);
            w.Write(desk.Pens.Count);
            foreach (var pen in desk.Pens) WritePen(w, pen);
        }
    }

    /// <summary>
    /// One pen.
    /// </summary>
    static void WritePen(BinaryWriter w, Pen pen)
    {
        w.Write(pen.Cage);
        w.Write(pen.Name);
        foreach (var work in pen.Work) w.Write(work ?? "");
        w.Write(pen.Start);
        w.Write(pen.Stop);
        w.Write(pen.BaseLevel);
        w.Write(pen.Sloppy);
        w.Write(pen.Slave);
    }

    /// <summary>
    /// Reads the desks; another layout reads as none.
    /// </summary>
    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        _desks.Clear();
        if (r.ReadInt32() != SaveVersion) return;

        int desks = r.ReadInt32();
        for (int i = 0; i < desks; i++)
        {
            var desk = Of(r.ReadString());
            int pens = r.ReadInt32();
            for (int k = 0; k < pens; k++) desk.Pens.Add(ReadPen(r));
        }
    }

    /// <summary>
    /// One pen.
    /// </summary>
    static Pen ReadPen(BinaryReader r)
    {
        var pen = new Pen(r.ReadString()) { Name = r.ReadString() };
        for (int i = 0; i < Pen.Workplaces; i++) pen.Work[i] = r.ReadString() is { Length: > 0 } work ? work : null;
        pen.Start = r.ReadInt32();
        pen.Stop = r.ReadInt32();
        pen.BaseLevel = r.ReadInt32();
        pen.Sloppy = r.ReadBoolean();
        pen.Slave = r.ReadUInt64();
        return pen;
    }

    #endregion
}
