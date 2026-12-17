using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Slavery;

namespace OpenArms.Captivity;

/// <summary>
/// The records playing as a slave adds in the late data phase (docs/open-arms.md "Capture" and "Scrounge"): the slaver's leg irons, whose
/// athletics multiplier of 0.25 brings a runner of 16 to 24 mph down to 4 to 6 mph, and the small bribe a slave can scrounge.
/// </summary>
public static class CaptivityRecords
{
    /// <summary>
    /// The slaver's leg irons' record id.
    /// </summary>
    public const string Irons = "5020-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The small bribe's record id.
    /// </summary>
    public const string Bribe = "5021-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The slaver's irons for a race that wears no shoes, worn on the body as the game's hive prisoner shackles are.
    /// </summary>
    public const string HiveIrons = "5022-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The slaver's irons a character wears: the hive irons when its race wears no shoes.
    /// </summary>
    public static string IronsFor(bool noShoes) => noShoes ? HiveIrons : Irons;

    /// <summary>
    /// The slaver's irons' athletics multiplier.
    /// </summary>
    public const float IronsAthletics = 0.25f;

    /// <summary>
    /// The small bribe's trade value.
    /// </summary>
    public const int BribeValue = 50;

    /// <summary>
    /// Names a small trinket to copy for the bribe's look, best first.
    /// </summary>
    static readonly string[] Trinkets = ["Ring", "Jewel", "Coin", "Gold", "Bracelet", "Necklace"];

    /// <summary>
    /// The irons and the bribe; each only when the game has something to copy.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db)
    {
        var records = new List<FcsRecord>();
        if (SlaveGear.Shackles(db) is { } shackles) records.Add(SlaverIrons(shackles, Irons, ModText.Mark("Slaver's Leg Irons"), "legs"));
        if (SlaveGear.HiveShackles(db) is { } hive) records.Add(SlaverIrons(hive, HiveIrons, ModText.Mark("Slaver's Hive Irons"), "body"));
        if (Trinket(db) is { } trinket) records.Add(SmallBribe(trinket));

        foreach (var record in records) record.Id = int.Parse(record.StringId[..record.StringId.IndexOf('-')]);
        return records;
    }

    /// <summary>
    /// The slaver's irons: a copy of the game's shackles (<paramref name="shackles"/>, worn on <paramref name="worn"/>), slowing the wearer to a shuffle.
    /// </summary>
    static FcsRecord SlaverIrons(GameRecord shackles, string id, string name, string worn)
    {
        var record = RecordCopy.Of(shackles, id, name);
        record.Floats["athletics mult"] = IronsAthletics;
        record.Strings["description"] = ModText.Get(worn == "body"
            ? ModText.Mark("Heavy irons slavers lock on a captive's body. Nobody runs far in these.")
            : ModText.Mark("Heavy irons slavers lock on a captive's legs. Nobody runs far in these."));
        return record;
    }

    /// <summary>
    /// The small bribe: a trinket's look, its own name and value.
    /// </summary>
    static FcsRecord SmallBribe(GameRecord trinket)
    {
        var record = RecordCopy.Of(trinket, Bribe, ModText.Mark("Small Bribe"));
        record.Ints["value"] = BribeValue;
        record.Strings["description"] = ModText.Get("A little something a guard might look away for. One unlock, one night, if you pick the right guard.");
        return record;
    }

    /// <summary>
    /// The plain ITEM to copy: the first named like a trinket, else the cheapest with a value and no use.
    /// </summary>
    static GameRecord? Trinket(GameDatabase db)
    {
        var items = db.OfType(FcsRecordType.Item).Where(i => i.GetInt("item function") == 0 && i.GetInt("value") > 0).ToList();
        foreach (string name in Trinkets)
        {
            if (items.FirstOrDefault(i => i.Name.Contains(name, StringComparison.OrdinalIgnoreCase)) is { } named) return named;
        }

        return items.OrderBy(i => i.GetInt("value")).ThenBy(i => i.StringId, StringComparer.Ordinal).FirstOrDefault();
    }
}
