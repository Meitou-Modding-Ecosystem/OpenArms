using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Warden;

namespace OpenArms.Tests;

public class GenericLeaderTests
{
    const string Faction = "9001-test.mod", Assault = "9002-test.mod", Parent = "9003-test.mod", Squad = "9004-test.mod", Boss = "9005-test.mod",
        Grunt = "9006-test.mod", Lonely = "9007-test.mod";

    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// A faction whose first campaign is a town assault by inheritance, its squad a boss and grunts; another faction with no campaign.
    /// </summary>
    static GameDatabase Game()
    {
        var faction = Rec(Faction, FcsRecordType.Faction, "Test Kingdom");
        faction.References["campaigns"] = [new FcsReference(Assault, 0, 0, 0)];
        var parent = Rec(Parent, FcsRecordType.FactionCampaign, "base assault");
        parent.Ints["key"] = 0;
        var assault = Rec(Assault, FcsRecordType.FactionCampaign, "Test assault");
        assault.References["inherits from"] = [new FcsReference(Parent, 0, 0, 0)];
        assault.References["squads to use"] = [new FcsReference(Squad, 100, 0, 0)];
        var squad = Rec(Squad, FcsRecordType.SquadTemplate, "Test squad");
        squad.References["leader"] = [new FcsReference(Boss, 1, 100, 0)];
        squad.References["squad"] = [new FcsReference(Grunt, 4, 6, 0)];

        var file = new FcsFile();
        file.Records.AddRange([
            faction, parent, assault, squad, Rec(Boss, FcsRecordType.Character, "Boss"), Rec(Grunt, FcsRecordType.Character, "Grunt"),
            Rec(Lonely, FcsRecordType.Faction, "Nobody"), Rec(RaidLeaders.DustBandits, FcsRecordType.Faction, "Dust Bandits"),
        ]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    [Fact]
    public void Each_faction_with_a_town_assault_gets_a_first_reckoning_made_from_its_own_squad()
    {
        var made = GenericLeaders.Find(Game());

        var leader = Assert.Single(made);
        Assert.Equal((Faction, Boss, Squad, 0), (leader.Faction, leader.From, leader.FromBand, leader.Tier));
        Assert.Equal(Grunt, Assert.Single(leader.Recruits!).Character);
        Assert.Equal((6, 10), (leader.Recruits![0].Min, leader.Recruits[0].Max));
    }

    [Fact]
    public void A_faction_with_a_named_first_leader_gets_no_generic_one() =>
        Assert.DoesNotContain(GenericLeaders.Find(Game()), l => l.Faction == RaidLeaders.DustBandits);

    [Fact]
    public void Three_elites_talk_and_then_attack()
    {
        var leader = GenericLeaders.For(Faction, Boss, Squad, Grunt);

        Assert.Equal(2, leader.Fellows.Length);
        Assert.False(leader.Unique);
        Assert.NotNull(leader.Arrival);
        Assert.Equal([0, 1, 2], leader.Arrival!.Talk.Select(t => t.Speaker).Distinct().Order());
        Assert.True(RaidLeader.FellowStart + leader.Fellows.Length <= RaidLeader.ScaledBandAt);
    }

    [Fact]
    public void A_factions_block_depends_on_its_id_alone_and_lies_past_the_named_leaders()
    {
        int block = GenericLeaders.BlockOf(Faction);

        Assert.Equal(block, GenericLeaders.BlockOf(Faction));
        Assert.Equal(0, block % 100);
        Assert.InRange(block, GenericLeaders.FirstBlock, GenericLeaders.FirstBlock + GenericLeaders.Slots * 100 - 100);
        Assert.All(RaidLeaders.All, l => Assert.True(l.Block < GenericLeaders.FirstBlock));
    }

    [Fact]
    public void Its_records_are_made_and_are_not_unique()
    {
        var db = Game();
        var records = LeaderRecords.Build(db, new HashSet<string>());
        var leader = GenericLeaders.For(Faction, Boss, Squad, Grunt);

        var captain = Assert.Single(records, r => r.StringId == leader.Character);
        Assert.False(captain.Bools["unique"]);
        Assert.Contains(records, r => r.StringId == leader.Raid);
        Assert.Contains(records, r => r.StringId == leader.ScaledBand);
    }
}
