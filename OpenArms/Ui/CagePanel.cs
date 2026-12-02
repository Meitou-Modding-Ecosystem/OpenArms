using Meitou.Game.Ui;
using Meitou.Simulation.Bodies;
using OpenArms.Slavery;

namespace OpenArms.Ui;

/// <summary>
/// The bars of a cage or pole holding a captive of the ledger (docs/open-arms.md "Volatility and resistance"): its volatility, resistance and hunger
/// under the panel's Condition bar.
/// </summary>
/// <param name="system">The captives' system of the running world.</param>
public sealed class CagePanel(Func<CaptiveSystem?> system) : IUiExtension
{
    #region Registration

    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".cage";

    public string Id => ExtensionId;

    public void Register(UiRegistration registration) => registration.AddBuildingRows(Rows);

    #endregion

    #region Bars

    /// <summary>
    /// The most captives one panel shows: three bars each, within the panel's six.
    /// </summary>
    public const int MaxCaptives = 2;

    /// <summary>
    /// The bars of the selected building: none unless a captive is in it.
    /// </summary>
    IEnumerable<UiBuildingRow> Rows(UiBuildingContext context)
    {
        if (system()?.Cages is not { Count: > 0 } cages) return [];

        var building = context.Building;
        if (cages.TryGetValue(building.Instance, out var held)) return Rows(held);

        return building.SiteId is { } site && cages.TryGetValue(site, out held) ? Rows(held) : [];
    }

    /// <summary>
    /// The bars of the captives in one cage, each name before its bars when there are more than one.
    /// </summary>
    public static IEnumerable<UiBuildingRow> Rows(IReadOnlyList<CageReading> held)
    {
        bool named = held.Count > 1;
        return held.Take(MaxCaptives).SelectMany(r => Rows(r, named ? r.Name + ": " : ""));
    }

    /// <summary>
    /// One captive's bars: volatility and resistance where it has them, then hunger.
    /// </summary>
    static IEnumerable<UiBuildingRow> Rows(CageReading reading, string prefix)
    {
        if (reading.Volatility is { } volatility) yield return Number(prefix + "Volatility", volatility);
        if (reading.Resistance is { } resistance) yield return Number(prefix + "Resistance", resistance);

        yield return new UiBuildingRow(prefix + "Hunger", Math.Clamp(reading.Hunger / MedicalState.MaxHunger, 0, 1), reading.Fed.ToString(),
            $"Hunger {reading.Hunger * 100:0} of {MedicalState.MaxHunger * 100:0}");
    }

    /// <summary>
    /// A bar for a number from 0 to 100.
    /// </summary>
    static UiBuildingRow Number(string name, double value) =>
        new(name, (float)Math.Clamp(value / 100, 0, 1), $"{value:0} / 100");

    #endregion
}
