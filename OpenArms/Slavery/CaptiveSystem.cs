using System.Numerics;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace OpenArms.Slavery;

/// <summary>
/// Feeds the <see cref="CaptiveLedger"/> from the world (docs/open-arms.md "Volatility and resistance") and saves it. Every quarter game hour it
/// looks for the captives the player is involved with: player characters of slave state 1 or 2, slaves the player's faction owns, and prisoners in
/// the player's cages and poles. Each gets its lasting id the first time, so the ledger follows it across saves. It also hears the hits, knockouts
/// and meals that move the numbers.
/// </summary>
public sealed class CaptiveSystem(CaptiveLedger ledger) : ITickSystem, IModSaveData, IHealthChangeObserver, IKnockoutObserver, IItemUseObserver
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
    const byte SlaveStateValue = 1, EscapingState = 2;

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
    /// The game hour of the last look; minus infinity before the first.
    /// </summary>
    double _lastLook = double.NegativeInfinity;

    /// <summary>
    /// The ledger's rows as text after the last look, for the F10 row (which must not touch the world).
    /// </summary>
    public IReadOnlyList<string> Report { get; private set; } = [];

    /// <summary>
    /// Looks every <see cref="LookHours"/>.
    /// </summary>
    public void SlowWorld(World world)
    {
        if (world.GameHours - _lastLook < LookHours) return;

        _lastLook = world.GameHours;
        ledger.Step(world.GameHours, Seen(world));
        Report = Rows(world);
    }

    public void Write(Stream stream) => ledger.Write(stream);

    public void Read(Stream stream) => ledger.Read(stream);

    /// <summary>
    /// The captives the player is involved with, alive in the world now, with who is near whom.
    /// </summary>
    static List<CaptiveSeen> Seen(World world)
    {
        var table = world.Characters;
        var found = new List<(int Slot, ulong Id, Bond Bond, CharacterCold Cold)>();
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { Medical.Dead: false } c) continue;
            if (BondOf(world, c) is not { } bond) continue;

            found.Add((s, world.LastingIds.GetOrGive(table.IdOf(s)).Value, bond, c));
        }

        return [.. found.Select(f => Look(f.Id, f.Bond, f.Cold, Near(world, f.Slot, f.Id, found.Select(o => (o.Slot, o.Id)))))];
    }

    /// <summary>
    /// The player's part in a character, or null when the player has none.
    /// </summary>
    public static Bond? BondOf(World world, CharacterCold c)
    {
        if (c.SlaveState is SlaveStateValue or EscapingState)
        {
            if (c.IsPlayer) return Bond.PlayerIsSlave;
            return c.SlaveOwner >= 0 && c.SlaveOwner == world.Player.Faction ? Bond.OwnedByPlayer : null;
        }
        if (c.IsPlayer || !c.IsImprisoned || c.InWhat is not { } holder) return null;

        return world.Fixtures.Find(holder) is { } fixture && fixture.Owner >= 0 && fixture.Owner == world.Player.Faction ? Bond.HeldByPlayer : null;
    }

    /// <summary>
    /// One captive's state for the checks.
    /// </summary>
    static CaptiveSeen Look(ulong id, Bond bond, CharacterCold c, IReadOnlyList<ulong> near) => new(id, bond,
        Escaping: c.SlaveState == EscapingState,
        Healthy: HealthShare(c.Medical) >= CaptiveRules.HealthyShare,
        Fed: c.Medical is not { } m ? Fed.Fed : m.Hunger < StarvingBelow ? Fed.Starving : m.Hunger < MalnourishedBelow ? Fed.Malnourished : Fed.Fed,
        Down: c.Medical is { Unconscious: true } or { Crawling: true },
        CombatStat: c.Stats is { } stats ? CombatStats.Max(s => stats[s]) : 0,
        Near: near);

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
