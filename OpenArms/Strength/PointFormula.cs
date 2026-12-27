namespace OpenArms.Strength;

/// <summary>
/// The weapon classes the point formula measured; a katana is the baseline.
/// </summary>
public enum WeaponClass
{
    Katana,
    Sabre,
    Hacker,
    Heavy,
    Blunt,
    Polearm,
}

/// <summary>
/// How heavy a fighter's armour is; medium is the baseline.
/// </summary>
public enum ArmourWeight
{
    None,
    Light,
    Medium,
    Heavy,
}

/// <summary>
/// The races the point formula measured; a Greenlander is the baseline.
/// </summary>
public enum FighterRace
{
    Greenlander,
    Scorchlander,
    Shek,
    HiveWorker,
    HiveSoldier,
    Skeleton,
    Soldierbot,
    Fogman,
    Cannibal,
}

/// <summary>
/// One fighter as the point formula prices it.
/// </summary>
/// <param name="Stats">The level of its combat stats, all taken as equal (the formula was measured on squads whose stats were).</param>
/// <param name="Race">Its race.</param>
/// <param name="Weapon">Its weapon's class.</param>
/// <param name="WeaponLevel">Its weapon's maker level: 5 Rusted Junk, 25 Refitted, 40 Catun No.3, 70 Edge Type 1, 100 Meitou.</param>
/// <param name="Armour">How heavy its armour is.</param>
/// <param name="Quality">Its armour's quality, 50 the Standard band.</param>
/// <param name="Strength">Its strength, which counts only with heavy and blunt weapons; null is the same as <paramref name="Stats"/>.</param>
public readonly record struct Fighter(double Stats, FighterRace Race = FighterRace.Greenlander, WeaponClass Weapon = WeaponClass.Katana,
    double WeaponLevel = 40, ArmourWeight Armour = ArmourWeight.Medium, double Quality = 50, double? Strength = null);

/// <summary>
/// SquadArena's published point formula (docs/open-arms.md "Strength"): SquadArena results/point-refit, refit/fit-all.json and refit/calc2.py,
/// fit on 4,269 fights on Meitou 0.47 with 100 points to a Dust Bandit. Copied here, not referenced: SquadArena is a mod, not a framework. A new
/// fit is copied in whole, with the tests' reference values from its calc2.py.
/// </summary>
public static class PointFormula
{
    #region Parameters

    /// <summary>
    /// The odds exponent: squad A beats squad D with A^b / (A^b + D^b).
    /// </summary>
    public const double OddsExponent = 5.373394212628714;

    /// <summary>
    /// The power mean that averages a squad's heads.
    /// </summary>
    const double PowerMean = 0.7453966641178519;

    /// <summary>
    /// How a squad's points scale with its size below and above five heads.
    /// </summary>
    const double SmallSquad = 1.0459794160892493, LargeSquad = 1.0255546331242482;

    /// <summary>
    /// The log value of each 30 points of strength above the other stats, with a heavy or blunt weapon.
    /// </summary>
    const double StrengthPer30 = 0.6125157160101741;

    /// <summary>
    /// The log value of a Greenlander head in standard kit at each stats level; between them the log is interpolated, outside them held.
    /// </summary>
    static readonly (double Stats, double Log)[] Tiers =
    [
        (10, 4.956746043317273), (20, 5.434862601339552), (30, 6.070747232929399), (50, 7.03502342448326), (70, 7.6525917203323255),
    ];

    /// <summary>
    /// One side of the gear and race fit: its values hold at stats 20 and below (low) or 30 and above (high), blended between.
    /// </summary>
    /// <param name="Class">The log factor of each <see cref="WeaponClass"/>.</param>
    /// <param name="Grades">The log factor at each weapon maker level, interpolated between.</param>
    /// <param name="Armour">The log factor of each <see cref="ArmourWeight"/>.</param>
    /// <param name="Quality">The log factor of each 50 armour quality above 50.</param>
    /// <param name="Race">The log factor of each <see cref="FighterRace"/>.</param>
    sealed record Side(double[] Class, (double Level, double Log)[] Grades, double[] Armour, double Quality, double[] Race);

    /// <summary>
    /// The fit at stats 20 and below.
    /// </summary>
    static readonly Side Low = new(
        [0, 0.03809885327450942, -0.0344941892440286, -0.7850597185979474, -0.27888090730935594, 0.13523644410953056],
        [(5, -0.15606819436912797), (25, 0.01793569009124909), (40, 0), (70, 0.1278790304228898), (100, 0.09380916557253152)],
        [-0.10608989786212697, -0.03609813570247165, 0, -0.24526592062227495],
        0.10173244764113032,
        [0, -0.012348452996844594, 0.021924066805633732, -0.0820598485504547, 0.20063364469896058, 0.375174809789216, 0.45882083936481655,
            -0.3502431593366521, -0.024690228737701173]);

    /// <summary>
    /// The fit at stats 30 and above.
    /// </summary>
    static readonly Side High = new(
        [0, 0.04040896127100041, 0.2078284398159676, -0.2941638538533607, -0.34193586174487933, 0.297509219175736],
        [(5, -0.19043275611159258), (25, -0.10031791369538166), (40, 0), (70, 0.41272100870144796), (100, 0.41358463174153065)],
        [-0.2765729854757283, -0.3134294253847862, 0, -0.24303227665476762],
        0.32912596050136794,
        [0, 0.017973557731585828, 0.2421089192614566, 0.05092073408628313, 0.19984634479640553, 0.5143949307732404, 0.5078361383198047,
            -0.44697373183432415, 0.057871916000390794]);

    #endregion

    #region Pricing

    /// <summary>
    /// One fighter's points, alone.
    /// </summary>
    public static double Value(Fighter fighter)
    {
        double high = Math.Clamp((fighter.Stats - 20) / 10, 0, 1);
        double log = Interpolate(Tiers, Math.Clamp(fighter.Stats, 10, 70)) + (1 - high) * Gear(Low, fighter) + high * Gear(High, fighter);

        if (fighter.Weapon is WeaponClass.Heavy or WeaponClass.Blunt) log += StrengthPer30 * ((fighter.Strength ?? fighter.Stats) - fighter.Stats) / 30;
        return Math.Exp(log);
    }

    /// <summary>
    /// A squad's points from its heads' <see cref="Value"/>s: five times their power mean, scaled for the squad's size; 0 for nobody.
    /// </summary>
    public static double Squad(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0) return 0;

        int n = values.Count;
        double mean = Math.Pow(values.Sum(v => Math.Pow(v, PowerMean)) / n, 1 / PowerMean);
        return 5 * mean * Math.Pow(Math.Min(n, 5) / 5.0, SmallSquad) * Math.Pow(Math.Max(n, 5) / 5.0, LargeSquad);
    }

    /// <summary>
    /// The power mean of the heads' values, the squad's typical fighter; 0 for nobody.
    /// </summary>
    public static double Typical(IReadOnlyCollection<double> values) =>
        values.Count == 0 ? 0 : Math.Pow(values.Sum(v => Math.Pow(v, PowerMean)) / values.Count, 1 / PowerMean);

    /// <summary>
    /// The chance, 0 to 1, that a side worth <paramref name="a"/> points beats one worth <paramref name="d"/>.
    /// </summary>
    public static double Odds(double a, double d)
    {
        if (a <= 0) return 0;
        if (d <= 0) return 1;

        return 1 / (1 + Math.Pow(d / a, OddsExponent));
    }

    /// <summary>
    /// The log factor of a fighter's weapon, armour and race on one side of the fit.
    /// </summary>
    static double Gear(Side side, Fighter fighter)
    {
        double log = side.Class[(int)fighter.Weapon] + Interpolate(side.Grades, Math.Clamp(fighter.WeaponLevel, 5, 100));

        log += side.Armour[(int)fighter.Armour];
        if (fighter.Armour != ArmourWeight.None) log += side.Quality * (fighter.Quality - 50) / 50;
        return log + side.Race[(int)fighter.Race];
    }

    /// <summary>
    /// The value at <paramref name="x"/> on a table sorted by its first column, linear between rows; <paramref name="x"/> is within the table.
    /// </summary>
    static double Interpolate((double X, double Y)[] table, double x)
    {
        for (int i = 0; i < table.Length - 1; i++)
        {
            var (a, b) = (table[i], table[i + 1]);
            if (x > b.X) continue;

            double t = (x - a.X) / (b.X - a.X);
            return (1 - t) * a.Y + t * b.Y;
        }

        return table[^1].Y;
    }

    #endregion
}
