using System.Text;

namespace OpenArms.Warden;

/// <summary>
/// A played faction's standing as warden of one faction's people (docs/open-arms.md "Warden experience").
/// </summary>
public sealed class WardenStanding
{
    /// <summary>
    /// The experience earned, in strength points.
    /// </summary>
    public double Experience { get; set; }

    /// <summary>
    /// The tier reached, 0 to <see cref="WardenRules.TopTier"/>.
    /// </summary>
    public int Tier { get; set; }

    /// <summary>
    /// The reckoning under way: the raid asked for, or null.
    /// </summary>
    public Reckoning? Reckoning { get; set; }

    /// <summary>
    /// The game hour before which no reckoning starts (after a lost one); minus infinity for none.
    /// </summary>
    public double RestUntil { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The last reckoning was lost (warden book save 6): the next comes once <see cref="RestUntil"/> is past and the standing is
    /// <see cref="Stirred"/>, whatever its experience.
    /// </summary>
    public bool Retry { get; set; }

    /// <summary>
    /// Since the lost reckoning its holder earned experience with the faction (a prisoner sold or handed in) or one of the faction's people ran
    /// from its holder as an escaping slave.
    /// </summary>
    public bool Stirred { get; set; }

    /// <summary>
    /// Whether the faction's named raid leader (<see cref="RaidLeaders"/>) has come for this standing, or can't any more: once his raid is asked
    /// for, at the last reckoning or to a save that finished the faction before he existed.
    /// </summary>
    public bool LeaderMet { get; set; }

    /// <summary>
    /// The keys of the named raid leaders (<see cref="RaidLeader.Key"/>) whose reckoning this standing held: their faction's prisoners talk about it.
    /// </summary>
    public SortedSet<string> Beaten { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// A raid asked for to test a played faction's hold on another's people.
/// </summary>
/// <param name="CampaignId">The FACTION_CAMPAIGN asked for.</param>
/// <param name="Town">The player outpost it targets, by number.</param>
/// <param name="Asked">The game hour it was asked for.</param>
public sealed record Reckoning(string CampaignId, int Town, double Asked);

/// <summary>
/// What a raid's end did to a standing.
/// </summary>
public enum ReckoningResult
{
    /// <summary>
    /// The raid was no reckoning of this book.
    /// </summary>
    None,

    /// <summary>
    /// The hold was kept: the next tier opened.
    /// </summary>
    Held,

    /// <summary>
    /// The raid won: experience lost.
    /// </summary>
    Lost,
}

/// <summary>
/// Every played faction's warden standing with each faction whose people it has handed over, saved with the game.
/// </summary>
public sealed class WardenBook
{
    /// <summary>
    /// The standings by (played faction, prisoner faction).
    /// </summary>
    readonly SortedDictionary<(int Holder, int Faction), WardenStanding> _standings = [];

    /// <summary>
    /// The standings by (played faction, prisoner faction).
    /// </summary>
    public IReadOnlyDictionary<(int Holder, int Faction), WardenStanding> Standings => _standings;

    /// <summary>
    /// The raids on their way on stage (<see cref="RaidStage"/>).
    /// </summary>
    public List<Staging> Stages { get; } = [];

    /// <summary>
    /// The return hunts out (<see cref="ReturnHunts"/>).
    /// </summary>
    public List<Hunt> Hunts { get; } = [];

    /// <summary>
    /// The staging of <paramref name="holder"/>'s standing with <paramref name="faction"/>, or null.
    /// </summary>
    public Staging? StagingOf(int holder, int faction) => Stages.FirstOrDefault(s => s.Holder == holder && s.Faction == faction);

    /// <summary>
    /// The standing of <paramref name="holder"/> with <paramref name="faction"/>, or null when it has none yet.
    /// </summary>
    public WardenStanding? Find(int holder, int faction) => _standings.GetValueOrDefault((holder, faction));

    /// <summary>
    /// The tier of <paramref name="holder"/> with <paramref name="faction"/>: 0 with no standing.
    /// </summary>
    public int TierOf(int holder, int faction) => Find(holder, faction)?.Tier ?? 0;

    /// <summary>
    /// The lowest resistance a captive of <paramref name="faction"/> held by <paramref name="holder"/> falls to.
    /// </summary>
    public double FloorOf(WardenSettings settings, int holder, int faction) =>
        holder < 0 || faction < 0 ? 0 : WardenRules.Floor(settings, TierOf(holder, faction));

    /// <summary>
    /// Adds experience to <paramref name="holder"/>'s standing with <paramref name="faction"/>.
    /// </summary>
    public void Earn(int holder, int faction, double experience)
    {
        if (holder < 0 || faction < 0 || !(experience > 0)) return;

        if (!_standings.TryGetValue((holder, faction), out var standing)) _standings[(holder, faction)] = standing = new WardenStanding();
        standing.Experience += experience;
        Stir(standing);
    }

    /// <summary>
    /// Notes that one of <paramref name="faction"/>'s people ran from <paramref name="holder"/> as an escaping slave: a lost reckoning may come
    /// again (<see cref="WardenStanding.Stirred"/>).
    /// </summary>
    public void Escaped(int holder, int faction)
    {
        if (Find(holder, faction) is { } standing) Stir(standing);
    }

    /// <summary>
    /// Stirs a standing that lost its last reckoning.
    /// </summary>
    static void Stir(WardenStanding standing)
    {
        if (standing.Retry) standing.Stirred = true;
    }

    /// <summary>
    /// The standings whose lost reckoning waits for a stir (<see cref="WardenStanding.Stirred"/>).
    /// </summary>
    public IEnumerable<(int Holder, int Faction)> AwaitingStir() => _standings.Where(s => s.Value is { Retry: true, Stirred: false }).Select(s => s.Key);

    /// <summary>
    /// The standings ready for a reckoning at <paramref name="now"/>: enough experience for the next tier, none under way, not resting.
    /// </summary>
    public List<(int Holder, int Faction)> Due(WardenSettings settings, double now) =>
        [.. _standings.Where(s => Ready(settings, s.Value, now)).Select(s => s.Key)];

    /// <summary>
    /// Whether a standing is ready for a reckoning at <paramref name="now"/>.
    /// </summary>
    static bool Ready(WardenSettings settings, WardenStanding s, double now) =>
        settings.On && s.Reckoning is null && now >= s.RestUntil && WardenRules.Next(settings, s.Tier) is { } next
        && (s.Retry ? s.Stirred : s.Experience >= next);

    /// <summary>
    /// The reckonings asked for before <paramref name="now"/> minus <see cref="WardenRules.RaidWaitHours"/> that never ended.
    /// </summary>
    public List<(int Holder, int Faction)> Stale(double now) =>
        [.. _standings.Where(s => s.Value.Reckoning is { } r && now - r.Asked >= WardenRules.RaidWaitHours).Select(s => s.Key)];

    /// <summary>
    /// The standings at the top tier whose faction's raid leader has not come yet.
    /// </summary>
    public List<(int Holder, int Faction)> AwaitingLeader() =>
        [.. _standings.Where(s => s.Value.Tier >= WardenRules.TopTier && !s.Value.LeaderMet).Select(s => s.Key)];

    /// <summary>
    /// Notes that the faction's raid leader came for a standing, or can't any more.
    /// </summary>
    public void MeetLeader(int holder, int faction)
    {
        if (Find(holder, faction) is { } s) s.LeaderMet = true;
    }

    /// <summary>
    /// Opens the next tier of a standing with no raid (its faction has none to send).
    /// </summary>
    public void Open(int holder, int faction)
    {
        if (Find(holder, faction) is not { } s) return;

        s.Tier = Math.Min(WardenRules.TopTier, s.Tier + 1);
        s.Reckoning = null;
    }

    /// <summary>
    /// Notes that a raid was asked for to test a standing.
    /// </summary>
    public void Ask(int holder, int faction, Reckoning reckoning)
    {
        if (Find(holder, faction) is { } s) s.Reckoning = reckoning;
    }

    /// <summary>
    /// A raid by <paramref name="faction"/> with <paramref name="campaignId"/> on outpost <paramref name="town"/> ended: the reckoning it was
    /// opens the next tier when held, else costs the loss share of the experience and rests.
    /// </summary>
    public ReckoningResult Ended(WardenSettings settings, int faction, string campaignId, int town, bool held, double now)
    {
        var found = _standings.FirstOrDefault(s => s.Key.Faction == faction && s.Value.Reckoning is { } r
            && r.Town == town && string.Equals(r.CampaignId, campaignId, StringComparison.Ordinal));
        if (found.Value is not { } standing) return ReckoningResult.None;

        standing.Reckoning = null;
        standing.Stirred = false;
        standing.Retry = !held;
        if (held)
        {
            standing.Tier = Math.Min(WardenRules.TopTier, standing.Tier + 1);
            return ReckoningResult.Held;
        }

        standing.Experience *= 1 - Math.Clamp(settings.LossPercent, 0, 100) / 100.0;
        standing.RestUntil = now + WardenRules.LossRestHours;
        return ReckoningResult.Lost;
    }

    #region Saving

    /// <summary>
    /// The save layout: 6 adds <see cref="WardenStanding.Retry"/> and <see cref="WardenStanding.Stirred"/>, 5 adds <see cref="Hunts"/>, 4 adds <see cref="WardenStanding.Beaten"/>, 3 <see cref="Stages"/>, 2 <see cref="WardenStanding.LeaderMet"/>; older ones
    /// are still read, with no leaders beaten, no stagings and their leaders not met.
    /// </summary>
    const int SaveVersion = 6;

    /// <summary>
    /// Writes the book.
    /// </summary>
    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(_standings.Count);
        foreach (var ((holder, faction), s) in _standings)
        {
            w.Write(holder);
            w.Write(faction);
            w.Write(s.Experience);
            w.Write(s.Tier);
            w.Write(s.RestUntil);
            w.Write(s.LeaderMet);
            w.Write(s.Retry);
            w.Write(s.Stirred);
            w.Write(s.Reckoning is not null);
            if (s.Reckoning is not { } r) continue;

            w.Write(r.CampaignId);
            w.Write(r.Town);
            w.Write(r.Asked);
        }

        w.Write(Stages.Count);
        foreach (var s in Stages) WriteStaging(w, s);
        WriteBeaten(w);
        w.Write(Hunts.Count);
        foreach (var h in Hunts) WriteHunt(w, h);
    }

    /// <summary>
    /// Each standing's beaten leaders, by holder and faction.
    /// </summary>
    void WriteBeaten(BinaryWriter w)
    {
        var beaten = _standings.Where(s => s.Value.Beaten.Count > 0).ToList();
        w.Write(beaten.Count);
        foreach (var ((holder, faction), s) in beaten)
        {
            w.Write(holder);
            w.Write(faction);
            w.Write(s.Beaten.Count);
            foreach (var key in s.Beaten) w.Write(key);
        }
    }

    /// <summary>
    /// The beaten leaders <see cref="WriteBeaten"/> wrote; one of a standing the book lacks is dropped.
    /// </summary>
    void ReadBeaten(BinaryReader r)
    {
        int count = r.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            var standing = Find(r.ReadInt32(), r.ReadInt32());
            int keys = r.ReadInt32();
            for (int k = 0; k < keys; k++)
            {
                string key = r.ReadString();
                standing?.Beaten.Add(key);
            }
        }
    }

    /// <summary>
    /// One return hunt, without its platoon, which is found again by its men.
    /// </summary>
    static void WriteHunt(BinaryWriter w, Hunt h)
    {
        w.Write(h.Holder);
        w.Write(h.Faction);
        w.Write(h.Leader);
        w.Write(h.Quarry);
        w.Write((byte)h.Phase);
        w.Write(h.Due);
    }

    /// <summary>
    /// One return hunt <see cref="WriteHunt"/> wrote.
    /// </summary>
    static Hunt ReadHunt(BinaryReader r) => new()
    {
        Holder = r.ReadInt32(), Faction = r.ReadInt32(), Leader = r.ReadString(), Quarry = r.ReadString(), Phase = (HuntPhase)r.ReadByte(),
        Due = r.ReadDouble(),
    };

    /// <summary>
    /// One staging, without its speech chains and order times, which a load starts again.
    /// </summary>
    static void WriteStaging(BinaryWriter w, Staging s)
    {
        w.Write(s.Holder);
        w.Write(s.Faction);
        w.Write(s.Town);
        w.Write(s.Leader);
        foreach (var at in (System.Numerics.Vector2[])[s.Stand, s.Gate, s.Far])
        {
            w.Write(at.X);
            w.Write(at.Y);
        }
        w.Write((byte)s.Phase);
        w.Write(s.Runner);
        w.Write(s.Band);
        w.Write(s.Since);
        w.Write(s.RunnerLeft);
    }

    /// <summary>
    /// One staging <see cref="WriteStaging"/> wrote.
    /// </summary>
    static Staging ReadStaging(BinaryReader r)
    {
        int holder = r.ReadInt32(), faction = r.ReadInt32(), town = r.ReadInt32();
        string leader = r.ReadString();
        var spots = new System.Numerics.Vector2[3];
        for (int i = 0; i < spots.Length; i++) spots[i] = new(r.ReadSingle(), r.ReadSingle());
        return new Staging
        {
            Holder = holder, Faction = faction, Town = town, Leader = leader, Stand = spots[0], Gate = spots[1], Far = spots[2],
            Phase = (StagePhase)r.ReadByte(), Runner = r.ReadInt32(), Band = r.ReadInt32(), Since = r.ReadDouble(), RunnerLeft = r.ReadDouble(),
        };
    }

    /// <summary>
    /// Reads a book <see cref="Write"/> wrote, replacing this one; another layout leaves it empty.
    /// </summary>
    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        _standings.Clear();
        Stages.Clear();
        Hunts.Clear();
        int version = r.ReadInt32();
        if (version is < 1 or > SaveVersion) return;

        int count = r.ReadInt32();
        for (int i = 0; i < count; i++) _standings[(r.ReadInt32(), r.ReadInt32())] = ReadStanding(r, version);
        if (version < 3) return;

        int stages = r.ReadInt32();
        for (int i = 0; i < stages; i++) Stages.Add(ReadStaging(r));
        if (version >= 4) ReadBeaten(r);
        if (version < 5) return;

        int hunts = r.ReadInt32();
        for (int i = 0; i < hunts; i++) Hunts.Add(ReadHunt(r));
    }

    /// <summary>
    /// One standing.
    /// </summary>
    static WardenStanding ReadStanding(BinaryReader r, int version)
    {
        var s = new WardenStanding { Experience = r.ReadDouble(), Tier = r.ReadInt32(), RestUntil = r.ReadDouble() };
        if (version >= 2) s.LeaderMet = r.ReadBoolean();
        if (version >= 6)
        {
            s.Retry = r.ReadBoolean();
            s.Stirred = r.ReadBoolean();
        }
        if (r.ReadBoolean()) s.Reckoning = new Reckoning(r.ReadString(), r.ReadInt32(), r.ReadDouble());
        return s;
    }

    #endregion
}
