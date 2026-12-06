using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The irons at the Weapon Smith (docs/open-arms.md "Enslaving and gear"): a bench lists only the armour its functionality's <c>armour crafts</c>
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
    /// One change per Weapon Smith functionality the data has adding <paramref name="irons"/> to its <c>armour crafts</c>: the base game's and
    /// whatever the Weapon Smith uses in the merged data. Nothing without irons or the bench.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase db, IReadOnlyList<string> irons)
    {
        if (irons.Count == 0) yield break;

        var bench = db.Find(WeaponSmith)?.GetReferences("functionality").Select(f => f.TargetStringId) ?? [];
        var functions = bench.Append(WeaponSmithing)
            .Distinct(StringComparer.Ordinal)
            .Select(db.Find)
            .OfType<GameRecord>()
            .Where(f => f.Type == FcsRecordType.BuildingFunctionality)
            .OrderBy(f => f.StringId, StringComparer.Ordinal);
        foreach (var function in functions) yield return Listing(function, irons);
    }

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
