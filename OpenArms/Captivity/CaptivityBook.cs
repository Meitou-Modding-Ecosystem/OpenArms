using System.Numerics;
using System.Text;

namespace OpenArms.Captivity;

/// <summary>
/// Where an enslaved player character is in its story (docs/open-arms.md "Playing as a slave").
/// </summary>
public enum Stage : byte
{
    /// <summary>
    /// Chained, not yet caged.
    /// </summary>
    Captured = 0,

    /// <summary>
    /// Caged at its first place, waiting for the first day's roll call.
    /// </summary>
    Caged = 1,

    /// <summary>
    /// The scripted first day.
    /// </summary>
    FirstDay = 2,

    /// <summary>
    /// Back in its cage after the first day, waiting for the escort.
    /// </summary>
    Waiting = 3,

    /// <summary>
    /// Walked town by town to its last stop.
    /// </summary>
    Travelling = 4,

    /// <summary>
    /// At its last stop, working every day.
    /// </summary>
    Working = 5,
}

/// <summary>
/// The steps of the first day.
/// </summary>
public enum DayStep : byte
{
    /// <summary>
    /// The guards line the slaves up and give the rundown.
    /// </summary>
    RollCall = 0,

    /// <summary>
    /// The hungry are fed.
    /// </summary>
    Breakfast = 1,

    /// <summary>
    /// The slaves dig at a deposit, or clear rubbish round the slave shop.
    /// </summary>
    Dig = 2,

    /// <summary>
    /// The guards march them back, talking.
    /// </summary>
    WalkBack = 3,
}

/// <summary>
/// What a small bribe opens tonight.
/// </summary>
public enum Unlock : byte
{
    /// <summary>
    /// The leg irons.
    /// </summary>
    Irons = 0,

    /// <summary>
    /// The cage.
    /// </summary>
    Cage = 1,
}

/// <summary>
/// One enslaved player character as the book keeps it.
/// </summary>
public sealed class PlayerCaptive
{
    #region Owner and standing

    /// <summary>
    /// The owner faction's string id.
    /// </summary>
    public string Owner { get; set; } = "";

    /// <summary>
    /// How much its owners trust it, 0 to 100.
    /// </summary>
    public double Standing { get; set; }

    /// <summary>
    /// Where it is in its story.
    /// </summary>
    public Stage Stage { get; set; }

    /// <summary>
    /// The game hour the current stage or step began.
    /// </summary>
    public double Since { get; set; }

    /// <summary>
    /// The first day's step.
    /// </summary>
    public DayStep Step { get; set; }

    /// <summary>
    /// The game day last counted for the quiet day's standing.
    /// </summary>
    public long CountedDay { get; set; } = -1;

    /// <summary>
    /// Whether it got into trouble today.
    /// </summary>
    public bool Trouble { get; set; }

    /// <summary>
    /// The game hours of work counted towards standing so far.
    /// </summary>
    public double WorkHours { get; set; }

    /// <summary>
    /// Whether it asked for its master and the master is on the way.
    /// </summary>
    public bool Summoned { get; set; }

    #endregion

    #region Place

    /// <summary>
    /// Where it is held: its cage's position.
    /// </summary>
    public Vector3 Place { get; set; }

    /// <summary>
    /// Its cage's fixture id, or empty.
    /// </summary>
    public string Cage { get; set; } = "";

    /// <summary>
    /// The town site it is held at, or -1.
    /// </summary>
    public int Town { get; set; } = -1;

    /// <summary>
    /// The last stop's town site, or -1 before it is chosen (or none: bought where it stands).
    /// </summary>
    public int Destination { get; set; } = -1;

    /// <summary>
    /// The next town on the road, or -1.
    /// </summary>
    public int NextStop { get; set; } = -1;

    /// <summary>
    /// The fixture id of the container holding its gear, or empty.
    /// </summary>
    public string Chest { get; set; } = "";

    /// <summary>
    /// Whether the leash warned it since it last stood near a guard.
    /// </summary>
    public bool Warned { get; set; }

    /// <summary>
    /// The site of the work picked for today, or empty.
    /// </summary>
    public string Work { get; set; } = "";

    #endregion

    #region Scrounge and bribes

    /// <summary>
    /// The game day each container was last scrounged.
    /// </summary>
    public Dictionary<string, long> Scrounged { get; } = [];

    /// <summary>
    /// The lasting ids of the guards here who take bribes, picked when it arrived.
    /// </summary>
    public SortedSet<ulong> Bribable { get; } = [];

    /// <summary>
    /// The questions asked of each guard today, by guard: the day and a bit per question.
    /// </summary>
    public Dictionary<ulong, (long Day, int Asked)> Asked { get; } = [];

    /// <summary>
    /// Tonight's unlocks bought, and the guard who took each bribe.
    /// </summary>
    public Dictionary<Unlock, ulong> Unlocks { get; } = [];

    /// <summary>
    /// The game day the unlocks were bought.
    /// </summary>
    public long UnlockDay { get; set; } = -1;

    #endregion

    #region Fellow slaves

    /// <summary>
    /// Each fellow slave's trust in it.
    /// </summary>
    public Dictionary<ulong, double> Trust { get; } = [];

    /// <summary>
    /// The game day of the last talk with each fellow slave.
    /// </summary>
    public Dictionary<ulong, long> Talked { get; } = [];

    /// <summary>
    /// The fellow slaves who agreed to rise.
    /// </summary>
    public SortedSet<ulong> Agreed { get; } = [];

    /// <summary>
    /// The game hour of the revolt, or NaN when none is set.
    /// </summary>
    public double RevoltAt { get; set; } = double.NaN;

    /// <summary>
    /// The game hour the lesson's double training ends.
    /// </summary>
    public double LessonUntil { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The game day each fellow slave was last asked to rise.
    /// </summary>
    public Dictionary<ulong, long> Whispered { get; } = [];

    /// <summary>
    /// The slaves rising with the player now, after the revolt's hour.
    /// </summary>
    public SortedSet<ulong> Rising { get; } = [];

    /// <summary>
    /// Whether a guard went down in the revolt: the rebels flee for freedom.
    /// </summary>
    public bool RevoltWon { get; set; }

    /// <summary>
    /// The lasting id of the master sent for, or 0.
    /// </summary>
    public ulong Master { get; set; }

    /// <summary>
    /// Whether the player is out of its irons' reach on its own: escaping, or loose after the escort fell.
    /// </summary>
    public bool Escaped { get; set; }

    #endregion
}

/// <summary>
/// The enslaved player characters (docs/open-arms.md "Playing as a slave") by lasting id, and the freed slaves making for the Hub. Pure data,
/// saved by <see cref="CaptivitySystem"/>.
/// </summary>
public sealed class CaptivityBook
{
    #region Records

    /// <summary>
    /// The save format's version.
    /// </summary>
    const int Version = 1;

    /// <summary>
    /// The enslaved player characters, by lasting id.
    /// </summary>
    public SortedDictionary<ulong, PlayerCaptive> Captives { get; } = [];

    /// <summary>
    /// Freed slaves who got out with the player, each with the player character it escaped with, until it meets the player again.
    /// </summary>
    public SortedDictionary<ulong, ulong> Runaways { get; } = [];

    /// <summary>
    /// The record of a player character, made with <paramref name="owner"/> the first time.
    /// </summary>
    public PlayerCaptive Take(ulong id, string owner, double now)
    {
        if (Captives.TryGetValue(id, out var known)) return known;

        var record = new PlayerCaptive { Owner = owner, Since = now };
        Captives[id] = record;
        return record;
    }

    /// <summary>
    /// Moves a captive on to a stage.
    /// </summary>
    public static void Enter(PlayerCaptive captive, Stage stage, double now)
    {
        captive.Stage = stage;
        captive.Since = now;
    }

    /// <summary>
    /// A captive sold or moved on to a new place: what it knew of the old place's guards goes.
    /// </summary>
    public static void Moved(PlayerCaptive captive)
    {
        captive.Bribable.Clear();
        captive.Asked.Clear();
        captive.Unlocks.Clear();
        captive.Work = "";
        captive.Warned = false;
    }

    /// <summary>
    /// A captive sold to a new owner: standing starts again.
    /// </summary>
    public static void Sold(PlayerCaptive captive, string owner)
    {
        captive.Owner = owner;
        captive.Standing = 0;
        captive.WorkHours = 0;
        Moved(captive);
    }

    /// <summary>
    /// Counts a day without trouble for each game day turned since the last count.
    /// </summary>
    public static void CountDay(PlayerCaptive captive, long today)
    {
        if (captive.CountedDay < 0)
        {
            captive.CountedDay = today;
            return;
        }

        for (long day = captive.CountedDay; day < today; day++)
        {
            if (!captive.Trouble) captive.Standing = CaptivityRules.Add(captive.Standing, CaptivityRules.QuietDayGain);
            captive.Trouble = false;
        }

        captive.CountedDay = Math.Max(captive.CountedDay, today);
    }

    /// <summary>
    /// Counts hours of work towards standing: each whole hour gives <see cref="CaptivityRules.WorkHourGain"/>.
    /// </summary>
    public static void Worked(PlayerCaptive captive, double hours)
    {
        double before = Math.Floor(captive.WorkHours);
        captive.WorkHours += hours;
        double gained = Math.Floor(captive.WorkHours) - before;
        if (gained > 0) captive.Standing = CaptivityRules.Add(captive.Standing, gained * CaptivityRules.WorkHourGain);
    }

    /// <summary>
    /// The captive was caught at something: standing drops and the day counts as troubled.
    /// </summary>
    public static void Caught(PlayerCaptive captive, double loss = CaptivityRules.CaughtLoss)
    {
        captive.Standing = CaptivityRules.Add(captive.Standing, -loss);
        captive.Trouble = true;
    }

    /// <summary>
    /// Recaptured after escaping, or it struck a guard: standing goes to 0.
    /// </summary>
    public static void Disgraced(PlayerCaptive captive)
    {
        captive.Standing = 0;
        captive.Trouble = true;
        captive.Summoned = false;
    }

    /// <summary>
    /// A day's talk with a fellow slave: trust rises once per game day and the thresholds crossed are answered; none when talked to today.
    /// </summary>
    public static (double Before, double After)? Talk(PlayerCaptive captive, ulong slave, long today)
    {
        if (captive.Talked.TryGetValue(slave, out long day) && day == today) return null;

        captive.Talked[slave] = today;
        double before = captive.Trust.GetValueOrDefault(slave);
        double after = Math.Min(CaptivityRules.CertainAt, before + CaptivityRules.TalkGain);
        captive.Trust[slave] = after;
        return (before, after);
    }

    /// <summary>
    /// Asks a fellow slave to rise: once per slave per game day; whether it agrees comes from <paramref name="draw"/> against its trust. Null when
    /// it was asked today.
    /// </summary>
    public static bool? Whisper(PlayerCaptive captive, ulong slave, long today, double draw)
    {
        if (captive.Agreed.Contains(slave)) return true;
        if (captive.Whispered.TryGetValue(slave, out long day) && day == today) return null;

        captive.Whispered[slave] = today;
        bool agrees = draw < CaptivityRules.JoinChance(captive.Trust.GetValueOrDefault(slave));
        if (agrees) captive.Agreed.Add(slave);
        return agrees;
    }

    /// <summary>
    /// Notes question <paramref name="question"/> asked of a guard today; false when it was asked today already.
    /// </summary>
    public static bool Ask(PlayerCaptive captive, ulong guard, int question, long today)
    {
        var (day, asked) = captive.Asked.GetValueOrDefault(guard, (-1, 0));
        if (day != today) asked = 0;
        if ((asked & (1 << question)) != 0) return false;

        captive.Asked[guard] = (today, asked | (1 << question));
        return true;
    }

    /// <summary>
    /// The questions not yet asked of a guard today.
    /// </summary>
    public static IEnumerable<int> Unasked(PlayerCaptive captive, ulong guard, long today)
    {
        var (day, asked) = captive.Asked.GetValueOrDefault(guard, (-1, 0));
        if (day != today) asked = 0;

        return Enumerable.Range(0, CaptivityLines.Questions.Length).Where(q => (asked & (1 << q)) == 0);
    }

    /// <summary>
    /// What a small bribe given to <paramref name="guard"/> for <paramref name="unlock"/> comes to today: Taken, Both (this guard already took the
    /// other unlock: mocked, the bribe kept), Refused (a loyal guard: standing drops, the bribe kept) or Already (bought tonight already).
    /// </summary>
    public static BribeResult Bribe(PlayerCaptive captive, ulong guard, Unlock unlock, long today)
    {
        if (captive.UnlockDay != today)
        {
            captive.Unlocks.Clear();
            captive.UnlockDay = today;
        }

        if (captive.Unlocks.ContainsKey(unlock)) return BribeResult.Already;
        if (captive.Unlocks.ContainsValue(guard)) return BribeResult.Both;
        if (!captive.Bribable.Contains(guard))
        {
            Caught(captive, CaptivityRules.WrongBribeLoss);
            return BribeResult.Refused;
        }

        captive.Unlocks[unlock] = guard;
        return BribeResult.Taken;
    }

    /// <summary>
    /// Whether a scrounge of the container is allowed today; notes it when it is.
    /// </summary>
    public static bool Scrounge(PlayerCaptive captive, string container, long today)
    {
        if (captive.Scrounged.TryGetValue(container, out long day) && day == today) return false;

        captive.Scrounged[container] = today;
        return true;
    }

    #endregion

    #region Saving

    /// <summary>
    /// Writes the book.
    /// </summary>
    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(Version);
        w.Write(Captives.Count);
        foreach (var (id, c) in Captives)
        {
            w.Write(id);
            WriteCaptive(w, c);
        }

        w.Write(Runaways.Count);
        foreach (var (slave, player) in Runaways)
        {
            w.Write(slave);
            w.Write(player);
        }
    }

    /// <summary>
    /// Reads the book, replacing what it held; an unknown version leaves it empty.
    /// </summary>
    public void Read(Stream stream)
    {
        Captives.Clear();
        Runaways.Clear();
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (r.ReadInt32() != Version) return;

        int count = r.ReadInt32();
        for (int i = 0; i < count; i++) Captives[r.ReadUInt64()] = ReadCaptive(r);

        int runaways = r.ReadInt32();
        for (int i = 0; i < runaways; i++) Runaways[r.ReadUInt64()] = r.ReadUInt64();
    }

    /// <summary>
    /// One captive's fields.
    /// </summary>
    static void WriteCaptive(BinaryWriter w, PlayerCaptive c)
    {
        w.Write(c.Owner);
        w.Write(c.Standing);
        w.Write((byte)c.Stage);
        w.Write(c.Since);
        w.Write((byte)c.Step);
        w.Write(c.CountedDay);
        w.Write(c.Trouble);
        w.Write(c.WorkHours);
        w.Write(c.Summoned);
        WritePlace(w, c);
        WriteBribes(w, c);
        WriteFellows(w, c);
    }

    /// <summary>
    /// One captive's place fields.
    /// </summary>
    static void WritePlace(BinaryWriter w, PlayerCaptive c)
    {
        w.Write(c.Place.X);
        w.Write(c.Place.Y);
        w.Write(c.Place.Z);
        w.Write(c.Cage);
        w.Write(c.Town);
        w.Write(c.Destination);
        w.Write(c.NextStop);
        w.Write(c.Chest);
        w.Write(c.Warned);
        w.Write(c.Work);
    }

    /// <summary>
    /// One captive's scrounge and bribe fields.
    /// </summary>
    static void WriteBribes(BinaryWriter w, PlayerCaptive c)
    {
        w.Write(c.Scrounged.Count);
        foreach (var (container, day) in c.Scrounged.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            w.Write(container);
            w.Write(day);
        }

        w.Write(c.Bribable.Count);
        foreach (ulong guard in c.Bribable) w.Write(guard);
        w.Write(c.Asked.Count);
        foreach (var (guard, (day, asked)) in c.Asked.OrderBy(a => a.Key))
        {
            w.Write(guard);
            w.Write(day);
            w.Write(asked);
        }

        w.Write(c.Unlocks.Count);
        foreach (var (unlock, guard) in c.Unlocks.OrderBy(u => u.Key))
        {
            w.Write((byte)unlock);
            w.Write(guard);
        }
        w.Write(c.UnlockDay);
    }

    /// <summary>
    /// One captive's fellow slave fields.
    /// </summary>
    static void WriteFellows(BinaryWriter w, PlayerCaptive c)
    {
        w.Write(c.Trust.Count);
        foreach (var (slave, trust) in c.Trust.OrderBy(t => t.Key))
        {
            w.Write(slave);
            w.Write(trust);
        }

        w.Write(c.Talked.Count);
        foreach (var (slave, day) in c.Talked.OrderBy(t => t.Key))
        {
            w.Write(slave);
            w.Write(day);
        }

        w.Write(c.Agreed.Count);
        foreach (ulong slave in c.Agreed) w.Write(slave);
        w.Write(c.RevoltAt);
        w.Write(c.LessonUntil);
        w.Write(c.Whispered.Count);
        foreach (var (slave, day) in c.Whispered.OrderBy(t => t.Key))
        {
            w.Write(slave);
            w.Write(day);
        }

        w.Write(c.Rising.Count);
        foreach (ulong slave in c.Rising) w.Write(slave);
        w.Write(c.RevoltWon);
        w.Write(c.Master);
        w.Write(c.Escaped);
    }

    /// <summary>
    /// One captive read back.
    /// </summary>
    static PlayerCaptive ReadCaptive(BinaryReader r)
    {
        var c = new PlayerCaptive
        {
            Owner = r.ReadString(),
            Standing = r.ReadDouble(),
            Stage = (Stage)r.ReadByte(),
            Since = r.ReadDouble(),
            Step = (DayStep)r.ReadByte(),
            CountedDay = r.ReadInt64(),
            Trouble = r.ReadBoolean(),
            WorkHours = r.ReadDouble(),
            Summoned = r.ReadBoolean(),
        };
        ReadPlace(r, c);
        ReadBribes(r, c);
        ReadFellows(r, c);
        return c;
    }

    /// <summary>
    /// One captive's place fields read back.
    /// </summary>
    static void ReadPlace(BinaryReader r, PlayerCaptive c)
    {
        c.Place = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        c.Cage = r.ReadString();
        c.Town = r.ReadInt32();
        c.Destination = r.ReadInt32();
        c.NextStop = r.ReadInt32();
        c.Chest = r.ReadString();
        c.Warned = r.ReadBoolean();
        c.Work = r.ReadString();
    }

    /// <summary>
    /// One captive's scrounge and bribe fields read back.
    /// </summary>
    static void ReadBribes(BinaryReader r, PlayerCaptive c)
    {
        int scrounged = r.ReadInt32();
        for (int i = 0; i < scrounged; i++) c.Scrounged[r.ReadString()] = r.ReadInt64();

        int bribable = r.ReadInt32();
        for (int i = 0; i < bribable; i++) c.Bribable.Add(r.ReadUInt64());
        int asked = r.ReadInt32();
        for (int i = 0; i < asked; i++) c.Asked[r.ReadUInt64()] = (r.ReadInt64(), r.ReadInt32());

        int unlocks = r.ReadInt32();
        for (int i = 0; i < unlocks; i++) c.Unlocks[(Unlock)r.ReadByte()] = r.ReadUInt64();
        c.UnlockDay = r.ReadInt64();
    }

    /// <summary>
    /// One captive's fellow slave fields read back.
    /// </summary>
    static void ReadFellows(BinaryReader r, PlayerCaptive c)
    {
        int trust = r.ReadInt32();
        for (int i = 0; i < trust; i++) c.Trust[r.ReadUInt64()] = r.ReadDouble();

        int talked = r.ReadInt32();
        for (int i = 0; i < talked; i++) c.Talked[r.ReadUInt64()] = r.ReadInt64();

        int agreed = r.ReadInt32();
        for (int i = 0; i < agreed; i++) c.Agreed.Add(r.ReadUInt64());
        c.RevoltAt = r.ReadDouble();
        c.LessonUntil = r.ReadDouble();
        int whispered = r.ReadInt32();
        for (int i = 0; i < whispered; i++) c.Whispered[r.ReadUInt64()] = r.ReadInt64();

        int rising = r.ReadInt32();
        for (int i = 0; i < rising; i++) c.Rising.Add(r.ReadUInt64());
        c.RevoltWon = r.ReadBoolean();
        c.Master = r.ReadUInt64();
        c.Escaped = r.ReadBoolean();
    }

    #endregion
}

/// <summary>
/// What a small bribe came to.
/// </summary>
public enum BribeResult : byte
{
    /// <summary>
    /// The guard took it: the unlock happens tonight.
    /// </summary>
    Taken = 0,

    /// <summary>
    /// The same guard was asked for both unlocks: mocked, the bribe kept.
    /// </summary>
    Both = 1,

    /// <summary>
    /// A loyal guard refused: standing drops, the bribe kept.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// That unlock is bought tonight already.
    /// </summary>
    Already = 3,
}
