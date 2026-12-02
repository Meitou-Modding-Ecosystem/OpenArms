using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms;

/// <summary>
/// The mod's research (docs/open-arms.md "Research"), made in the late data phase: the basic cages first, then one topic per better cage and one
/// for the overseer desk, each unlocking only the mod's own buildings, so another mod moving or gating the game's cage changes nothing.
/// </summary>
public static class OpenArmsResearch
{
    #region Topics

    /// <summary>
    /// One research topic: its number, name, bench level, hours, science books, text, the buildings it unlocks and the topic it needs first.
    /// </summary>
    public sealed record Topic(int Number, string Name, int Level, int Hours, int Books, string Description, string[] Buildings, int? After)
    {
        /// <summary>
        /// The topic's record id.
        /// </summary>
        public string Id => $"{Number}-{PrisonerDialogue.FileName}";
    }

    /// <summary>
    /// The research window's category of every topic.
    /// </summary>
    public const string Category = "Open Arms";

    /// <summary>
    /// The game's science book, what each topic costs.
    /// </summary>
    public const string Book = "16855-nodes_otto1.mod";

    /// <summary>
    /// The topics, each after the one it needs.
    /// </summary>
    public static readonly Topic[] Topics =
    [
        new(4920, "Prisoner Cages", 1, 2, 1, "Cages and a pole to hold prisoners. Given time behind bars and a few talks, a captive may come round to joining you.",
            [Gear(SlaveGear.FirstCageId), Gear(SlaveGear.FirstCageId + 1), Gear(SlaveGear.PoleId)], null),
        new(4921, "Reinforced Prisoner Cages", 2, 4, 4, "Thicker bars and a stouter lock, for prisoners who keep trying the door.",
            [Gear(SlaveGear.FirstCageId + 2)], 4920),
        new(4922, "Iron Prisoner Cages", 3, 4, 4, "A cage of solid iron with a lock few hands could ever pick.", [Gear(SlaveGear.FirstCageId + 3)], 4921),
        new(4923, "Overseer Desk", 2, 5, 4, "A desk where an overseer keeps the slave rolls and sends slaves out to work, and a travel pole for the road.",
            [DeskRecords.Desk, SlaveGear.TravelPoleRecord], 4920),
    ];

    /// <summary>
    /// A record id of the mod's file.
    /// </summary>
    static string Gear(int number) => $"{number}-{PrisonerDialogue.FileName}";

    #endregion

    #region Building

    /// <summary>
    /// The topics that unlock a building <paramref name="built"/> holds, each unlocking only those; a topic needs another only when that one is made.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db, IReadOnlySet<string> built)
    {
        var made = Topics.Where(t => t.Buildings.Any(built.Contains)).ToList();
        var numbers = made.Select(t => t.Number).ToHashSet();
        string? book = Science(db);

        return [.. made.Select(t => Record(t, built, t.After is { } a && numbers.Contains(a) ? Gear(a) : null, book))];
    }

    /// <summary>
    /// The game's science book: its id when the game has it, else the first ITEM named "Book"; none in a game without books.
    /// </summary>
    static string? Science(GameDatabase db) =>
        db.Find(Book) is { } book ? book.StringId : db.OfType(FcsRecordType.Item).FirstOrDefault(i => i.Name == "Book")?.StringId;

    /// <summary>
    /// One topic's RESEARCH record.
    /// </summary>
    static FcsRecord Record(Topic topic, IReadOnlySet<string> built, string? after, string? book)
    {
        var record = new FcsRecord { Id = topic.Number, StringId = topic.Id, Flags = 0x10, Name = topic.Name, RecordType = FcsRecordType.Research };
        record.Strings["category"] = Category;
        record.Strings["description"] = topic.Description;
        record.Ints["level"] = topic.Level;
        record.Ints["time"] = topic.Hours;
        record.References["enable buildings"] = [.. topic.Buildings.Where(built.Contains).Select(b => new FcsReference(b, 0, 0, 0))];

        if (after is not null) record.References["requirements"] = [new FcsReference(after, 0, 0, 0)];
        if (book is not null) record.References["cost"] = [new FcsReference(book, topic.Books, 0, 0)];
        return record;
    }

    #endregion
}
