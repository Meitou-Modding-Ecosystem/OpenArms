using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The irons at every weapon smithing bench and the Heavy Armour Smithy (docs/open-arms.md "Enslaving and gear"; the Shackle Station is the mod's own,
/// <see cref="ShackleStation"/>): a bench lists only the armour its functionality's <c>armour crafts</c>
/// names (MeitouClient <c>CraftBench.From</c>, the original's bench too), and each grade's research enables it (<c>enable armour</c>,
/// <see cref="OpenArmsResearch"/>).
/// </summary>
public static class IronsSmithy
{
    /// <summary>
    /// The game's Weapon Smith building: it works iron, so a pair of irons draws the metals of its recipe.
    /// </summary>
    public const string WeaponSmith = "2033-gamedata.base";

    /// <summary>
    /// The base game's Weapon Smith functionality (a mod may give the building another and keep this one).
    /// </summary>
    public const string WeaponSmithing = "2035-gamedata.base";

    /// <summary>
    /// The game's Weapon Smith buildings, each tier with its own functionality: Weapon Smith (<c>weapon smith basic</c>), Weapon Smith II
    /// (<c>weapon smith 2</c>) and Weapon Smith III (<c>weapon smith 3</c>), checked against gamedata.base.
    /// </summary>
    public static readonly (string Building, string Functionality)[] WeaponSmiths =
    [
        (WeaponSmith, WeaponSmithing),
        ("2102-gamedata.base", "2103-gamedata.base"),
        ("2105-gamedata.base", "2104-gamedata.base"),
    ];

    /// <summary>
    /// The game's Heavy Armour Smithy and its functionality (<c>armour plate</c>), checked against gamedata.base.
    /// </summary>
    public static readonly (string Building, string Functionality) HeavyArmourSmithy = ("2257-gamedata.base", "2296-gamedata.base");

    /// <summary>
    /// One change per weapon smithing functionality the data has adding <paramref name="irons"/> to its <c>armour crafts</c>: each Weapon Smith
    /// tier's own (the game's), whatever each tier's building uses in the merged data, and every other functionality that crafts weapons (benches
    /// mods add, such as UWE's Weapon Smith IV and V or its faction forges), and the Heavy Armour Smithy's (the game's and whatever its building uses).
    /// Nothing without irons or a bench.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase db, IReadOnlyList<string> irons)
    {
        if (irons.Count == 0) yield break;

        var tiers = WeaponSmiths.Append(HeavyArmourSmithy).SelectMany(smith => Functionalities(db, smith.Building).Append(smith.Functionality));
        var functions = tiers
            .Concat(WeaponCrafters(db))
            .Distinct(StringComparer.Ordinal)
            .Select(db.Find)
            .OfType<GameRecord>()
            .Where(f => f.Type == FcsRecordType.BuildingFunctionality)
            .OrderBy(f => f.StringId, StringComparer.Ordinal);
        foreach (var function in functions) yield return Listing(function, irons);
    }

    /// <summary>
    /// Every functionality whose merged data lists <c>weapon crafts</c>: the benches that smith weapons, whichever mod adds them.
    /// </summary>
    static IEnumerable<string> WeaponCrafters(GameDatabase db) =>
        db.OfType(FcsRecordType.BuildingFunctionality)
            .Where(f => f.ReferenceCount("weapon crafts") > 0)
            .Select(f => f.StringId);

    /// <summary>
    /// The functionalities <paramref name="building"/> uses in the merged data; none without the building.
    /// </summary>
    static IEnumerable<string> Functionalities(GameDatabase db, string building) =>
        db.Find(building)?.GetReferences("functionality").Select(f => f.TargetStringId) ?? [];

    /// <summary>
    /// A change of <paramref name="function"/> adding the irons to its <c>armour crafts</c> (a data file's change: the record's id with flag 1).
    /// </summary>
    static FcsRecord Listing(GameRecord function, IReadOnlyList<string> irons)
    {
        var change = new FcsRecord { StringId = function.StringId, RecordType = function.Type, Name = function.Name, Flags = 1 };
        change.References["armour crafts"] = [.. irons.Select(i => new FcsReference(i, 0, 0, 0))];
        return change;
    }
}
