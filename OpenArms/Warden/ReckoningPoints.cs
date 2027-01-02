using System.Globalization;
using OpenArms.Strength;

namespace OpenArms.Warden;

/// <summary>
/// What each man of a reckoning's band is worth on the War Orchestration Point Buy (docs/open-arms.md "Reckoning points"): its leader and his
/// fellows are elites, everyone else a fighter.
/// </summary>
public static class ReckoningPoints
{
    /// <summary>
    /// The points of an elite of the first reckoning.
    /// </summary>
    public const double Elite = 300;

    /// <summary>
    /// The points of a fighter of the first reckoning.
    /// </summary>
    public const double Fighter = 100;

    /// <summary>
    /// The points a man is priced at.
    /// </summary>
    public static double For(bool elite) => elite ? Elite : Fighter;

    /// <summary>
    /// The log line of one man's price.
    /// </summary>
    public static string Line(string leader, string man, Fighter kit, double stats, double points) => string.Create(CultureInfo.InvariantCulture,
        $"reckoning points, {leader}'s band: {man} ({kit.Race}, {kit.Weapon} level {kit.WeaponLevel:0}, {kit.Armour} armour quality {kit.Quality:0}) at stats {stats:0.#} = {points:0} points");
}
