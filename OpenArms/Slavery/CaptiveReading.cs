namespace OpenArms.Slavery;

/// <summary>
/// A captive's numbers as its character panel shows them (docs/open-arms.md "Volatility and resistance"), each where it has it.
/// </summary>
/// <param name="Volatility">Its volatility (0 to 100), null when it has none (only the player's slaves have it).</param>
/// <param name="Resistance">Its resistance (0 to 100), null when it has none.</param>
public sealed record CaptiveReading(double? Volatility, double? Resistance)
{
    /// <summary>
    /// The reading of a ledger record.
    /// </summary>
    public static CaptiveReading Of(CaptiveRecord record) =>
        new(record.HasVolatility ? record.Volatility : null, record.HasResistance ? record.Resistance : null);
}
