using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace OpenArms.Strength;

/// <summary>
/// A played faction's strength in points (docs/open-arms.md "Strength").
/// </summary>
/// <param name="Champion">Its strongest fighter alone.</param>
/// <param name="BestFive">Its five strongest fighters as one squad.</param>
/// <param name="BestFiveTypical">The typical fighter of those five (their power mean): what a captive measures itself against.</param>
/// <param name="Faction">Every fighter as one squad.</param>
/// <param name="Fighters">How many fighters count.</param>
public sealed record FactionNumbers(double Champion, double BestFive, double BestFiveTypical, double Faction, int Fighters)
{
    /// <summary>
    /// A faction with no one to fight.
    /// </summary>
    public static readonly FactionNumbers None = new(0, 0, 0, 0, 0);

    /// <summary>
    /// The numbers for fighters of these points.
    /// </summary>
    public static FactionNumbers Of(IEnumerable<double> values)
    {
        var sorted = values.Where(v => v > 0).OrderDescending().ToList();
        if (sorted.Count == 0) return None;

        var five = sorted.Take(5).ToList();
        return new(sorted[0], PointFormula.Squad(five), PointFormula.Typical(five), PointFormula.Squad(sorted), sorted.Count);
    }
}

/// <summary>
/// Each played faction's <see cref="FactionNumbers"/>, measured only when asked (an offer, an open window) and kept for one game hour, so nothing
/// runs on a timer.
/// </summary>
public sealed class FactionStrength
{
    /// <summary>
    /// Game hours a measure is kept.
    /// </summary>
    public const double FreshHours = 1;

    /// <summary>
    /// The world the kept measures are of.
    /// </summary>
    World? _world;

    /// <summary>
    /// The kept measures by faction, with the game hour each was taken.
    /// </summary>
    readonly Dictionary<int, (FactionNumbers Numbers, double Hours)> _kept = [];

    /// <summary>
    /// A faction's numbers now: the kept ones while fresh, else measured again.
    /// </summary>
    public FactionNumbers Of(World world, int faction)
    {
        if (!ReferenceEquals(world, _world))
        {
            _world = world;
            _kept.Clear();
        }

        double now = world.GameHours;
        if (_kept.TryGetValue(faction, out var kept) && now >= kept.Hours && now - kept.Hours < FreshHours) return kept.Numbers;

        var numbers = Measure(world, faction);
        _kept[faction] = (numbers, now);
        return numbers;
    }

    /// <summary>
    /// A faction's numbers from everyone of it who counts (<see cref="Counts"/>).
    /// </summary>
    public static FactionNumbers Measure(World world, int faction)
    {
        if (faction < 0) return FactionNumbers.None;

        var table = world.Characters;
        var values = new List<double>();
        for (int s = 0; s < table.HighWater; s++)
            if (table.Next[s].Alive && table.Cold(s) is { } c && Counts(c, faction)) values.Add(CharacterScore.Value(c));

        return FactionNumbers.Of(values);
    }

    /// <summary>
    /// Whether a character counts toward its faction's strength: a living person of the faction, free, and able to get up (asleep counts;
    /// knocked out or crawling doesn't). Animals, slaves and prisoners don't.
    /// </summary>
    public static bool Counts(CharacterCold c, int faction) =>
        c.Faction == faction
        && c.Medical is { Dead: false, Unconscious: false, Crawling: false }
        && c.Animal is null && !CharacterFacts.Animal(c)
        && c.SlaveState == 0 && !c.IsImprisoned;
}

/// <summary>
/// Which of a faction's numbers a captive measures itself against.
/// </summary>
public enum Measure
{
    BestFive,
    Champion,
    Faction,
}

/// <summary>
/// The strength settings ("Strong captives refuse", "Captives compare themselves with").
/// </summary>
/// <param name="Scale">The refusal scale in percent; 0 is off.</param>
/// <param name="Against">Which number a captive measures itself against.</param>
public readonly record struct StrengthSettings(int Scale, Measure Against)
{
    /// <summary>
    /// The check switched off.
    /// </summary>
    public static readonly StrengthSettings Off = new(0, Measure.BestFive);

    /// <summary>
    /// The points a captive measures itself against in <paramref name="numbers"/>.
    /// </summary>
    public double Reference(FactionNumbers numbers) => Against switch
    {
        Measure.Champion => numbers.Champion,
        Measure.Faction => numbers.Faction,
        _ => numbers.BestFiveTypical,
    };

    /// <summary>
    /// The chance, in percent, that a captive worth <paramref name="captive"/> points refuses a faction with <paramref name="numbers"/>: its odds
    /// of beating the reference, times the scale, at most 100.
    /// </summary>
    public double RefusalChance(double captive, FactionNumbers numbers) =>
        Scale <= 0 ? 0 : Math.Min(100, Scale * PointFormula.Odds(captive, Reference(numbers)));
}

/// <summary>
/// What the desks' views measure strength with: each faction's measures and the strength settings.
/// </summary>
public sealed record StrengthLook(FactionStrength Factions, StrengthSettings Settings);
