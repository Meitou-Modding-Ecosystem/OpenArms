using System.Globalization;
using System.Reflection;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using OpenArms.Network;
using OpenArms.Slavery;

namespace OpenArms.Ui;

/// <summary>
/// A captive's volatility and resistance on its character panel (docs/open-arms.md "Volatility and resistance"): resistance under State and Goal,
/// a slave's volatility beside its "Slave" status where the game can show it there. Clicking a cage or pole shows its prisoner there, so the
/// numbers are in sight without an overseer desk.
/// </summary>
/// <param name="view">The view on screen.</param>
/// <param name="explained">Whether the status's tooltip explains volatility (<see cref="VolatilityTooltip"/>).</param>
public sealed class CaptivePanel(Func<OpenArmsView> view, bool explained = false) : IUiExtension
{
    #region Registration

    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".captive";

    public string Id => ExtensionId;

    public void Register(UiRegistration registration)
    {
        bool statusShown = AddStatus(registration, Status);
        registration.AddCharacterPanelLines(context => Lines(context, statusShown));
    }

    /// <summary>
    /// The status value hook (<c>UiRegistration.AddCharacterStatusValue</c>), newer than the engine this mod builds against.
    /// </summary>
    const string StatusHook = "AddCharacterStatusValue";

    /// <summary>
    /// Registers <paramref name="status"/> beside the panel's status where the running game has the hook (found by reflection); false without it.
    /// </summary>
    public static bool AddStatus(UiRegistration registration, Func<UiCharacterContext, string?> status)
    {
        var hook = typeof(UiRegistration).GetMethod(StatusHook, BindingFlags.Public | BindingFlags.Instance, [typeof(Func<UiCharacterContext, string?>)]);
        if (hook is null) return false;

        hook.Invoke(registration, [status]);
        return true;
    }

    #endregion

    #region Lines

    /// <summary>
    /// The lines' labels, short so they fit the panel's label column (the tooltips name them in full): VOL volatility, RST resistance, and both on
    /// one row for a slave.
    /// </summary>
    public static readonly string VolatilityLabel = ModText.Mark("VOL"), ResistanceLabel = ModText.Mark("RST"), BothLabel = ModText.Mark("RST/VOL");

    /// <summary>
    /// The volatility line's tooltip.
    /// </summary>
    public static readonly string VolatilityTip =
        ModText.Mark("Volatility: how close this slave is to running or fighting back. Work, good health, meeting other slaves and combat skill raise it."
            + " Talking, an overseer nearby, hunger, wounds and being knocked out lower it. Above 25 it may rebel any day.");

    /// <summary>
    /// The resistance line's tooltip.
    /// </summary>
    public static readonly string ResistanceTip =
        ModText.Mark("Resistance: how far this captive is from joining you. Talk, food and time wear it down.");

    /// <summary>
    /// The lines of the character the panel shows: none unless the ledger keeps it.
    /// </summary>
    IEnumerable<UiCharacterLine> Lines(UiCharacterContext context, bool statusShown) =>
        Reading(context) is { } reading ? Lines(reading, statusShown, explained) : [];

    /// <summary>
    /// The value beside the status of the character the panel shows: none unless the ledger keeps it.
    /// </summary>
    string? Status(UiCharacterContext context) => Reading(context) is { } reading ? Status(reading) : null;

    /// <summary>
    /// The ledger's reading of the character the panel shows, or null.
    /// </summary>
    CaptiveReading? Reading(UiCharacterContext context) =>
        view().Readings.TryGetValue(context.Id, out var reading) ? reading : null;

    /// <summary>
    /// A slave's volatility beside its status ("VOL 35"); null for one without.
    /// </summary>
    public static string? Status(CaptiveReading reading) =>
        reading.Volatility is { } volatility ? VolatilityLabel + " " + Whole(volatility) : null;

    /// <summary>
    /// A captive's line: resistance over a bar. Where the status shows volatility (<paramref name="statusShown"/>) that is all; otherwise a slave
    /// gets both numbers on one row, resistance first (the panel has room for one row under the stats; a second is left out). A slave's
    /// row explains volatility too unless the status's tooltip does (<paramref name="explained"/>). Nothing for one with neither.
    /// </summary>
    public static IEnumerable<UiCharacterLine> Lines(CaptiveReading reading, bool statusShown = false, bool explained = false)
    {
        switch (reading)
        {
            case { Resistance: { } resistance } when statusShown:
                yield return Line(ResistanceLabel, resistance, reading.Volatility is null || explained ? ResistanceTips(reading) : BothTips(reading));
                break;
            case { Volatility: { } volatility, Resistance: { } resistance }:
                yield return Both(volatility, resistance, reading);
                break;
            case { Volatility: { } volatility }:
                yield return Line(VolatilityLabel, volatility, VolatilityTip);
                break;
            case { Resistance: { } resistance }:
                yield return Line(ResistanceLabel, resistance, ResistanceTips(reading));
                break;
        }
    }

    /// <summary>
    /// A slave's row: resistance then volatility, with no bar.
    /// </summary>
    static UiCharacterLine Both(double volatility, double resistance, CaptiveReading reading) =>
        new(BothLabel, Whole(resistance) + " / " + Whole(volatility), null, BothTips(reading));

    /// <summary>
    /// Both numbers' tooltips, resistance first.
    /// </summary>
    static string BothTips(CaptiveReading reading) => ResistanceTips(reading) + " " + ModText.Get(VolatilityTip);

    /// <summary>
    /// Resistance's tooltip, with the captive's strength refusal chance when the check is on (docs/open-arms.md "Strength").
    /// </summary>
    public static string ResistanceTips(CaptiveReading reading)
    {
        string tips = ModText.Get(ResistanceTip);
        if (reading.Refusal is { } refusal) tips += " " + ModText.Format(StrengthTip, Whole(refusal));
        if (reading.Warden is { } warden) tips += " " + WardenTips(warden);
        return tips;
    }

    /// <summary>
    /// The warden part of resistance's tooltip (docs/open-arms.md "Warden experience"): the floor and tier, then the way to the next tier.
    /// </summary>
    public static string WardenTips(Warden.WardenReading warden)
    {
        string floor = ModText.Format(WardenFloorTip, Whole(warden.Floor), warden.Tier.ToString(CultureInfo.InvariantCulture), warden.Faction);
        if (warden.Reckoning) return floor + " " + ModText.Format(WardenReckoningTip, warden.Faction);
        if (warden.Next is not { } next) return floor;

        return floor + " " + ModText.Format(WardenNextTip, Whole(warden.Experience), Whole(next));
    }

    /// <summary>
    /// The warden floor; {1} is the floor, {2} the tier, {3} the captive's faction.
    /// </summary>
    public static readonly string WardenFloorTip = ModText.Mark("Its resistance can't fall below {1}: you are warden tier {2} with {3}.");

    /// <summary>
    /// The way to the next tier; {1} is the warden experience, {2} the next tier's.
    /// </summary>
    public static readonly string WardenNextTip = ModText.Mark("Warden experience {1} of {2}, earned by selling their people or turning them in.");

    /// <summary>
    /// A reckoning under way; {1} is the captive's faction.
    /// </summary>
    public static readonly string WardenReckoningTip = ModText.Mark("{1} are coming for their people. Hold your outpost to reach the next tier.");

    /// <summary>
    /// The strength refusal's part of resistance's tooltip; {1} is the chance in percent.
    /// </summary>
    public static readonly string StrengthTip = ModText.Mark("Measured against your fighters, it refuses {1}% of your offers for strength alone.");

    /// <summary>
    /// A number as a whole.
    /// </summary>
    internal static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    /// <summary>
    /// A line for a number from 0 to 100, over a bar.
    /// </summary>
    static UiCharacterLine Line(string label, double value, string tip) =>
        new(label, Whole(value) + " / 100", (float)Math.Clamp(value / 100, 0, 1), tip);

    #endregion
}
