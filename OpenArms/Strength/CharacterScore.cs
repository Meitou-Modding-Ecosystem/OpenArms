using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace OpenArms.Strength;

/// <summary>
/// A character's points (docs/open-arms.md "Strength"). Everyone is priced in the same assumed kit, a weapon of the class of its best weapon
/// skill at Edge Type 1 and Standard medium armour, so the check compares training and race, never what someone carries today.
/// </summary>
public static class CharacterScore
{
    /// <summary>
    /// The assumed weapon's maker level: Edge Type 1.
    /// </summary>
    public const double AssumedWeaponLevel = 70;

    /// <summary>
    /// The stats every fighter uses, whatever it wields.
    /// </summary>
    static readonly StatsEnumerated[] Body =
    [
        StatsEnumerated.Toughness, StatsEnumerated.Dexterity, StatsEnumerated.MeleeAttack, StatsEnumerated.MeleeDefence, StatsEnumerated.Dodge,
        StatsEnumerated.Athletics,
    ];

    /// <summary>
    /// The weapon skills and the class each prices as. Martial arts was never measured, so it prices as the katana baseline; crossbows are not
    /// melee and are left out.
    /// </summary>
    static readonly (StatsEnumerated Skill, WeaponClass Class)[] Weapons =
    [
        (StatsEnumerated.Katanas, WeaponClass.Katana), (StatsEnumerated.Sabres, WeaponClass.Sabre), (StatsEnumerated.Hackers, WeaponClass.Hacker),
        (StatsEnumerated.HeavyWeapons, WeaponClass.Heavy), (StatsEnumerated.Blunt, WeaponClass.Blunt), (StatsEnumerated.Polearms, WeaponClass.Polearm),
        (StatsEnumerated.MartialArts, WeaponClass.Katana),
    ];

    /// <summary>
    /// The class a weapon of <paramref name="skill"/> prices as; a skill that is no melee weapon's prices as the katana baseline.
    /// </summary>
    public static WeaponClass ClassOf(StatsEnumerated skill)
    {
        foreach (var (s, cls) in Weapons)
            if (s == skill) return cls;

        return WeaponClass.Katana;
    }

    /// <summary>
    /// The measured races by record id (SquadArena results/point-refit, refit/gen.py).
    /// </summary>
    static readonly Dictionary<string, FighterRace> RaceIds = new(StringComparer.Ordinal)
    {
        ["17946-stick_people.mod"] = FighterRace.Skeleton,
        ["57782-Newwworld.mod"] = FighterRace.Soldierbot,
        ["5276-chareditor.mod"] = FighterRace.Shek,
        ["18961-gamedata.base"] = FighterRace.HiveSoldier,
        ["2603-gamedata.base"] = FighterRace.Cannibal,
        ["18019-gamedata.base"] = FighterRace.Scorchlander,
        ["18960-gamedata.base"] = FighterRace.HiveWorker,
        ["42027-rebirth.mod"] = FighterRace.Fogman,
    };

    /// <summary>
    /// Every stat a price reads: the body stats, strength and the melee weapon skills.
    /// </summary>
    public static IEnumerable<StatsEnumerated> Priced => [.. Body, StatsEnumerated.Strength, .. Weapons.Select(w => w.Skill)];

    /// <summary>
    /// A character's points, or 0 without stats.
    /// </summary>
    public static double Value(CharacterCold c) => c.Stats is { } stats ? PointFormula.Value(FighterOf(s => stats[s], RaceOf(c.Race))) : 0;

    /// <summary>
    /// The fighter a character of these stats and race is priced as: its stats level is the mean of the body stats and its best weapon skill,
    /// that skill's class its weapon.
    /// </summary>
    public static Fighter FighterOf(Func<StatsEnumerated, float> stat, FighterRace race)
    {
        var best = Weapons.MaxBy(w => stat(w.Skill));
        double level = (Body.Sum(s => (double)stat(s)) + stat(best.Skill)) / (Body.Length + 1);
        return new Fighter(level, race, best.Class, AssumedWeaponLevel, ArmourWeight.Medium, 50, stat(StatsEnumerated.Strength));
    }

    /// <summary>
    /// The measured race a race prices as: by record id, then by name, a robot as a Skeleton, anything else as a Greenlander.
    /// </summary>
    public static FighterRace RaceOf(RaceData? race)
    {
        if (race is null) return FighterRace.Greenlander;
        if (RaceIds.TryGetValue(race.StringId, out var known)) return known;

        return ByName(race.Name) ?? (race.IsRobot ? FighterRace.Skeleton : FighterRace.Greenlander);
    }

    /// <summary>
    /// The measured race a race's name names, or null.
    /// </summary>
    static FighterRace? ByName(string name)
    {
        bool Has(string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);

        if (Has("Soldierbot")) return FighterRace.Soldierbot;
        if (Has("Fog")) return FighterRace.Fogman;
        if (Has("Shek")) return FighterRace.Shek;
        if (Has("Scorch")) return FighterRace.Scorchlander;
        if (Has("Hive") || Has("Drone")) return Has("Soldier") ? FighterRace.HiveSoldier : FighterRace.HiveWorker;
        return null;
    }
}
