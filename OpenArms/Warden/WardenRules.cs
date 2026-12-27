namespace OpenArms.Warden;

/// <summary>
/// The warden settings (docs/open-arms.md "Warden experience").
/// </summary>
/// <param name="StartFloor">The resistance floor at tier 0; 0 turns warden experience off.</param>
/// <param name="FirstTier">The experience, in strength points, that reaches tier 1; each later tier needs twice the last step.</param>
/// <param name="LossPercent">The share of a faction's experience a lost reckoning costs, in percent.</param>
public readonly record struct WardenSettings(int StartFloor, int FirstTier, int LossPercent)
{
    /// <summary>
    /// Warden experience switched off.
    /// </summary>
    public static readonly WardenSettings Off = new(0, 1000, 25);

    /// <summary>
    /// Whether warden experience is on.
    /// </summary>
    public bool On => StartFloor > 0;
}

/// <summary>
/// The warden rules: tiers, floors, thresholds and the credit a prisoner gives (docs/open-arms.md "Warden experience").
/// </summary>
public static class WardenRules
{
    /// <summary>
    /// The highest tier; its floor is 0.
    /// </summary>
    public const int TopTier = 4;

    /// <summary>
    /// Game hours a lost reckoning waits before the next may start.
    /// </summary>
    public const double LossRestHours = 48;

    /// <summary>
    /// Game hours a requested raid may take to end before it is asked for again (the game's own gates can drop a request).
    /// </summary>
    public const double RaidWaitHours = 5 * 24;

    /// <summary>
    /// The lowest resistance a captive of a faction falls to while its holder is at <paramref name="tier"/> with that faction: the start floor
    /// at tier 0, falling in even steps to 0 at <see cref="TopTier"/>.
    /// </summary>
    public static double Floor(WardenSettings settings, int tier) =>
        settings.On ? settings.StartFloor * (double)(TopTier - Math.Clamp(tier, 0, TopTier)) / TopTier : 0;

    /// <summary>
    /// The experience that reaches the tier after <paramref name="tier"/>: the first tier's, then 3, 7 and 15 times it; null at the top.
    /// </summary>
    public static double? Next(WardenSettings settings, int tier) =>
        tier >= TopTier ? null : settings.FirstTier * (Math.Pow(2, tier + 1) - 1);

    /// <summary>
    /// The experience a prisoner of <paramref name="points"/> gives a faction whose typical fighter is worth <paramref name="typical"/>: its
    /// points, scaled down by how much weaker it is than that fighter, so selling weak prisoners in bulk opens little (all of it with no fighters).
    /// </summary>
    public static double Credit(double points, double typical) =>
        points <= 0 ? 0 : typical <= 0 ? points : points * Math.Min(1, points / typical);

    /// <summary>
    /// Whether a raid that ended so counts as held: the raiders were beaten, retreated, or never assaulted.
    /// </summary>
    public static bool Held(Meitou.Simulation.Population.RaidOutcome outcome) => outcome is
        Meitou.Simulation.Population.RaidOutcome.Defeated or Meitou.Simulation.Population.RaidOutcome.Retreated
        or Meitou.Simulation.Population.RaidOutcome.NoAssault;
}
