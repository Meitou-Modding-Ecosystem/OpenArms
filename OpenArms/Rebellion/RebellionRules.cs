using OpenArms.Slavery;

namespace OpenArms.Rebellion;

/// <summary>
/// How a rebel rises (docs/open-arms.md "Rebellion").
/// </summary>
public enum Way : byte
{
    /// <summary>
    /// Works at the lock of its shackles, then of its cage, then slips away.
    /// </summary>
    PickLocks,

    /// <summary>
    /// Walks quietly out of the camp.
    /// </summary>
    SneakOut,

    /// <summary>
    /// Goes for a weapon, then for the nearest of the player's people.
    /// </summary>
    Arm,

    /// <summary>
    /// Attacks the nearest of the player's people.
    /// </summary>
    AttackPlayer,

    /// <summary>
    /// Attacks another slave.
    /// </summary>
    AttackSlave,

    /// <summary>
    /// Its old faction's people nearby come to break it out while it slips away.
    /// </summary>
    Rescue,
}

/// <summary>
/// The rules of a slave rebellion (docs/open-arms.md "Rebellion"): the evening roll, the hour, who joins and how each rebel rises. Pure, so tests
/// and saves give the same answers.
/// </summary>
public static class RebellionRules
{
    /// <summary>
    /// The game hour each evening a slave's rebellion is rolled; a hit is whispered then and rises the next day.
    /// </summary>
    public const int PlotHour = 20;

    /// <summary>
    /// How near another slave must be to the rebels to be asked to join: 500 m.
    /// </summary>
    public const float JoinReach = 5000;

    /// <summary>
    /// The chance, in percent, that a slave near a rebel, or one it met that day, joins.
    /// </summary>
    public const int JoinChance = 50;

    /// <summary>
    /// Salts of the rolls.
    /// </summary>
    const ulong PlotSalt = 0x506C6F74, HourSalt = 0x486F7572, JoinSalt = 0x4A6F696E, WaySalt = 0x57617973;

    /// <summary>
    /// The weights of the ways in percent, in <see cref="Way"/> order: attacking a slave and a rescue are rare.
    /// </summary>
    static readonly int[] Weights = [25, 20, 20, 25, 5, 5];

    /// <summary>
    /// Whether a slave of <paramref name="volatility"/> plots a rebellion on game day <paramref name="day"/>.
    /// </summary>
    public static bool Plots(ulong slave, long day, double volatility) => CaptiveRules.Roll(slave, day, PlotSalt) < CaptiveRules.RebellionChance(volatility);

    /// <summary>
    /// The game hour a plot made on day <paramref name="day"/> rises: a random hour of the next day.
    /// </summary>
    public static double RiseAt(ulong slave, long day) => (day + 1) * 24.0 + CaptiveRules.Roll(slave, day, HourSalt) % 24;

    /// <summary>
    /// Whether a slave asked to join the rebellion that rose at <paramref name="rising"/> does.
    /// </summary>
    public static bool Joins(ulong slave, long rising) => CaptiveRules.Roll(slave, rising, JoinSalt) < JoinChance;

    /// <summary>
    /// How a rebel rises: one in a cage can only work its locks (its old faction may come for it too); anyone else by the weights.
    /// </summary>
    public static Way WayOf(ulong slave, long rising, bool caged)
    {
        int roll = CaptiveRules.Roll(slave, rising, WaySalt);
        if (caged) return roll < Weights[(int)Way.Rescue] ? Way.Rescue : Way.PickLocks;

        for (int i = 0; i < Weights.Length; i++)
        {
            if (roll < Weights[i]) return (Way)i;

            roll -= Weights[i];
        }

        return Way.SneakOut;
    }

    /// <summary>
    /// The lowest and highest chance, in percent, of one try at a lock: a weak picker still gets out of a lock far above its skill now and then.
    /// </summary>
    public const double MinPick = 1, MaxPick = 95;

    /// <summary>
    /// The chance, in percent, that one try at a lock opens it: half and half against a lock of the picker's skill, from <see cref="MinPick"/> to
    /// <see cref="MaxPick"/>.
    /// </summary>
    public static double PickChance(double lockpicking, int lockLevel) => Math.Clamp(50 + lockpicking - lockLevel, MinPick, MaxPick);

    /// <summary>
    /// Whether one try at a lock opens it.
    /// </summary>
    public static bool Picks(ulong slave, long attempt, double lockpicking, int lockLevel) =>
        CaptiveRules.Roll(slave, attempt, WaySalt ^ 0x5069636B) < PickChance(lockpicking, lockLevel);

    /// <summary>
    /// Whether a rebel rising this way keeps running when the rebellion succeeds (else it stops fighting and flees).
    /// </summary>
    public static bool Fleeing(Way way) => way is Way.PickLocks or Way.SneakOut or Way.Rescue;
}
