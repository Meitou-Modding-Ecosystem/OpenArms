using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using OpenArms.Captivity;
using OpenArms.Capturing;
using OpenArms.Overseeing;
using OpenArms.Slavery;
using OpenArms.Strength;
using OpenArms.Warden;

namespace OpenArms.Network;

/// <summary>
/// Everything Open Arms' interface shows, published with each snapshot (docs/open-arms.md "Multiplayer"): the same on the host and on a joined
/// player's game, where the mod's systems do not run, so every window, panel, menu row and map marker reads it and never a system.
/// </summary>
public sealed record OpenArmsView
{
    /// <summary>
    /// The view before a world runs.
    /// </summary>
    public static OpenArmsView Empty { get; } = new();

    /// <summary>
    /// The players' captives' volatility and resistance, for the character panel.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, CaptiveReading> Readings { get; init; } = new Dictionary<CharacterId, CaptiveReading>();

    /// <summary>
    /// The players' slaves, for the map.
    /// </summary>
    public IReadOnlySet<CharacterId> Slaves { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// Playing as a slave: each enslaved player character's state.
    /// </summary>
    public CaptivityView Captivity { get; init; } = CaptivityView.Empty;

    /// <summary>
    /// Capturing: who carries shackles, who lies downed, who is caged.
    /// </summary>
    public CaptureView Capture { get; init; } = CaptureView.Empty;

    /// <summary>
    /// The overseer desks by site.
    /// </summary>
    public IReadOnlyDictionary<string, DeskView> Desks { get; init; } = new Dictionary<string, DeskView>();

    /// <summary>
    /// The cages a desk runs or a player owns, by building, for the cage panel.
    /// </summary>
    public IReadOnlyDictionary<string, CageAssignment> Assigned { get; init; } = new Dictionary<string, CageAssignment>();

    /// <summary>
    /// The overseers who lead a caravan.
    /// </summary>
    public IReadOnlySet<CharacterId> CaravanLeaders { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// The travel poles' menu rows by building.
    /// </summary>
    public IReadOnlyDictionary<string, PoleOffer> Poles { get; init; } = new Dictionary<string, PoleOffer>();

    /// <summary>
    /// The caravans out now and the slaves on loan.
    /// </summary>
    public CaravanErrands Errands { get; init; } = CaravanErrands.Empty;

    /// <summary>
    /// The own cage of each slave of the players' out of a cage, for its Put Back in Cage row.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, HomeCage> Homes { get; init; } = new Dictionary<CharacterId, HomeCage>();
}

/// <summary>
/// How <see cref="OpenArmsView"/> crosses from a server to a joined player's game. Each part an unchanged system hands over again is written from
/// the bytes of the last time (the systems replace a part when it changes), so a publish costs little while nothing happens.
/// </summary>
public sealed class OpenArmsViewCodec : Meitou.Simulation.Network.ISnapshotExtraCodec<OpenArmsView>
{
    /// <summary>
    /// The last part written and its bytes, per part.
    /// </summary>
    readonly Dictionary<string, (object Part, byte[] Bytes)> _written = [];

    /// <summary>
    /// Writes the view.
    /// </summary>
    public void Write(BinaryWriter writer, OpenArmsView extra)
    {
        Part(writer, "readings", extra.Readings, static (w, p) => w.WriteMap(p, static (w, k) => w.Write(k), WriteReading));
        Part(writer, "slaves", extra.Slaves, static (w, p) => w.WriteIds(p));
        Part(writer, "captivity", extra.Captivity, WriteCaptivity);
        Part(writer, "capture", extra.Capture, WriteCapture);
        Part(writer, "desks", extra.Desks, static (w, p) => w.WriteMap(p, static (w, k) => w.Write(k), WriteDesk));
        Part(writer, "assigned", extra.Assigned, static (w, p) => w.WriteMap(p, static (w, k) => w.Write(k), WriteAssignment));
        Part(writer, "leaders", extra.CaravanLeaders, static (w, p) => w.WriteIds(p));
        Part(writer, "poles", extra.Poles, static (w, p) => w.WriteMap(p, static (w, k) => w.Write(k), WritePole));
        Part(writer, "errands", extra.Errands, WriteErrands);
        Part(writer, "homes", extra.Homes, static (w, p) => w.WriteMap(p, static (w, k) => w.Write(k), WriteHome));
    }

    /// <summary>
    /// Reads a view <see cref="Write"/> wrote.
    /// </summary>
    public OpenArmsView Read(BinaryReader reader) => new()
    {
        Readings = reader.ReadMap(static r => r.ReadId(), ReadReading),
        Slaves = reader.ReadIds(),
        Captivity = ReadCaptivity(reader),
        Capture = ReadCapture(reader),
        Desks = reader.ReadMap(static r => r.ReadString(), ReadDesk, StringComparer.Ordinal),
        Assigned = reader.ReadMap(static r => r.ReadString(), ReadAssignment, StringComparer.Ordinal),
        CaravanLeaders = reader.ReadIds(),
        Poles = reader.ReadMap(static r => r.ReadString(), ReadPole, StringComparer.Ordinal),
        Errands = ReadErrands(reader),
        Homes = reader.ReadMap(static r => r.ReadId(), ReadHome),
    };

    /// <summary>
    /// Writes one part, from the bytes of the last time when it is the same object.
    /// </summary>
    void Part<T>(BinaryWriter writer, string name, T part, Action<BinaryWriter, T> write) where T : class
    {
        if (!_written.TryGetValue(name, out var last) || !ReferenceEquals(last.Part, part))
        {
            using var buffer = new MemoryStream();
            using (var w = new BinaryWriter(buffer, System.Text.Encoding.UTF8, leaveOpen: true)) write(w, part);
            last = (part, buffer.ToArray());
            _written[name] = last;
        }

        writer.Write(last.Bytes);
    }

    #region Captives

    static void WriteReading(BinaryWriter w, CaptiveReading reading)
    {
        w.WriteMaybe(reading.Volatility);
        w.WriteMaybe(reading.Resistance);
        w.WriteMaybe(reading.Refusal);
        w.Write(reading.Warden is not null);
        if (reading.Warden is not { } warden) return;

        w.Write(warden.Floor);
        w.Write(warden.Tier);
        w.Write(warden.Faction);
        w.Write(warden.Experience);
        w.WriteMaybe(warden.Next);
        w.Write(warden.Reckoning);
    }

    static CaptiveReading ReadReading(BinaryReader r) =>
        new(r.ReadMaybeDouble(), r.ReadMaybeDouble(), r.ReadMaybeDouble(), r.ReadBoolean() ? ReadWarden(r) : null);

    static WardenReading ReadWarden(BinaryReader r) =>
        new(r.ReadDouble(), r.ReadInt32(), r.ReadString(), r.ReadDouble(), r.ReadMaybeDouble(), r.ReadBoolean());

    static void WriteCaptivity(BinaryWriter w, CaptivityView view)
    {
        w.WriteMap(view.Captives, static (w, k) => w.Write(k), WriteCaptive);
        w.WriteMap(view.Runaways, static (w, k) => w.Write(k), static (w, v) => w.Write(v));
    }

    static CaptivityView ReadCaptivity(BinaryReader r) => new(r.ReadMap(static r => r.ReadId(), ReadCaptive), r.ReadMap(static r => r.ReadId(), static r => r.ReadId()));

    static void WriteCaptive(BinaryWriter w, CaptiveView c)
    {
        w.Write(c.Player);
        w.Write(c.Owner);
        w.Write(c.Standing);
        w.Write((byte)c.Stage);
        w.Write(c.HolyNation);
        w.Write(c.Master);
        w.Write(c.MayAsk);
        w.Write(c.Bribes);
        w.WriteIds(c.Guards);
        w.WriteMap(c.Unasked, static (w, k) => w.Write(k), static (w, v) => w.WriteList(v, static (w, i) => w.Write(i)));
        w.WriteIds(c.Slaves);
        w.WriteIds(c.Talked);
        w.WriteIds(c.Whispered);
        w.WriteIds(c.Agreed);
        w.Write(c.HourSet);
        w.WriteList(c.Changes, static (w, x) =>
        {
            w.Write((byte)x.Why);
            w.Write(x.Before);
            w.Write(x.After);
            w.Write(x.Hour);
        });
    }

    static CaptiveView ReadCaptive(BinaryReader r) => new()
    {
        Player = r.ReadId(),
        Owner = r.ReadInt32(),
        Standing = r.ReadDouble(),
        Stage = (Stage)r.ReadByte(),
        HolyNation = r.ReadBoolean(),
        Master = r.ReadId(),
        MayAsk = r.ReadBoolean(),
        Bribes = r.ReadInt32(),
        Guards = r.ReadIds(),
        Unasked = r.ReadMap(static r => r.ReadId(), static r => r.ReadList(static r => r.ReadInt32()).ToArray()),
        Slaves = r.ReadIds(),
        Talked = r.ReadIds(),
        Whispered = r.ReadIds(),
        Agreed = r.ReadIds(),
        HourSet = r.ReadBoolean(),
        Changes = r.ReadList(static r => new StandingChange((StandingWhy)r.ReadByte(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble())),
    };

    static void WriteCapture(BinaryWriter w, CaptureView view)
    {
        w.WriteIds(view.Armed);
        w.WriteIds(view.Downed);
        w.WriteIds(view.Caged);
        w.WriteList(view.Occupied, static (w, s) => w.Write(s));
    }

    static CaptureView ReadCapture(BinaryReader r)
    {
        var armed = r.ReadIds();
        var downed = r.ReadIds();
        var caged = r.ReadIds();
        var occupied = r.ReadList(static r => r.ReadString()).ToHashSet(StringComparer.Ordinal);
        return new CaptureView(armed, downed) { Caged = caged, Occupied = occupied };
    }

    #endregion

    #region Desks

    static void WriteDesk(BinaryWriter w, DeskView d)
    {
        w.Write(d.Site);
        w.Write(d.Name);
        w.Write(d.Overseer);
        w.WriteList(d.Pens, WritePen);
        w.WriteList(d.Cages, WriteCage);
        w.WriteList(d.Workplaces, WriteChoice);
        w.WriteMaybe(d.Problem);
        w.WriteList(d.Destinations, static (w, x) =>
        {
            w.Write((byte)x.Mission);
            w.WriteList(x.Towns, WriteChoice);
            w.WriteMaybe(x.Picked);
        });
        w.WriteList(d.Rotation, static (w, m) => w.Write((byte)m));
        w.Write((byte)d.Today);
        w.Write(d.Fighters is not null);
        if (d.Fighters is { } f) WriteFighters(w, f);
    }

    static void WriteFighters(BinaryWriter w, FactionNumbers f)
    {
        w.Write(f.Champion);
        w.Write(f.BestFive);
        w.Write(f.BestFiveTypical);
        w.Write(f.Faction);
        w.Write(f.Fighters);
    }

    static FactionNumbers ReadFighters(BinaryReader r) => new(r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadInt32());

    static DeskView ReadDesk(BinaryReader r) => new(r.ReadString(), r.ReadString(), r.ReadString(), r.ReadList(ReadPen), r.ReadList(ReadCage),
        r.ReadList(ReadChoice), r.ReadMaybe())
    {
        Destinations = r.ReadList(static r => new Destination((Mission)r.ReadByte(), r.ReadList(ReadChoice), r.ReadMaybe())),
        Rotation = r.ReadList(static r => (Mission)r.ReadByte()),
        Today = (Mission)r.ReadByte(),
        Fighters = r.ReadBoolean() ? ReadFighters(r) : null,
    };

    static void WritePen(BinaryWriter w, PenView p)
    {
        w.Write(p.Cage);
        w.Write(p.Name);
        w.Write(p.Custom);
        w.Write(p.CageName);
        w.Write(p.LockLevel);
        w.Write(p.Locked);
        w.Write((byte)p.Lock);
        w.Write(p.Slave);
        w.Write(p.Status);
        WriteNumbers(w, p.Numbers);
        WriteNumbers(w, p.Yesterday);
        WriteNumbers(w, p.Average);
        w.Write(p.Primary is not null);
        if (p.Primary is not null) WriteChoice(w, p.Primary);
        w.Write(p.Start);
        w.Write(p.Stop);
        w.Write((byte)p.Ration);
        w.WriteMaybe(p.Hunger);
        w.Write(p.Follows);
        w.Write(p.Skills is not null);
        if (p.Skills is not null) w.WriteMap(p.Skills, static (w, k) => w.Write((int)k), static (w, v) => w.Write(v));
        w.Write(p.Irons);
        w.Write(p.Enslaved);
        w.Write(p.Quality);
        w.WriteMaybe(p.PassChance);
        w.WriteList(p.Auto ?? [], WriteChoice);
        w.Write(p.BySkill);
        w.Write((byte)p.Caravan);
        w.WriteList(p.Bounties, static (w, b) =>
        {
            w.Write(b.Faction);
            w.Write(b.Amount);
        });
        w.Write(p.Strength is not null);
        if (p.Strength is not { } s) return;

        w.Write(s.Points);
        w.WriteMaybe(s.Refusal);
    }

    static PenView ReadPen(BinaryReader r)
    {
        var (cage, name, custom, cageName) = (r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString());
        var (level, locked, result, slave, status) = (r.ReadInt32(), r.ReadBoolean(), (LockResult)r.ReadByte(), r.ReadString(), r.ReadString());
        var (numbers, yesterday, average) = (ReadNumbers(r), ReadNumbers(r), ReadNumbers(r));
        var work = r.ReadBoolean() ? ReadChoice(r) : null;
        var (start, stop, ration) = (r.ReadInt32(), r.ReadInt32(), (Ration)r.ReadByte());
        float? hunger = r.ReadMaybeDouble() is { } h ? (float)h : null;
        bool follows = r.ReadBoolean();
        var skills = r.ReadBoolean() ? r.ReadMap(static r => (StatsEnumerated)r.ReadInt32(), static r => r.ReadSingle()) : null;
        var (irons, enslaved, quality) = (r.ReadBoolean(), r.ReadBoolean(), r.ReadInt32());
        return new PenView(cage, name, custom, cageName, level, locked, result, slave, status, numbers, yesterday, average, work, start, stop, ration,
            hunger, follows, skills, irons, enslaved, quality, r.ReadMaybeDouble(), r.ReadList(ReadChoice), r.ReadBoolean(),
            (CaravanKind)r.ReadByte())
        {
            Bounties = r.ReadList(static r => new BountyView(r.ReadString(), r.ReadInt32())),
            Strength = r.ReadBoolean() ? new CaptiveStrength(r.ReadDouble(), r.ReadMaybeDouble()) : null,
        };
    }

    static void WriteNumbers(BinaryWriter w, (double Volatility, double Resistance)? numbers)
    {
        w.Write(numbers.HasValue);
        if (numbers is not { } n) return;

        w.Write(n.Volatility);
        w.Write(n.Resistance);
    }

    static (double Volatility, double Resistance)? ReadNumbers(BinaryReader r) => r.ReadBoolean() ? (r.ReadDouble(), r.ReadDouble()) : null;

    static void WriteChoice(BinaryWriter w, Choice c)
    {
        w.Write(c.Id);
        w.Write(c.Name);
        w.Write((int)c.Skill);
    }

    static Choice ReadChoice(BinaryReader r) => new(r.ReadString(), r.ReadString(), (StatsEnumerated)r.ReadInt32());

    static void WriteCage(BinaryWriter w, CageChoice c)
    {
        w.Write(c.Id);
        w.Write(c.Name);
        w.Write(c.Occupant);
        w.Write(c.Desk);
        w.Write(c.Here);
    }

    static CageChoice ReadCage(BinaryReader r) => new(r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadBoolean());

    static void WriteAssignment(BinaryWriter w, CageAssignment a)
    {
        w.WriteMaybe(a.Desk);
        w.WriteMaybe(a.Overseer);
        w.WriteMaybe(a.Slave);
        w.WriteMaybe(a.Away);
    }

    static CageAssignment ReadAssignment(BinaryReader r) => new(r.ReadMaybe(), r.ReadMaybe(), r.ReadMaybe(), r.ReadMaybe());

    static void WritePole(BinaryWriter w, PoleOffer p)
    {
        w.Write(p.CanPole);
        w.Write(p.Holds);
    }

    static PoleOffer ReadPole(BinaryReader r) => new(r.ReadBoolean(), r.ReadBoolean());

    static void WriteHome(BinaryWriter w, HomeCage h)
    {
        w.Write(h.Cage);
        w.Write(h.Name);
        w.Write(h.Free);
    }

    static HomeCage ReadHome(BinaryReader r) => new(r.ReadString(), r.ReadString(), r.ReadBoolean());

    #endregion

    #region Caravans

    static void WriteErrands(BinaryWriter w, CaravanErrands e)
    {
        w.WriteMap(e.Overseers, static (w, k) => w.Write(k), WriteTrip);
        w.WriteMap(e.Slaves, static (w, k) => w.Write(k), WriteTrip);
        w.WriteMap(e.Loans, static (w, k) => w.Write(k), static (w, v) => w.Write(v));
    }

    static CaravanErrands ReadErrands(BinaryReader r) =>
        new(r.ReadMap(static r => r.ReadId(), ReadTrip), r.ReadMap(static r => r.ReadUInt64(), ReadTrip), r.ReadMap(static r => r.ReadId(), static r => r.ReadString()));

    static void WriteTrip(BinaryWriter w, CaravanTrip t)
    {
        w.Write((byte)t.Mission);
        w.Write((byte)t.Leg);
        w.WriteMaybe(t.Town);
        w.WriteMaybe(t.Dealer);
        w.Write(t.Gathering);
    }

    static CaravanTrip ReadTrip(BinaryReader r) => new((Mission)r.ReadByte(), (TripLeg)r.ReadByte(), r.ReadMaybe(), r.ReadMaybe(), r.ReadBoolean());

    #endregion
}
