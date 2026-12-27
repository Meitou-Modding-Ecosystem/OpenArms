namespace OpenArms.Slavery;

/// <summary>
/// A captive's numbers as its character panel shows them (docs/open-arms.md "Volatility and resistance"), each where it has it.
/// </summary>
/// <param name="Volatility">Its volatility (0 to 100), null when it has none (only the player's slaves have it).</param>
/// <param name="Resistance">Its resistance (0 to 100), null when it has none.</param>
/// <param name="Refusal">The chance, in percent, that it refuses its holder's offer for strength (docs/open-arms.md "Strength"), null while the
/// check is off or it has no resistance.</param>
/// <param name="Warden">Its resistance floor and its holder's warden standing with its faction (docs/open-arms.md "Warden experience"), null while
/// warden experience is off or it has no resistance.</param>
public sealed record CaptiveReading(double? Volatility, double? Resistance, double? Refusal = null, Warden.WardenReading? Warden = null)
{
    /// <summary>
    /// The reading of a ledger record, with its strength refusal chance and warden reading when known.
    /// </summary>
    public static CaptiveReading Of(CaptiveRecord record, double? refusal = null, Warden.WardenReading? warden = null) =>
        new(record.HasVolatility ? record.Volatility : null, record.HasResistance ? record.Resistance : null, record.HasResistance ? refusal : null,
            record.HasResistance ? warden : null);
}
