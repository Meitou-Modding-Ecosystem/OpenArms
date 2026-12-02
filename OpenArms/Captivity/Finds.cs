using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Captivity;

/// <summary>
/// The records a scrounge finds and a fellow slave gives (docs/open-arms.md "Scrounge" and "Fellow slaves"), looked up once in the merged data by
/// what they are, so modded data works too: a bandage, a knife, a hacksaw (the one tool that cuts shackles), the small bribe and the blade. Food is
/// the game's cheapest food, made when found.
/// </summary>
public sealed class Finds
{
    /// <summary>
    /// The game's ITEM <c>item function</c> of tools: what cutting shackles needs (docs/game/locks.md).
    /// </summary>
    public const int ToolFunction = 9;

    /// <summary>
    /// The bandage's record id, or null.
    /// </summary>
    public string? Bandage { get; init; }

    /// <summary>
    /// The knife's record id, or null.
    /// </summary>
    public string? Knife { get; init; }

    /// <summary>
    /// The hacksaw's record id, or null.
    /// </summary>
    public string? Hacksaw { get; init; }

    /// <summary>
    /// The small bribe's record id, or null when the data phase did not add it.
    /// </summary>
    public string? Bribe { get; init; }

    /// <summary>
    /// The blade a fellow slave kept back from its work: a cleaver or pick, else the knife.
    /// </summary>
    public string? Blade { get; init; }

    /// <summary>
    /// The records in <paramref name="db"/>.
    /// </summary>
    public static Finds Of(GameDatabase db)
    {
        var items = db.OfType(FcsRecordType.Item).ToList();
        var weapons = db.OfType(FcsRecordType.Weapon).ToList();
        string? knife = Named(weapons, "Knife") ?? Named(weapons, "Dagger");
        return new Finds
        {
            Bandage = Named(items, "Bandage"),
            Knife = knife,
            Hacksaw = Named(items.Where(i => i.GetInt("item function") == ToolFunction), "saw")
                ?? Cheapest(items.Where(i => i.GetInt("item function") == ToolFunction)),
            Bribe = db.Find(CaptivityRecords.Bribe)?.StringId,
            Blade = Named(weapons, "Cleaver") ?? Named(weapons, "Pick") ?? knife,
        };
    }

    /// <summary>
    /// The record id of what turns up, or null for food (made from the game's cheapest) and for nothing.
    /// </summary>
    public string? Of(Find find) => find switch
    {
        Find.Bandage => Bandage,
        Find.Knife => Knife,
        Find.Hacksaw => Hacksaw,
        Find.Bribe => Bribe,
        _ => null,
    };

    /// <summary>
    /// The cheapest record named with <paramref name="word"/>, or null.
    /// </summary>
    static string? Named(IEnumerable<GameRecord> records, string word) =>
        Cheapest(records.Where(r => r.Name.Contains(word, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// The cheapest of some records (ties by id), or null.
    /// </summary>
    static string? Cheapest(IEnumerable<GameRecord> records) => records
        .OrderBy(r => r.GetInt("value"))
        .ThenBy(r => r.StringId, StringComparer.Ordinal)
        .FirstOrDefault()?.StringId;
}
