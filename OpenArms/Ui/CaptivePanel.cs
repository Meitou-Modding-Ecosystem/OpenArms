using System.Globalization;
using Meitou.Game.Ui;
using OpenArms.Slavery;

namespace OpenArms.Ui;

/// <summary>
/// A captive's volatility and resistance on its character panel, under State and Goal (docs/open-arms.md "Volatility and resistance"): clicking a
/// cage or pole shows its prisoner there, so the numbers are in sight without an overseer desk.
/// </summary>
/// <param name="system">The captives' system of the running world.</param>
public sealed class CaptivePanel(Func<CaptiveSystem?> system) : IUiExtension
{
    #region Registration

    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".captive";

    public string Id => ExtensionId;

    public void Register(UiRegistration registration) => registration.AddCharacterPanelLines(Lines);

    #endregion

    #region Lines

    /// <summary>
    /// The lines' labels, short so they fit the panel's label column (the tooltips name them in full): VOL volatility, RST resistance, and both on
    /// one row for a slave.
    /// </summary>
    public const string VolatilityLabel = "VOL", ResistanceLabel = "RST", BothLabel = "RST/VOL";

    /// <summary>
    /// The volatility line's tooltip.
    /// </summary>
    public const string VolatilityTip = "Volatility: how close this slave is to running or fighting back. Above 25 it may rebel any day.";

    /// <summary>
    /// The resistance line's tooltip.
    /// </summary>
    public const string ResistanceTip = "Resistance: how far this captive is from joining you. Talk, food and time wear it down.";

    /// <summary>
    /// The lines of the character the panel shows: none unless the ledger keeps it.
    /// </summary>
    IEnumerable<UiCharacterLine> Lines(UiCharacterContext context) =>
        system()?.Readings.TryGetValue(context.Id, out var reading) == true ? Lines(reading) : [];

    /// <summary>
    /// A captive's line: resistance over a bar for a prisoner, both numbers on one row for a slave, resistance first (the panel has room for one
    /// row under the stats; a second is left out), nothing for one with neither.
    /// </summary>
    public static IEnumerable<UiCharacterLine> Lines(CaptiveReading reading)
    {
        switch (reading)
        {
            case { Volatility: { } volatility, Resistance: { } resistance }:
                yield return Both(volatility, resistance);
                break;
            case { Volatility: { } volatility }:
                yield return Line(VolatilityLabel, volatility, VolatilityTip);
                break;
            case { Resistance: { } resistance }:
                yield return Line(ResistanceLabel, resistance, ResistanceTip);
                break;
        }
    }

    /// <summary>
    /// A slave's row: resistance then volatility, with no bar.
    /// </summary>
    static UiCharacterLine Both(double volatility, double resistance) =>
        new(BothLabel, Whole(resistance) + " / " + Whole(volatility), null, ResistanceTip + " " + VolatilityTip);

    /// <summary>
    /// A number as a whole.
    /// </summary>
    static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    /// <summary>
    /// A line for a number from 0 to 100, over a bar.
    /// </summary>
    static UiCharacterLine Line(string label, double value, string tip) =>
        new(label, Whole(value) + " / 100", (float)Math.Clamp(value / 100, 0, 1), tip);

    #endregion
}
