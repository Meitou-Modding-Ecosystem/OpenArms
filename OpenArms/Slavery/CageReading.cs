using Meitou.Simulation.Bodies;

namespace OpenArms.Slavery;

/// <summary>
/// A captive in a cage or on a pole as its cage's panel shows it (docs/open-arms.md "Volatility and resistance"): its name, its numbers where it has
/// them, and its hunger.
/// </summary>
/// <param name="Name">The captive's name.</param>
/// <param name="Volatility">Its volatility (0 to 100), null when it has none (only the player's slaves have it).</param>
/// <param name="Resistance">Its resistance (0 to 100), null when it has none.</param>
/// <param name="Hunger">Its hunger, 0 (starved) to <see cref="MedicalState.MaxHunger"/> (full).</param>
public sealed record CageReading(string Name, double? Volatility, double? Resistance, float Hunger)
{
    /// <summary>
    /// The reading of a ledger record.
    /// </summary>
    public static CageReading Of(string name, CaptiveRecord record, float hunger) =>
        new(name, record.HasVolatility ? record.Volatility : null, record.HasResistance ? record.Resistance : null, hunger);

    /// <summary>
    /// How fed it is: fed, malnourished (hunger below 2) or starving (below 1).
    /// </summary>
    public Fed Fed => CaptiveSystem.FedOf(Hunger);
}
