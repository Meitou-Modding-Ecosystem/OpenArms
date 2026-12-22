using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms;

/// <summary>
/// The mod's research (docs/open-arms.md "Research"), made in the late data phase: the basic cages first, then one topic per better cage, one
/// for the overseer desk and one per grade of irons (the first also the Shackle Station), each unlocking only the mod's own buildings and irons, so another mod moving or gating the
/// game's cage changes nothing.
/// </summary>
public static class OpenArmsResearch
{
    #region Topics

    /// <summary>
    /// One research topic: its number, name, bench level, hours, science books, text, the buildings it unlocks, the topic it needs first and the
    /// armour it lets the smith make.
    /// </summary>
    public sealed record Topic(int Number, string Name, int Level, int Hours, int Books, string Description, string[] Buildings, int? After,
        string[]? Armour = null)
    {
        /// <summary>
        /// Everything the topic unlocks.
        /// </summary>
        public IEnumerable<string> Unlocks => Buildings.Concat(Armour ?? []);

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
        new(4920, ModText.Mark("Prisoner Cages"), 1, 2, 1,
            ModText.Mark("Cages and a pole to hold prisoners. Given time behind bars and a few talks, a captive may come round to joining you."),
            [Gear(SlaveGear.FirstCageId), Gear(SlaveGear.FirstCageId + 1), Gear(SlaveGear.PoleId)], null),
        new(4921, ModText.Mark("Reinforced Prisoner Cages"), 2, 4, 4,
            ModText.Mark("Thicker bars and a stouter lock, for prisoners who keep trying the door."),
            [Gear(SlaveGear.FirstCageId + 2)], 4920),
        new(4922, ModText.Mark("Iron Prisoner Cages"), 3, 4, 4,
            ModText.Mark("A cage of solid iron with a lock few hands could ever pick."), [Gear(SlaveGear.FirstCageId + 3)], 4921),
        new(4923, ModText.Mark("Overseer Desk"), 2, 5, 4,
            ModText.Mark("A desk where an overseer keeps the slave rolls and sends slaves out to work, and a travel pole for the road."),
            [DeskRecords.Desk, SlaveGear.TravelPoleRecord], 4920),
        new(4924, ModText.Mark("Rusty Irons"), 1, 2, 1,
            ModText.Mark("Crude irons a smith can hammer out of a single iron plate. They hold a prisoner who has no tools and no patience."),
            [ShackleStation.Station], null, Irons(0)),
        new(4925, ModText.Mark("Leg Irons"), 1, 3, 2,
            ModText.Mark("Proper irons with a copper lock that takes more than a bent nail to open."), [], 4924, Irons(1)),
        new(4926, ModText.Mark("Heavy Irons"), 2, 4, 4,
            ModText.Mark("Thick irons with an alloy lock, heavy enough that a runaway will not get far."), [], 4925, Irons(2)),
        new(4927, ModText.Mark("Masterwork Irons"), 3, 4, 4,
            ModText.Mark("Steel irons with a fine alloy lock. Few thieves alive could pick one."), [], 4926, Irons(3)),
    ];

    /// <summary>
    /// One grade's leg irons and hive irons.
    /// </summary>
    static string[] Irons(int grade) => [Gear(5000 + grade), Gear(5004 + grade)];

    /// <summary>
    /// A record id of the mod's file.
    /// </summary>
    static string Gear(int number) => $"{number}-{PrisonerDialogue.FileName}";

    #endregion

    #region Building

    /// <summary>
    /// The topics that unlock a building or armour <paramref name="built"/> holds, each unlocking only those; a topic needs another only when that
    /// one is made.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db, IReadOnlySet<string> built)
    {
        var made = Topics.Where(t => t.Unlocks.Any(built.Contains)).ToList();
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
        var record = new FcsRecord { Id = topic.Number, StringId = topic.Id, Flags = 0x10, Name = ModText.Get(topic.Name), RecordType = FcsRecordType.Research };
        record.Strings["category"] = Category;
        record.Strings["description"] = ModText.Get(topic.Description);
        record.Ints["level"] = topic.Level;
        record.Ints["time"] = topic.Hours;
        Enable(record, "enable buildings", topic.Buildings, built);
        Enable(record, "enable armour", topic.Armour ?? [], built);

        if (after is not null) record.References["requirements"] = [new FcsReference(after, 0, 0, 0)];
        if (book is not null) record.References["cost"] = [new FcsReference(book, topic.Books, 0, 0)];
        return record;
    }

    /// <summary>
    /// Sets <paramref name="list"/> to the records of <paramref name="unlocks"/> that <paramref name="built"/> holds; none leaves the list out.
    /// </summary>
    static void Enable(FcsRecord record, string list, IEnumerable<string> unlocks, IReadOnlySet<string> built)
    {
        var present = unlocks.Where(built.Contains).ToList();
        if (present.Count > 0) record.References[list] = [.. present.Select(u => new FcsReference(u, 0, 0, 0))];
    }

    #endregion
}
