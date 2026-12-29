using System.Reflection;

namespace OpenArms.Network;

/// <summary>
/// The settings that change play, made server-wide where the engine can (docs/open-arms.md "Multiplayer"): on a server every player's game holds
/// the server's values and only the host and admins change them. The engine's <c>ModSettingsGroup.MakeServerWide</c> is called by reflection, so
/// on a game without it nothing changes and the server's own values still rule play, since only the server runs the mod's systems.
/// </summary>
public static class ServerSettings
{
    /// <summary>
    /// Every setting but the What's new and thank-you windows' marks (<see cref="OpenArmsSettings.SeenVersion"/>,
    /// <see cref="OpenArmsSettings.ThanksSeen"/>), which are each player's own.
    /// </summary>
    public static readonly string[] Keys =
    [
        nameof(OpenArmsSettings.Lines), nameof(OpenArmsSettings.CodeLength), nameof(OpenArmsSettings.CaptureNeedsCage),
        nameof(OpenArmsSettings.ShackleUncaged), nameof(OpenArmsSettings.LockingXp), nameof(OpenArmsSettings.LockDifficulty),
        nameof(OpenArmsSettings.RecruitCombatScale), nameof(OpenArmsSettings.RecruitUniques), nameof(OpenArmsSettings.StrengthRefusal),
        nameof(OpenArmsSettings.StrengthMeasure), nameof(OpenArmsSettings.WardenFloor), nameof(OpenArmsSettings.WardenFirstTier),
        nameof(OpenArmsSettings.WardenLoss), nameof(OpenArmsSettings.CaravanStamina),
    ];

    /// <summary>
    /// The engine's method that makes a group's settings server-wide, by property name.
    /// </summary>
    public const string MakeServerWide = "MakeServerWide";

    /// <summary>
    /// Makes <see cref="Keys"/> server-wide in <paramref name="group"/> (the engine's settings group of the mod); false when the running game has
    /// no such method.
    /// </summary>
    public static bool Share(object group)
    {
        if (group.GetType().GetMethod(MakeServerWide, BindingFlags.Public | BindingFlags.Instance, [typeof(string[])]) is not { } method) return false;

        method.Invoke(group, [Keys]);
        return true;
    }
}
