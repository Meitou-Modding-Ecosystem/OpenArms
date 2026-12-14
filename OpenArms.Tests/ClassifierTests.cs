using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;

namespace OpenArms.Tests;

/// <summary>
/// The classifier on a made-up mod's people: each rule, the order between them, and where a squad's faction comes from.
/// </summary>
public sealed class ClassifierTests
{
    #region Data

    /// <summary>
    /// A new record.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// A reference with no values.
    /// </summary>
    static FcsReference Ref(string id) => new(id, 0, 0, 0);

    /// <summary>
    /// A world of every kind of person: races (a robot, a hive race by its group, a plain one), factions (bandit, law, one that offers bounties,
    /// plain, one that lists a squad), AI packages (a cannibal patrol, a slave shipper) and the characters and squads that use them.
    /// </summary>
    static GameDatabase World()
    {
        var file = new FcsFile();
        var robot = Rec("1-m", FcsRecordType.Race, "Rust Walker");
        robot.Bools["is robot"] = true;
        var drone = Rec("2-m", FcsRecordType.Race, "Burrow Drone");
        var group = Rec("3-m", FcsRecordType.RaceGroup, "Hive Kin");
        group.References["races"] = [Ref(drone.StringId)];
        var human = Rec("4-m", FcsRecordType.Race, "Plainsfolk");
        file.Records.AddRange([robot, drone, group, human]);

        var bandits = Faction("10-m", "Red Knives", FundamentalType.Bandit);
        var watch = Faction("11-m", "Dune Watch", FundamentalType.Military);
        watch.Bools["offers bounties"] = true;
        var folk = Faction("12-m", "Salt Folk", FundamentalType.None);
        var lister = Faction("13-m", "Pit Lords", FundamentalType.None);
        lister.References["squads"] = [Ref("33-m")];
        file.Records.AddRange([bandits, watch, folk, lister]);

        var cannibalPatrol = Package("20-m", "Feast patrol", 4);
        var shipping = Package("21-m", "Ship slaves", 11);
        var bar = Package("22-m", "Hang out", 17);
        file.Records.AddRange([cannibalPatrol, shipping, bar]);

        file.Records.AddRange([
            Person("40-m", "Rusty", robot, bandits),
            Person("41-m", "Drone", drone, folk),
            Person("42-m", "Knife", human, bandits),
            Person("43-m", "Watchman", human, watch),
            Person("44-m", "Wanderer", human, folk),
            Person("45-m", "Merchant", human, folk, npcClass: FundamentalType.Trader),
            Person("46-m", "Overseer", human, folk, npcClass: FundamentalType.Slaver),
            Squad("30-m", "Feasters", folk, cannibalPatrol),
            Squad("31-m", "Shippers", folk, shipping),
            Squad("32-m", "Drinkers", folk, bar),
            Squad("33-m", "Pit crew", null, bar)]);
        var db = new GameDatabase();
        db.Apply(file, "mod.mod");
        return db;
    }

    /// <summary>
    /// A FACTION of one fundamental type.
    /// </summary>
    static FcsRecord Faction(string id, string name, FundamentalType type)
    {
        var record = Rec(id, FcsRecordType.Faction, name);
        record.Ints["fundamental type"] = (int)type;
        return record;
    }

    /// <summary>
    /// An AI_PACKAGE of one signal.
    /// </summary>
    static FcsRecord Package(string id, string name, int signal)
    {
        var record = Rec(id, FcsRecordType.AiPackage, name);
        record.Ints["signal func"] = signal;
        return record;
    }

    /// <summary>
    /// A CHARACTER of a race and faction, of NPC class Military unless named.
    /// </summary>
    static FcsRecord Person(string id, string name, FcsRecord race, FcsRecord faction, FundamentalType npcClass = FundamentalType.Military)
    {
        var record = Rec(id, FcsRecordType.Character, name);
        record.References["race"] = [Ref(race.StringId)];
        record.References["faction"] = [Ref(faction.StringId)];
        record.Ints["NPC class"] = (int)npcClass;
        return record;
    }

    /// <summary>
    /// A SQUAD_TEMPLATE of a faction (or none) running one AI package.
    /// </summary>
    static FcsRecord Squad(string id, string name, FcsRecord? faction, FcsRecord package)
    {
        var record = Rec(id, FcsRecordType.SquadTemplate, name);
        if (faction is not null) record.References["faction"] = [Ref(faction.StringId)];
        record.References["AI packages"] = [Ref(package.StringId)];
        return record;
    }

    #endregion

    #region Rules

    [Theory]
    [InlineData("40-m", null, Category.Robot)]
    [InlineData("41-m", null, Category.Hive)]
    [InlineData("42-m", null, Category.Bandit)]
    [InlineData("43-m", null, Category.Law)]
    [InlineData("44-m", null, Category.Neutral)]
    [InlineData("45-m", null, Category.Civilian)]
    [InlineData("46-m", null, Category.Slaver)]
    [InlineData("44-m", "30-m", Category.Cannibal)]
    [InlineData("44-m", "31-m", Category.Slaver)]
    [InlineData("44-m", "32-m", Category.Neutral)]
    public void Each_person_is_sorted_by_the_first_rule_that_matches(string character, string? squad, Category category)
    {
        Assert.Equal(category, new Classifier(World()).Of(character, squad));
    }

    [Fact]
    public void Race_comes_before_squad_and_faction()
    {
        var classifier = new Classifier(World());

        Assert.Equal(Category.Robot, classifier.Of("40-m", "30-m"));
        Assert.Equal(Category.Hive, classifier.Of("41-m", "31-m"));
    }

    [Fact]
    public void The_race_a_character_has_in_the_world_comes_before_its_records_race_and_its_faction()
    {
        var classifier = new Classifier(World());

        Assert.Equal(Category.Robot, classifier.Of("42-m", "30-m", "1-m"));
        Assert.Equal(Category.Hive, classifier.Of("42-m", null, "2-m"));
        Assert.Equal(Category.Bandit, classifier.Of("42-m", null, "4-m"));
        Assert.Equal(Category.Bandit, classifier.Of("42-m", null));
    }

    [Fact]
    public void A_character_whose_record_names_no_race_is_a_robot_when_it_has_a_robot_race()
    {
        var db = World();
        var file = new FcsFile();
        var skeleton = Rec("50-m", FcsRecordType.Character, "Scorched One");
        skeleton.References["faction"] = [Ref("10-m")];
        file.Records.Add(skeleton);
        db.Apply(file, "uwe.mod");
        var classifier = new Classifier(db);

        Assert.Equal(Category.Bandit, classifier.Of("50-m", null));
        Assert.Equal(Category.Robot, classifier.Of("50-m", null, "1-m"));
    }

    [Fact]
    public void A_squad_without_a_faction_takes_the_faction_that_lists_it_over_its_members()
    {
        var classifier = new Classifier(World());

        Assert.Equal(Category.Neutral, classifier.Of("42-m", "33-m"));
        Assert.Equal(Category.Bandit, classifier.Of("42-m", null));
    }

    [Fact]
    public void An_unknown_character_is_neutral()
    {
        Assert.Equal(Category.Neutral, new Classifier(World()).Of("99-nowhere", null));
    }

    [Fact]
    public void The_report_lists_each_faction_with_people_and_their_categories()
    {
        var rows = new Classifier(World()).FactionReport();

        Assert.Contains("Red Knives: Bandit 1, Robot 1", rows);
        Assert.Contains("Dune Watch: Law 1", rows);
        Assert.DoesNotContain(rows, r => r.StartsWith("Pit Lords"));
    }

    [Fact]
    public void Every_category_but_the_robot_has_its_own_offer()
    {
        var spoken = Enum.GetValues<Category>().Where(c => c != Category.Robot);

        Assert.All(spoken, c => Assert.True(Lines.Offers.ContainsKey(c), $"{c} has no offer"));
    }

    #endregion
}
