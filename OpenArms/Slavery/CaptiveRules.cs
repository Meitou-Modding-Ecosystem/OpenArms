namespace OpenArms.Slavery;

/// <summary>
/// The numbers of the captive rules (docs/open-arms.md "Volatility and resistance"). Volatility is how close a slave is to escaping or fighting
/// back; resistance is how far a captive still is from accepting recruitment. Both run from 0 to 100.
/// </summary>
public static class CaptiveRules
{
    #region Starting points

    /// <summary>
    /// Where a new captive's volatility and resistance start.
    /// </summary>
    public const double StartVolatility = 10, StartResistance = 100;

    /// <summary>
    /// The lowest and highest either number can be.
    /// </summary>
    public const double Floor = 0, Ceiling = 100;

    /// <summary>
    /// Game hours in a day, and between the six-hourly checks.
    /// </summary>
    public const double DayHours = 24, CheckHours = 6;

    #endregion

    #region Volatility

    /// <summary>
    /// Each day: the captive's best combat stat divided by this (a fighter of 50 gains 5).
    /// </summary>
    public const double CombatStatPerPoint = 10;

    /// <summary>
    /// Meeting another slave it hasn't met that day, once per pair and day.
    /// </summary>
    public const double MeetingSlave = 3;

    /// <summary>
    /// Each game hour of slave work.
    /// </summary>
    public const double WorkHourVolatility = 1;

    /// <summary>
    /// Each six-hourly check: at 80% health or more, malnourished, starving, knocked out or unable to walk.
    /// </summary>
    public const double Healthy = 2, Malnourished = -2, Starving = -4, Down = -8;

    /// <summary>
    /// The health share that counts as healthy.
    /// </summary>
    public const double HealthyShare = 0.8;

    /// <summary>
    /// The six-hourly check's change while an overseer is near.
    /// </summary>
    public const double Overseen = -3;

    /// <summary>
    /// How near an overseer must be to count: 30 m.
    /// </summary>
    public const float OverseerReach = 300;

    /// <summary>
    /// The whole days of change each record keeps for the overseer desk.
    /// </summary>
    public const int HistoryDays = 3;

    /// <summary>
    /// A talk (at most once each <see cref="CheckHours"/>).
    /// </summary>
    public const double TalkVolatility = -10;

    /// <summary>
    /// Damage taken per point of volatility lost.
    /// </summary>
    public const double DamagePerVolatility = 50;

    /// <summary>
    /// Above this, the daily chance of a rebellion is volatility minus this, in percent.
    /// </summary>
    public const double RebellionThreshold = 25;

    /// <summary>
    /// A slave above the rebellion threshold is restless: once a game day it practises on a lock, learning lockpicking as from one easy lock picked.
    /// </summary>
    public static bool Restless(CaptiveRecord record) => record.HasVolatility && record.Volatility > RebellionThreshold;

    #endregion

    #region Resistance

    /// <summary>
    /// Lost each game day, a little each hour.
    /// </summary>
    public const double ResistancePerDay = -5;

    /// <summary>
    /// The first talk of a game day.
    /// </summary>
    public const double TalkResistance = -10;

    /// <summary>
    /// Nutrition eaten per point of resistance lost.
    /// </summary>
    public const double NutritionPerResistance = 20;

    /// <summary>
    /// Game hours of slave work per point of resistance lost.
    /// </summary>
    public const double WorkHoursPerResistance = 2;

    /// <summary>
    /// Being knocked out.
    /// </summary>
    public const double KnockoutResistance = -5;

    /// <summary>
    /// Damage taken per point of resistance lost.
    /// </summary>
    public const double DamagePerResistance = 100;

    #endregion

    #region Answers

    /// <summary>
    /// The chance, in percent, that a captive of this resistance accepts the offer: 100 minus its resistance, less its best combat stat times
    /// <paramref name="combatScale"/> percent (the setting "Recruit difficulty from combat skill", 0 by default: no change).
    /// </summary>
    public static double AcceptChance(double resistance, double combatStat = 0, int combatScale = 0) =>
        Math.Clamp(Ceiling - resistance - CombatPenalty(combatStat, combatScale), Floor, Ceiling);

    /// <summary>
    /// The points a captive's best combat stat takes off its chance of accepting the offer, at <paramref name="combatScale"/> percent.
    /// </summary>
    public static double CombatPenalty(double combatStat, int combatScale) => Math.Max(0, combatStat) * Math.Max(0, combatScale) / 100.0;

    /// <summary>
    /// The daily chance, in percent, that a slave of this volatility rebels: nothing up to the threshold, then rising one point per point.
    /// </summary>
    public static double RebellionChance(double volatility) => Math.Max(0, volatility - RebellionThreshold);

    /// <summary>
    /// A roll from 0 to 99 for one captive and one window of game hours, the same every time it is asked: a dialogue condition is asked more
    /// than once, and saves load the same answers.
    /// </summary>
    public static int Roll(ulong captive, long window, ulong salt)
    {
        ulong x = captive * 0x9E3779B97F4A7C15UL ^ (ulong)window * 0xC2B2AE3D27D4EB4FUL ^ salt;
        x ^= x >> 30;
        x *= 0xBF58476D1CE4E5B9UL;
        x ^= x >> 27;
        x *= 0x94D049BB133111EBUL;
        x ^= x >> 31;
        return (int)(x % 100);
    }

    #endregion
}
