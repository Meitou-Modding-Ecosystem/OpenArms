using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The mod's research (docs/open-arms.md "Research"): basic cages, one topic per better cage and the overseer desk, unlocking the mod's own
/// buildings for science books.
/// </summary>
public sealed class ResearchTests
{
    /// <summary>
    /// A game with the science book.
    /// </summary>
    static GameDatabase Game()
    {
        var file = new FcsFile();
        file.Records.Add(new FcsRecord { StringId = OpenArmsResearch.Book, Flags = 0x10, Name = "Book", RecordType = FcsRecordType.Item });
        var db = new GameDatabase();
        db.Apply(file, "nodes_otto1.mod");
        return db;
    }

    /// <summary>
    /// Every building the topics unlock.
    /// </summary>
    static HashSet<string> All() => [.. OpenArmsResearch.Topics.SelectMany(t => t.Buildings)];

    /// <summary>
    /// A topic's record by name.
    /// </summary>
    static FcsRecord Topic(List<FcsRecord> records, string name) => records.Single(r => r.Name == name);

    /// <summary>
    /// The buildings a topic unlocks.
    /// </summary>
    static List<string> Unlocks(FcsRecord topic) => [.. topic.References["enable buildings"].Select(b => b.TargetStringId)];

    [Fact]
    public void Basic_cages_cost_one_book_and_two_hours_and_unlock_the_crude_and_plain_cage_and_the_pole()
    {
        var basic = Topic(OpenArmsResearch.Build(Game(), All()), "Prisoner Cages");

        Assert.Equal((OpenArmsResearch.Category, 2, 1), (basic.Strings["category"], basic.Ints["time"], basic.References["cost"].Single().Value0));
        Assert.Equal(OpenArmsResearch.Book, basic.References["cost"][0].TargetStringId);
        Assert.False(basic.References.ContainsKey("requirements"));
        Assert.Equal(["4912-OpenArms.mod", "4913-OpenArms.mod", "4910-OpenArms.mod"], Unlocks(basic));
    }

    [Fact]
    public void Each_better_cage_is_its_own_four_book_topic_after_the_one_before()
    {
        var records = OpenArmsResearch.Build(Game(), All());

        var reinforced = Topic(records, "Reinforced Prisoner Cages");
        var iron = Topic(records, "Iron Prisoner Cages");

        Assert.Equal(["4914-OpenArms.mod"], Unlocks(reinforced));
        Assert.Equal(["4915-OpenArms.mod"], Unlocks(iron));
        Assert.Equal((4, 4), (reinforced.References["cost"][0].Value0, iron.References["cost"][0].Value0));
        Assert.Equal("4920-OpenArms.mod", reinforced.References["requirements"].Single().TargetStringId);
        Assert.Equal("4921-OpenArms.mod", iron.References["requirements"].Single().TargetStringId);
    }

    [Fact]
    public void The_overseer_desk_costs_four_books_and_five_hours_after_the_basic_cages_and_brings_the_travel_pole()
    {
        var desk = Topic(OpenArmsResearch.Build(Game(), All()), "Overseer Desk");

        Assert.Equal((5, 4), (desk.Ints["time"], desk.References["cost"][0].Value0));
        Assert.Equal("4920-OpenArms.mod", desk.References["requirements"].Single().TargetStringId);
        Assert.Equal([DeskRecords.Desk, SlaveGear.TravelPoleRecord], Unlocks(desk));
    }

    [Fact]
    public void A_topic_with_none_of_its_buildings_is_left_out_and_needs_no_missing_topic()
    {
        var records = OpenArmsResearch.Build(Game(), new HashSet<string> { DeskRecords.Desk });

        var desk = Assert.Single(records);
        Assert.Equal([DeskRecords.Desk], Unlocks(desk));
        Assert.False(desk.References.ContainsKey("requirements"));
    }

    [Fact]
    public void A_game_without_books_gets_free_research()
    {
        var records = OpenArmsResearch.Build(new GameDatabase(), All());

        Assert.Equal(4, records.Count);
        Assert.All(records, r => Assert.False(r.References.ContainsKey("cost")));
    }

    [Fact]
    public void No_topic_text_has_a_dash_or_a_semicolon()
    {
        Assert.All(OpenArmsResearch.Topics, t => Assert.DoesNotMatch("[-;–—]", t.Description));
    }
}
