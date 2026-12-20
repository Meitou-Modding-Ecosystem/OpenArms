using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;

namespace OpenArms.Slavery;

/// <summary>
/// What a captive learns from being caught at a lock (docs/open-arms.md "Rebellion"): a full level of stealth, an NPC's and a player's alike.
/// </summary>
public static class PickingLesson
{
    /// <summary>
    /// The levels of stealth one catch teaches.
    /// </summary>
    public const float Levels = 1;

    /// <summary>
    /// The level the lesson stops at.
    /// </summary>
    public const float Top = 100;

    /// <summary>
    /// A stealth level after one lesson: a level more, up to <see cref="Top"/>; one already past it stays.
    /// </summary>
    public static float Raised(float stealth) => Math.Max(stealth, Math.Min(Top, stealth + Levels));

    /// <summary>
    /// The caught captive learns its lesson.
    /// </summary>
    public static void Learn(CharacterCold captive)
    {
        if (captive.Stats is not { } stats) return;

        stats[StatsEnumerated.Stealth] = Raised(stats.Stored(StatsEnumerated.Stealth));
    }
}
