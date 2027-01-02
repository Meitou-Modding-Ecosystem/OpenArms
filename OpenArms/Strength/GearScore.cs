using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace OpenArms.Strength;

/// <summary>
/// Pricing a man in the gear he carries (docs/open-arms.md "Reckoning points"): his weapon's class and maker level, his armour's weight and
/// quality, his race, all on <see cref="PointFormula"/>. A reckoning sets his stats so he is worth what his part in it asks.
/// </summary>
public static class GearScore
{
    #region Kit

    /// <summary>
    /// The maker level a man with no weapon in hand is priced at: the formula's Catun No.3 baseline.
    /// </summary>
    public const double BareLevel = 40;

    /// <summary>
    /// The fighter <paramref name="c"/> is as he is equipped, at <paramref name="stats"/>: his weapon in hand (none: the katana baseline), the
    /// heaviest armour he wears and its mean quality, his race.
    /// </summary>
    public static Fighter KitOf(CharacterCold c, CombatDatabase combat, double stats)
    {
        var weapon = c.Fighter?.Weapon;
        var cls = weapon is null ? WeaponClass.Katana : CharacterScore.ClassOf(weapon.Skill);
        double level = InHand(c) is { } held ? held.GearLevel : BareLevel;
        var (armour, quality) = Armour(c, combat);
        return new Fighter(stats, CharacterScore.RaceOf(c.Race), cls, level, armour, quality);
    }

    /// <summary>
    /// The item of the weapon in hand: the first weapon of the section his fighter draws from, or null.
    /// </summary>
    static ItemInstance? InHand(CharacterCold c)
    {
        if (c.Inventory is not { } inventory || c.Fighter is not { Weapon: not null } f) return null;

        string section = f.WeaponIsBack ? "back" : "hip";
        return inventory.Items.Find(i => i.Type == Meitou.Data.Fcs.FcsRecordType.Weapon && i.Section == section);
    }

    /// <summary>
    /// The weight of the heaviest armour <paramref name="c"/> wears (cloth counts as none) and the mean level of the pieces of that weight, 50
    /// with none.
    /// </summary>
    static (ArmourWeight Weight, double Quality) Armour(CharacterCold c, CombatDatabase combat)
    {
        var worn = new List<(ArmourClass Class, int Level)>();
        foreach (var item in c.Inventory?.Items ?? [])
        {
            if (item.Type != Meitou.Data.Fcs.FcsRecordType.Armour || !InventoryCommands.IsEquipmentSection(item.Section)) continue;
            if (combat.Armour(item.Record) is { } data) worn.Add((data.Class, item.GearLevel));
        }

        return Weighed(worn);
    }

    /// <summary>
    /// The weight and quality of armour <paramref name="worn"/> as its class and level: the heaviest class above cloth, the mean level of its
    /// pieces; no armour above cloth is none at quality 50.
    /// </summary>
    public static (ArmourWeight Weight, double Quality) Weighed(IReadOnlyCollection<(ArmourClass Class, int Level)> worn)
    {
        var heavy = worn.Where(w => w.Class > ArmourClass.Cloth).ToList();
        if (heavy.Count == 0) return (ArmourWeight.None, 50);

        var top = heavy.Max(w => w.Class);
        double quality = heavy.Where(w => w.Class == top).Average(w => w.Level);
        var weight = top switch { ArmourClass.Light => ArmourWeight.Light, ArmourClass.Medium => ArmourWeight.Medium, _ => ArmourWeight.Heavy };
        return (weight, quality);
    }

    #endregion

    #region Stats

    /// <summary>
    /// The lowest and highest stats the formula prices: past them its value is held.
    /// </summary>
    public const double LowestStats = 10, HighestStats = 70;

    /// <summary>
    /// The stats at which <paramref name="kit"/> is worth <paramref name="points"/>, held to <see cref="LowestStats"/> and
    /// <see cref="HighestStats"/>: a kit worth more than that at the lowest stays at the lowest.
    /// </summary>
    public static double StatsFor(Fighter kit, double points)
    {
        double low = LowestStats, high = HighestStats;
        if (Worth(kit, low) >= points) return low;
        if (Worth(kit, high) <= points) return high;

        for (int i = 0; i < 40; i++)
        {
            double mid = (low + high) / 2;
            if (Worth(kit, mid) < points) low = mid;
            else high = mid;
        }
        return Math.Round((low + high) / 2, 1);
    }

    /// <summary>
    /// The points <paramref name="kit"/> is worth at <paramref name="stats"/>, his strength with them.
    /// </summary>
    public static double Worth(Fighter kit, double stats) => PointFormula.Value(kit with { Stats = stats, Strength = stats });

    /// <summary>
    /// The stats the formula reads (<see cref="CharacterScore"/>'s body stats, strength and every melee weapon skill) set to
    /// <paramref name="stats"/>.
    /// </summary>
    public static void Set(CharacterCold c, double stats)
    {
        if (c.Stats is not { } table) return;

        foreach (var stat in CharacterScore.Priced) table[stat] = (float)stats;
    }

    #endregion
}
