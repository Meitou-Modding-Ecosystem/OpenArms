using System.Collections.Frozen;
using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using OpenArms.Strength;

namespace OpenArms.Slavery;

/// <summary>
/// Feeds the <see cref="CaptiveLedger"/> from the world (docs/open-arms.md "Volatility and resistance") and saves it. Every quarter game hour it
/// looks for the captives the player is involved with: player characters of slave state 1 or 2, slaves the player's faction owns, and prisoners in
/// the player's cages and poles. Each gets its lasting id the first time, so the ledger follows it across saves. It also hears the hits, knockouts
/// and meals that move the numbers, and doubles what the player's slaves learn of the trades they work at (docs/open-arms.md "Overseer desk").
/// </summary>
/// <param name="ledger">The ledger it feeds.</param>
/// <param name="overseers">The characters overseeing slaves now: a captive within <see cref="CaptiveRules.OverseerReach"/> of one is overseen.</param>
/// <param name="warden">Warden experience: each captive's resistance floor and the warden part of its reading.</param>
public sealed class CaptiveSystem(CaptiveLedger ledger, Func<IReadOnlyCollection<CharacterId>>? overseers = null,
    FactionStrength? strength = null, Func<StrengthSettings>? strengthSettings = null, Func<Warden.WardenSystem?>? warden = null) : ITickSystem, IModSaveData,
    IHealthChangeObserver, IKnockoutObserver, IItemUseObserver, IExperienceFilter
{
    #region Looking

    /// <summary>
    /// Game hours between looks.
    /// </summary>
    public const double LookHours = 0.25;

    /// <summary>
    /// How near another captive must be to count as met: looting distance.
    /// </summary>
    public const float MeetingReach = 20;

    /// <summary>
    /// The game's slave states: 1 slave, 2 escaping.
    /// </summary>
    internal const byte SlaveStateValue = 1, EscapingState = 2;

    /// <summary>
    /// Hunger levels (0 to 3) below which a captive counts as malnourished and as starving.
    /// </summary>
    const float MalnourishedBelow = 2, StarvingBelow = 1;

    /// <summary>
    /// The stats that make a fighter.
    /// </summary>
    static readonly StatsEnumerated[] CombatStats =
    [
        StatsEnumerated.MeleeAttack, StatsEnumerated.MeleeDefence, StatsEnumerated.MartialArts, StatsEnumerated.Dodge, StatsEnumerated.Strength,
    ];

    /// <summary>
    /// A character's best combat stat (0 without stats): it raises a slave's volatility each day and can make the offer harder to accept.
    /// </summary>
    public static double BestCombatStat(CharacterCold c) => c.Stats is { } stats ? CombatStats.Max(s => stats[s]) : 0;

    /// <summary>
    /// The game hour of the last look; minus infinity before the first.
    /// </summary>
    double _lastLook = double.NegativeInfinity;

    /// <summary>
    /// The captives of the ledger missed by the last look while in the world. One missed by two looks in a row is gone; one out of the world (an
    /// unloaded zone, a load not finished) keeps its record.
    /// </summary>
    HashSet<ulong> _missing = [];

    /// <summary>
    /// The ledger's rows as text after the last look, for the F10 row (which must not touch the world).
    /// </summary>
    public IReadOnlyList<string> Report { get; private set; } = [];

    /// <summary>
    /// Looks every <see cref="LookHours"/>.
    /// </summary>
    public void SlowWorld(World world)
    {
        PublishReadings(world);
        if (world.GameHours - _lastLook < LookHours) return;

        _lastLook = world.GameHours;
        var seen = Seen(world, OverseerSpots(world), warden?.Invoke());
        var gone = Gone(world, seen);
        ledger.Step(world.GameHours, seen, gone.Contains);
        Practise(world);
        Report = Rows(world);
        PublishSlaves(world);
        _refusals = Refusals(world);
        _wardens = Wardens(world);
        PublishReadings(world);
    }

    public void Write(Stream stream) => ledger.Write(stream);

    /// <summary>
    /// Loads the ledger; the next slow step looks at once, whatever game hour the world before the load had reached.
    /// </summary>
    public void Read(Stream stream)
    {
        ledger.Read(stream);
        _lastLook = double.NegativeInfinity;
        _missing = [];
    }

    /// <summary>
    /// The captives of the ledger a look found gone: in the world but not seen as captives now and at the look before (freed, recruited, sold,
    /// dead).
    /// </summary>
    HashSet<ulong> Gone(World world, IReadOnlyCollection<CaptiveSeen> seen)
    {
        var present = seen.Select(s => s.Id).ToHashSet();
        var missing = ledger.Records.Keys.Where(id => !present.Contains(id) && InWorld(world, id)).ToHashSet();
        var gone = missing.Where(_missing.Contains).ToHashSet();
        _missing = missing;
        return gone;
    }

    /// <summary>
    /// Whether the character of a lasting id is in the world now.
    /// </summary>
    static bool InWorld(World world, ulong id) => !world.LastingIds.Find(new LastingId(id)).IsNone;

    /// <summary>
    /// The captives the player is involved with, alive in the world now, with who is near whom.
    /// </summary>
    static List<CaptiveSeen> Seen(World world, IReadOnlyList<Vector3> overseen, Warden.WardenSystem? warden = null)
    {
        var table = world.Characters;
        var found = new List<(int Slot, ulong Id, Bond Bond, CharacterCold Cold)>();
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { Medical.Dead: false } c) continue;
            if (BondOf(world, c) is not { } bond) continue;

            found.Add((s, world.LastingIds.GetOrGive(table.IdOf(s)).Value, bond, c));
        }

        return [.. found.Select(f => Look(f.Id, f.Bond, f.Cold, Near(world, f.Slot, f.Id, found.Select(o => (o.Slot, o.Id))))
            with { Overseen = Overseen(world.Characters.Next[f.Slot].Position, overseen), ResistanceFloor = warden?.FloorOf(world, f.Cold) ?? 0 })];
    }

    /// <summary>
    /// The players' part in a character (any faction a human plays, <see cref="Played"/>), or null when no player has one.
    /// </summary>
    public static Bond? BondOf(World world, CharacterCold c)
    {
        if (c.SlaveState is SlaveStateValue or EscapingState)
        {
            if (c.IsPlayer) return Bond.PlayerIsSlave;
            return Played.Faction(world, c.SlaveOwner) ? Bond.OwnedByPlayer : null;
        }
        if (c.IsPlayer || !c.IsImprisoned || c.InWhat is not { } holder) return null;

        return world.Fixtures.Find(holder) is { } fixture && Played.Faction(world, fixture.Owner) ? Bond.HeldByPlayer : null;
    }

    /// <summary>
    /// One captive's state for the checks.
    /// </summary>
    static CaptiveSeen Look(ulong id, Bond bond, CharacterCold c, IReadOnlyList<ulong> near) => new(id, bond,
        Escaping: c.SlaveState == EscapingState,
        Healthy: HealthShare(c.Medical) >= CaptiveRules.HealthyShare,
        Fed: c.Medical is { } m ? FedOf(m.Hunger) : Fed.Fed,
        Down: c.Medical is { Unconscious: true } or { Crawling: true },
        CombatStat: BestCombatStat(c),
        Near: near);

    /// <summary>
    /// How fed a hunger (0 to 3) is: fed, malnourished or starving.
    /// </summary>
    public static Fed FedOf(float hunger) => hunger < StarvingBelow ? Fed.Starving : hunger < MalnourishedBelow ? Fed.Malnourished : Fed.Fed;

    /// <summary>
    /// Where the overseers stand now.
    /// </summary>
    List<Vector3> OverseerSpots(World world)
    {
        var spots = new List<Vector3>();
        foreach (var who in overseers?.Invoke() ?? [])
        {
            if (world.Characters.TryResolveNext(who, out int slot) && world.Characters.Next[slot].Alive) spots.Add(world.Characters.Next[slot].Position);
        }

        return spots;
    }

    /// <summary>
    /// Whether a captive at <paramref name="at"/> is within reach of an overseer.
    /// </summary>
    static bool Overseen(Vector3 at, IReadOnlyList<Vector3> overseers) =>
        overseers.Any(o => Vector3.Distance(at, o) <= CaptiveRules.OverseerReach);

    /// <summary>
    /// The share of its parts' health it has, 0 to 1.
    /// </summary>
    static double HealthShare(MedicalState? medical)
    {
        if (medical is null || medical.Parts.Count == 0) return 1;

        double max = medical.Parts.Sum(p => p.MaxHp);
        return max <= 0 ? 1 : medical.Parts.Sum(p => Math.Max(0, p.Flesh)) / max;
    }

    /// <summary>
    /// The other captives within <see cref="MeetingReach"/> of one.
    /// </summary>
    static List<ulong> Near(World world, int slot, ulong id, IEnumerable<(int Slot, ulong Id)> others)
    {
        var at = world.Characters.Next[slot].Position;
        return [.. others.Where(o => o.Id != id && Vector3.Distance(at, world.Characters.Next[o.Slot].Position) <= MeetingReach).Select(o => o.Id)];
    }

    /// <summary>
    /// One line per captive: its name, part and numbers.
    /// </summary>
    IReadOnlyList<string> Rows(World world) => [.. ledger.Records.Select(r => Row(world, r.Key, r.Value))];

    /// <summary>
    /// One captive's line.
    /// </summary>
    static string Row(World world, ulong id, CaptiveRecord r)
    {
        var who = world.LastingIds.Find(new LastingId(id));
        string name = world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Cold(slot)?.Name ?? "?" : "?";
        return $"{name}: {r.Bond}, {r.Hours:0} h, volatility {r.Volatility:0}, resistance {r.Resistance:0}, escapes {r.Escapes}";
    }

    #endregion

    #region Training

    /// <summary>
    /// The engine's experience rules, for a lock picked; <see cref="XpService.Lockpicking"/> reads neither the constants nor the options.
    /// </summary>
    static readonly XpService Experience = new(GameConstants.Default, BodyOptions.Default);

    /// <summary>
    /// Each restless slave that has not yet practised today learns lockpicking as from one lock picked (<see cref="CaptiveLedger.Practise"/>).
    /// </summary>
    void Practise(World world)
    {
        foreach (ulong id in ledger.Practise(world.GameHours))
        {
            var who = world.LastingIds.Find(new LastingId(id));
            if (!world.Characters.TryResolveNext(who, out int slot)) continue;
            if (world.Characters.Cold(slot) is { Stats: { } stats, Race: { } race }) Experience.Lockpicking(stats, race, success: true);
        }
    }

    /// <summary>
    /// The trades a slave learns twice as fast.
    /// </summary>
    public static readonly FrozenSet<StatsEnumerated> SlaveTrades =
        new[] { StatsEnumerated.Labouring, StatsEnumerated.Cooking, StatsEnumerated.Farming, StatsEnumerated.Science }.ToFrozenSet();

    /// <summary>
    /// How much faster a slave learns its trades.
    /// </summary>
    public const float TradeExperience = 2;

    /// <summary>
    /// The player's slaves after the last look, read by the experience filter on any thread.
    /// </summary>
    volatile FrozenSet<CharacterId> _slaves = FrozenSet<CharacterId>.Empty;

    /// <summary>
    /// The player's slaves after the last look.
    /// </summary>
    public IReadOnlySet<CharacterId> Slaves => _slaves;

    /// <summary>
    /// Doubles a slave's experience of its trades.
    /// </summary>
    public float Gain(World world, in ExperienceGain gain) => TradeGain(gain.Skill, gain.Amount, _slaves.Contains(gain.Character));

    /// <summary>
    /// What a gain of <paramref name="amount"/> in <paramref name="skill"/> comes to: doubled for a slave in its trades.
    /// </summary>
    public static float TradeGain(StatsEnumerated skill, float amount, bool slave) => slave && SlaveTrades.Contains(skill) ? amount * TradeExperience : amount;

    /// <summary>
    /// Publishes the player's slaves for the experience filter.
    /// </summary>
    void PublishSlaves(World world)
    {
        var slaves = new HashSet<CharacterId>();
        foreach (var (id, record) in ledger.Records)
        {
            if (record.Bond != Bond.OwnedByPlayer) continue;
            if (world.LastingIds.Find(new LastingId(id)) is { IsNone: false } who) slaves.Add(who);
        }

        _slaves = slaves.ToFrozenSet();
    }

    #endregion

    #region Readings

    /// <summary>
    /// The numbers of each captive of the ledger in the world after the last look, by character, for its character panel (which must not touch
    /// the world).
    /// </summary>
    volatile FrozenDictionary<CharacterId, CaptiveReading> _readings = FrozenDictionary<CharacterId, CaptiveReading>.Empty;

    /// <summary>
    /// The numbers of each captive of the ledger in the world after the last look, by character.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, CaptiveReading> Readings => _readings;

    /// <summary>
    /// Each held captive's strength refusal chance by lasting id, worked out at the last look (docs/open-arms.md "Strength"); empty while the
    /// check is off.
    /// </summary>
    IReadOnlyDictionary<ulong, double> _refusals = new Dictionary<ulong, double>();

    /// <summary>
    /// The strength refusal chance of each captive with resistance in the world, against the faction holding it. Its holder's numbers come from
    /// <see cref="FactionStrength"/>, measured at most once a game hour.
    /// </summary>
    Dictionary<ulong, double> Refusals(World world)
    {
        var refusals = new Dictionary<ulong, double>();
        if (strength is null || strengthSettings?.Invoke() is not { Scale: > 0 } settings) return refusals;

        foreach (var (id, record) in ledger.Records)
        {
            if (!record.HasResistance || world.LastingIds.Find(new LastingId(id)) is not { IsNone: false } who) continue;
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } c) continue;
            int holder = HolderOf(world, c);
            if (holder < 0) continue;

            refusals[id] = CaptiveChecks.RefusalChance(world, c, holder, strength, settings);
        }

        return refusals;
    }

    /// <summary>
    /// Each held captive's warden reading by lasting id, worked out at the last look (docs/open-arms.md "Warden experience"); empty while warden
    /// experience is off.
    /// </summary>
    IReadOnlyDictionary<ulong, Warden.WardenReading> _wardens = new Dictionary<ulong, Warden.WardenReading>();

    /// <summary>
    /// The warden reading of each captive with resistance in the world, against the faction holding it.
    /// </summary>
    Dictionary<ulong, Warden.WardenReading> Wardens(World world)
    {
        var wardens = new Dictionary<ulong, Warden.WardenReading>();
        if (warden?.Invoke() is not { } system) return wardens;

        foreach (var (id, record) in ledger.Records)
        {
            if (!record.HasResistance || world.LastingIds.Find(new LastingId(id)) is not { IsNone: false } who) continue;
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } c) continue;
            if (system.ReadingOf(world, c) is { } reading) wardens[id] = reading;
        }

        return wardens;
    }

    /// <summary>
    /// The played faction holding a captive: a slave's owner, or the owner of the cage or pole it is in; -1 for none.
    /// </summary>
    public static int HolderOf(World world, CharacterCold c)
    {
        if (c.SlaveState is SlaveStateValue or EscapingState) return Played.Faction(world, c.SlaveOwner) ? c.SlaveOwner : -1;
        if (!c.IsImprisoned || c.InWhat is not { } holder || world.Fixtures.Find(holder) is not { } fixture) return -1;

        return Played.Faction(world, fixture.Owner) ? fixture.Owner : -1;
    }

    /// <summary>
    /// Publishes the numbers of each captive of the ledger in the world.
    /// </summary>
    void PublishReadings(World world)
    {
        var readings = new Dictionary<CharacterId, CaptiveReading>();
        foreach (var (id, record) in ledger.Records)
        {
            if (world.LastingIds.Find(new LastingId(id)) is { IsNone: false } who)
                readings[who] = CaptiveReading.Of(record, _refusals.TryGetValue(id, out double refusal) ? refusal : null, _wardens.GetValueOrDefault(id));
        }

        _readings = readings.ToFrozenDictionary();
    }

    #endregion

    #region Happenings

    /// <summary>
    /// A hit's flesh lost lowers the captive's numbers.
    /// </summary>
    public void HealthChanged(World world, in HealthChange change)
    {
        if (change.Kind != HealthChangeKind.Hit || change.Value != HealthValue.Flesh || change.Delta >= 0) return;
        if (Known(world, change.Character) is { } id) ledger.Damaged(id, -change.Delta);
    }

    /// <summary>
    /// A knockout lowers the captive's resistance.
    /// </summary>
    public void KnockoutChanged(World world, in KnockoutChange change)
    {
        if (change.Unconscious && Known(world, change.Character) is { } id) ledger.KnockedOut(id);
    }

    /// <summary>
    /// A bite eaten (its amount is the nutrition) lowers the captive's resistance.
    /// </summary>
    public void ItemUsedUp(World world, in ItemUsed use)
    {
        if (use.Kind == ItemUseKind.Eaten && Known(world, use.User) is { } id) ledger.Ate(id, use.Amount);
    }

    /// <summary>
    /// The lasting id of a character the ledger keeps, or null (an observer only reads: it never gives an id).
    /// </summary>
    ulong? Known(World world, CharacterId character)
    {
        if (!world.Characters.TryResolveNext(character, out int slot) || world.Characters.Cold(slot) is not { LastingId.IsNone: false } c) return null;

        ulong id = c.LastingId.Value;
        return ledger.Find(id) is null ? null : id;
    }

    #endregion
}
