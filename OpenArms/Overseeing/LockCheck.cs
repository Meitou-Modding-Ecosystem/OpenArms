using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace OpenArms.Overseeing;

/// <summary>
/// The lock settings (Open Arms settings "Locking XP" and "Lock check difficulty").
/// </summary>
/// <param name="XpPercent">The Engineering a lock trains, in percent of one lockpicking roll's.</param>
/// <param name="Difficulty">How much a better cage lowers the pass chance, in percent of the usual 0.5 per point of quality.</param>
public sealed record LockSettings(int XpPercent = 100, int Difficulty = 100)
{
    /// <summary>
    /// The settings as they ship.
    /// </summary>
    public static LockSettings Default { get; } = new();
}

/// <summary>
/// How an overseer's last lock of a cage came out (<see cref="LockCheck"/>).
/// </summary>
public enum LockResult : byte
{
    /// <summary>
    /// Not locked by an overseer yet.
    /// </summary>
    None,

    /// <summary>
    /// Passed by a wide margin: the lock sits tighter than the cage's own.
    /// </summary>
    Clean,

    /// <summary>
    /// Passed.
    /// </summary>
    Good,

    /// <summary>
    /// Failed: the lock is weaker than the cage's own.
    /// </summary>
    Sloppy,

    /// <summary>
    /// Failed badly: the lock is much weaker.
    /// </summary>
    Botched,
}

/// <summary>
/// The overseer's lock (docs/open-arms.md "Locking"): the cage's quality from its record, then a skill term and a check from the overseer's
/// Engineering and Dexterity. Pure, so tests and saves give the same answers.
/// </summary>
public static class LockCheck
{
    /// <summary>
    /// Quality is this plus the cage record's hardness and lock level bonus, kept between <see cref="MinQuality"/> and <see cref="MaxQuality"/>:
    /// a Prisoner Cage (hardness 50) is 75, the player's faction's average roll for a cage it builds.
    /// </summary>
    public const int QualityBase = 25, MinQuality = 10, MaxQuality = 95;

    /// <summary>
    /// The lowest and highest level a lock is left at.
    /// </summary>
    public const int MinLevel = 5, MaxLevel = 100;

    /// <summary>
    /// The skill score that adds nothing and passes a quality 75 cage half the time.
    /// </summary>
    public const double Pivot = 40;

    /// <summary>
    /// How far over the pass chance a clean lock's roll lands, and how far under it a botch's.
    /// </summary>
    public const double CleanMargin = 50, BotchMargin = -30;

    /// <summary>
    /// How long locking takes, in game hours: about two seconds at normal speed (an overseer's other work takes <see cref="OverseerJob.WorkHours"/>).
    /// </summary>
    public const double Hours = OverseerJob.WorkHours / 3;

    /// <summary>
    /// The Engineering one lock trains, before the race's multiplier, as one lockpicking roll trains Lockpicking: passed, failed.
    /// </summary>
    public const float PassedXp = 1.2f, FailedXp = 0.24f;

    /// <summary>
    /// The cage's quality.
    /// </summary>
    public static int Quality(float hardness, int bonus) => Math.Clamp((int)MathF.Round(QualityBase + hardness + bonus), MinQuality, MaxQuality);

    /// <summary>
    /// The overseer's skill score: three parts Engineering, one part Dexterity.
    /// </summary>
    public static double Skill(double engineering, double dexterity) => 0.75 * engineering + 0.25 * dexterity;

    /// <summary>
    /// What the overseer's skill adds to every lock it makes: one per 5 points over <see cref="Pivot"/>, less under it.
    /// </summary>
    public static int SkillTerm(double skill) => (int)Math.Round((skill - Pivot) / 5, MidpointRounding.AwayFromZero);

    /// <summary>
    /// The chance, in percent, of passing the check: 1.2 per point of skill over <see cref="Pivot"/>, 0.5 off per point of quality over 75
    /// (times <paramref name="difficulty"/> percent), from 5 to 95.
    /// </summary>
    public static double PassChance(double skill, int quality, int difficulty = 100) =>
        Math.Clamp(50 + 1.2 * (skill - Pivot) - 0.5 * difficulty / 100 * (quality - 75), 5, 95);

    /// <summary>
    /// The check's result for a roll from 0 to 99 against the pass chance, by the margin between them.
    /// </summary>
    public static LockResult ResultOf(int roll, double passChance)
    {
        double margin = passChance - roll;
        if (margin >= CleanMargin) return LockResult.Clean;
        if (margin > 0) return LockResult.Good;

        return margin > BotchMargin ? LockResult.Sloppy : LockResult.Botched;
    }

    /// <summary>
    /// The lowest and highest the result adds to the lock.
    /// </summary>
    public static (int Low, int High) Range(LockResult result) => result switch
    {
        LockResult.Clean => (5, 10),
        LockResult.Good => (0, 5),
        LockResult.Sloppy => (-20, -10),
        LockResult.Botched => (-35, -25),
        _ => (0, 0),
    };

    /// <summary>
    /// What the result adds to the lock, picked within its <see cref="Range"/> by a roll from 0 to 99.
    /// </summary>
    public static int CheckTerm(LockResult result, int roll)
    {
        var (low, high) = Range(result);
        return low + roll % (high - low + 1);
    }

    /// <summary>
    /// The level the lock is left at.
    /// </summary>
    public static int Level(int quality, int skillTerm, int checkTerm) => Math.Clamp(quality + skillTerm + checkTerm, MinLevel, MaxLevel);

    /// <summary>
    /// Whether the lock failed the check.
    /// </summary>
    public static bool Failed(LockResult result) => result is LockResult.Sloppy or LockResult.Botched;

    /// <summary>
    /// The Engineering the lock trains, before the race's multiplier.
    /// </summary>
    public static float Xp(LockResult result) => Failed(result) ? FailedXp : PassedXp;

    /// <summary>
    /// The Engineering the lock trains: <see cref="Xp"/> times the race's Engineering multiplier and the setting's <paramref name="percent"/>.
    /// </summary>
    public static float Training(LockResult result, float raceMultiplier, int percent) => Xp(result) * raceMultiplier * percent / 100f;

    /// <summary>
    /// The quality of <paramref name="cage"/>: its lock's hardness (the record's) and its record's <c>lock level bonus</c>, 0 without data.
    /// </summary>
    public static int QualityOf(World world, GameDatabase? data, Fixture cage)
    {
        int bonus = data is not null && world.Buildings.Find(cage.Building) is { } site ? data.Find(site.Record)?.GetInt("lock level bonus") ?? 0 : 0;
        return Quality(cage.Lock?.Hardness ?? 0, bonus);
    }

    /// <summary>
    /// A character's skill score, from its Engineering and Dexterity with their modifiers.
    /// </summary>
    public static double SkillOf(CharacterCold cold) =>
        cold.Stats is { } stats ? Skill(stats[StatsEnumerated.Engineering], stats[StatsEnumerated.Dexterity]) : 0;
}
