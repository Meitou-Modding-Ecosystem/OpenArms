using System.Reflection;
using GutenStructure.Localisation;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using OpenArms.Slavery;

namespace OpenArms.Ui;

/// <summary>
/// How volatility works, under the game's own text in the tooltip of the character panel's "Slave" status, where the value stands ("VOL 35";
/// docs/open-arms.md "Volatility and resistance"). The engine shows no tooltip for a value a mod puts beside a game status, so a Harmony postfix
/// adds the rows to the status's own.
/// </summary>
public static class VolatilityTooltip
{
    #region Patch

    /// <summary>
    /// The engine's tooltip rows of the character panel's status (<c>TooltipRuntime.BountyPanelRows(CharacterSnapshot)</c>, internal), which the
    /// classic HUD and the Meitou one both show.
    /// </summary>
    public const string TooltipType = "Meitou.Game.Ui.TooltipRuntime", StatusRows = "BountyPanelRows";

    /// <summary>
    /// The ledger's reading of a character, or null.
    /// </summary>
    static Func<CharacterId, CaptiveReading?> s_reading = _ => null;

    /// <summary>
    /// Patches the status's tooltip; false, and logged, where the running game has none of that shape.
    /// </summary>
    public static bool Register(ModContext context, Func<CharacterId, CaptiveReading?> reading)
    {
        Read(reading);
        if (Target() is not { } target)
        {
            context.Log("status tooltip target missing in this game: volatility is explained on the resistance line instead");
            return false;
        }

        context.Harmony.Patch(target, postfix: new HarmonyMethod(typeof(VolatilityTooltip), nameof(RowsPostfix)));
        return true;
    }

    /// <summary>
    /// Sets where the patch reads a character's numbers from.
    /// </summary>
    internal static void Read(Func<CharacterId, CaptiveReading?> reading) => s_reading = reading;

    /// <summary>
    /// The method to patch; null when the running game has none of that shape.
    /// </summary>
    public static MethodInfo? Target() =>
        typeof(ModContext).Assembly.GetType(TooltipType) is { } type
        && AccessTools.Method(type, StatusRows, [typeof(CharacterSnapshot)]) is { } method
        && method.ReturnType == typeof(List<(string, string)>)
            ? method
            : null;

    // Harmony binds a postfix's parameters by these names: __0 for the original's first, __result for its answer.
#pragma warning disable IDE1006

    /// <summary>
    /// The postfix: a slave with a volatility gets the rows under the game's.
    /// </summary>
    static void RowsPostfix(CharacterSnapshot __0, List<(string, string)>? __result)
    {
        if (__result is not null && s_reading(__0.Id)?.Volatility is { } volatility) __result.AddRange(Rows(volatility));
    }

#pragma warning restore IDE1006

    #endregion

    #region Rows

    /// <summary>
    /// The colour tags the engine's own status rows use: heading, text, a rise (bad) and a fall (good). Each HUD shows them in its own colours.
    /// </summary>
    const string Title = "#492620", Main = "#afa68b", Bad = "#59231a", Good = "#a8b774";

    /// <summary>
    /// The tooltip's rows for a slave of this <paramref name="volatility"/>: what it is, what raises it, what lowers it, and what it leads to.
    /// </summary>
    public static IReadOnlyList<(string Key, string Value)> Rows(double volatility) =>
    [
        (Title + ModText.Get("Volatility"), Main + Number(volatility) + " / " + Number(CaptiveRules.Ceiling)),
        (Main + ModText.Get("How close this slave is to running or fighting back."), ""),
        Row(ModText.Get("Each hour of work"), Bad + Signed(CaptiveRules.WorkHourVolatility)),
        Row(ModText.Get("Each other slave it meets in a day"), Bad + Signed(CaptiveRules.MeetingSlave)),
        Row(ModText.Get("Each day, by its best combat skill"), Bad + "+0-" + Number(100 / CaptiveRules.CombatStatPerPoint)),
        Row(ModText.Get("In good health, every 6 hours"), Bad + Signed(CaptiveRules.Healthy)),
        Row(ModText.Get("Talking with it, once every 6 hours"), Good + Signed(CaptiveRules.TalkVolatility)),
        Row(ModText.Get("Knocked out or crawling, every 6 hours"), Good + Signed(CaptiveRules.Down)),
        Row(ModText.Get("Overseer on its rounds nearby, every 6 hours"), Good + Signed(CaptiveRules.Overseen)),
        Row(ModText.Get("Hungry or starving, every 6 hours"), Good + Signed(CaptiveRules.Malnourished) + " / " + Signed(CaptiveRules.Starving)),
        Row(ModText.Format("Every {1} damage taken", Number(CaptiveRules.DamagePerVolatility)), Good + Signed(-1)),
        (Main + ModText.Format("Above {1} it may rebel, and each point more adds 1% to the daily chance. It also practises picking locks, and its"
            + " overseer may beat it for its temper.", Number(CaptiveRules.RebellionThreshold)), ""),
        Row(ModText.Get("Chance to rebel each day"), (volatility > CaptiveRules.RebellionThreshold ? Bad : Good)
            + Number(CaptiveRules.RebellionChance(volatility)) + "%"),
    ];

    /// <summary>
    /// A row: what happens, and by how much.
    /// </summary>
    static (string Key, string Value) Row(string label, string value) => (Main + label, value);

    /// <summary>
    /// A number as a whole, as the panel shows it.
    /// </summary>
    static string Number(double value) => CaptivePanel.Whole(value);

    /// <summary>
    /// A change with its sign.
    /// </summary>
    static string Signed(double value) => DeskWindow.Signed(value);

    #endregion
}
