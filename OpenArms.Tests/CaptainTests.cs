using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Warden;

namespace OpenArms.Tests;

/// <summary>
/// The hunt captains (docs/open-arms.md "Hunt captains"): the first reckoning of every faction with no named leader at tier 0.
/// </summary>
public sealed class CaptainTests
{
    /// <summary>
    /// The Hungry Bandits with a town assault, the Dust Bandits (Moe leads their first reckoning), the Drifters with no assault, and the Skin
    /// Bandits whose assault's squads hold no character.
    /// </summary>
    const string Hungry = "9-base", Drifters = "10-base", Skins = "11-base", Assault = "20-base", Squad = "21-base", Boss = "22-base",
        Bandit = "23-base", Dog = "24-base", Empty = "25-base", SkinAssault = "26-base";

    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    static FcsRecord Faction(string id, string name, params string[] campaigns)
    {
        var f = Rec(id, FcsRecordType.Faction, name);
        if (campaigns.Length > 0) f.References["campaigns"] = [.. campaigns.Select(c => new FcsReference(c, 0, 0, 0))];
        return f;
    }

    static FcsRecord Campaign(string id, int key, params string[] squads)
    {
        var c = Rec(id, FcsRecordType.FactionCampaign, id);
        c.Ints["key"] = key;
        c.References["squads to use"] = [.. squads.Select(s => new FcsReference(s, 100, 0, 0))];
        return c;
    }

    static GameDatabase Game()
    {
        var squad = Rec(Squad, FcsRecordType.SquadTemplate, "Hungry bandit raiders");
        squad.References["leader"] = [new FcsReference(Boss, 1, 100, 0)];
        squad.References["squad"] = [new FcsReference(Dog, 2, 2, 0), new FcsReference(Bandit, 10, 15, 0)];
        var empty = Rec(Empty, FcsRecordType.SquadTemplate, "Skin squad");
        empty.References["squad"] = [new FcsReference(Dog, 2, 2, 0)];

        var file = new FcsFile();
        file.Records.AddRange([
            Faction(Hungry, "Hungry Bandits", "19-base", Assault), Faction(RaidLeaders.DustBandits, "Dust Bandits", Assault), Faction(Drifters, "Drifters"),
            Faction(Skins, "Skin Bandits", SkinAssault), Campaign("19-base", 3, Squad), Campaign(Assault, 0, Squad), Campaign(SkinAssault, 0, Empty),
            squad, empty, Rec(Boss, FcsRecordType.Character, "Hungry boss"), Rec(Bandit, FcsRecordType.Character, "Hungry bandit"),
            Rec(Dog, FcsRecordType.AnimalCharacter, "Bonedog"), Rec(RaidLeaders.DustBandit, FcsRecordType.Character, "Dust bandit"),
            Rec(RaidLeaders.DustKingRaiders, FcsRecordType.SquadTemplate, "Dust bandit raiders"),
        ]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    [Fact]
    public void Only_a_faction_with_a_town_assault_squad_and_no_named_first_leader_gets_captains()
    {
        var made = Captains.Make(Game());

        var captains = Assert.Single(made);
        Assert.Equal((Captains.KeyPrefix + Hungry, Hungry, 0), (captains.Key, captains.Faction, captains.Tier));
        Assert.Equal((Boss, Squad), (captains.From, captains.FromBand));
        Assert.Equal([(Bandit, 6, 10)], captains.Recruits!.Select(r => (r.Character, r.Min, r.Max)));
        Assert.True(Captains.Are(captains));
        Assert.False(Captains.Are(RaidLeaders.DustKingsServants));
        Assert.Equal(["hunt captains, Hungry Bandits (9-base): captains Hungry boss (22-base) from Hungry bandit raiders (21-base), recruits Hungry bandit (23-base)"],
            Captains.Picks(Game(), made));
    }

    static FcsRecord Man(string id, string name, int combat, bool unique = false)
    {
        var c = Rec(id, FcsRecordType.Character, name);
        c.Ints["combat stats"] = combat;
        if (unique) c.Bools["unique"] = true;
        return c;
    }

    static FcsRecord SquadOf(string id, string? leader, params string[] members)
    {
        var squad = Rec(id, FcsRecordType.SquadTemplate, id);
        if (leader is not null) squad.References["leader"] = [new FcsReference(leader, 1, 100, 0)];
        squad.References["squad"] = [.. members.Select(m => new FcsReference(m, 4, 6, 0))];
        return squad;
    }

    static CaptainSource? SourceIn(params FcsRecord[] records)
    {
        var file = new FcsFile();
        file.Records.AddRange(records);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return Captains.Source(db, db.Find("1-base")!);
    }

    [Fact]
    public void The_captains_are_the_strongest_of_every_assault_squad_and_the_recruits_the_weakest()
    {
        var source = SourceIn(
            Faction("1-base", "Cityfolk", "2-base", "3-base"), Campaign("2-base", 0, "4-base"), Campaign("3-base", 0, "5-base"),
            SquadOf("4-base", "10-base", "10-base"), SquadOf("5-base", "12-base", "11-base", "13-base"),
            Man("10-base", "Elite hunter", 40), Man("11-base", "Samurai", 55), Man("12-base", "Lord", 90, unique: true), Man("13-base", "Guard", 20));

        Assert.Equal(new CaptainSource("5-base", "11-base", "13-base"), source);
    }

    [Fact]
    public void Only_the_hungry_bandits_send_captains_without_a_town_assault()
    {
        FcsRecord[] Game(string faction) =>
        [
            Faction(faction, "Hungry", "2-base"), Campaign("2-base", 3, "4-base"), SquadOf("4-base", null, "10-base", "11-base"),
            Man("10-base", "Starving bandit", 5), Man("11-base", "Hungry chief", 30),
        ];

        Assert.Null(SourceIn(Game("1-base")));
        var file = new FcsFile();
        file.Records.AddRange(Game("1305-gamedata.base"));
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        Assert.Equal(new CaptainSource("4-base", "11-base", "10-base"), Captains.Source(db, db.Find("1305-gamedata.base")!));

        var squad = SquadOf("4-base", "10-base", "11-base");
        squad.References["faction"] = [new FcsReference("1305-gamedata.base", 0, 0, 0)];
        file = new FcsFile();
        file.Records.AddRange([Faction("1305-gamedata.base", "Hungry"), squad, Man("10-base", "Chief", 30), Man("11-base", "Bandit", 10)]);
        db = new GameDatabase();
        db.Apply(file, "base.mod");
        Assert.Equal(new CaptainSource("4-base", "10-base", "11-base"), Captains.Source(db, db.Find("1305-gamedata.base")!));
        Assert.Null(SourceIn(Faction("1-base", "Loners"), squad, Man("10-base", "Chief", 30)));
    }

    [Fact]
    public void Another_factions_character_in_the_squads_is_passed_over()
    {
        var pacifier = Man("12-base", "Pacifier", 1);
        pacifier.References["faction"] = [new FcsReference("9-base", 0, 0, 0)];
        var own = Man("13-base", "Thug", 10);
        own.References["faction"] = [new FcsReference("1-base", 0, 0, 0)];

        var source = SourceIn(Faction("1-base", "Thugs", "2-base"), Campaign("2-base", 0, "4-base"), SquadOf("4-base", "10-base", "12-base", "13-base"),
            Man("10-base", "Boss", 40), pacifier, own);

        Assert.Equal(new CaptainSource("4-base", "10-base", "13-base"), source);
    }

    [Fact]
    public void A_stats_record_ranks_a_character_over_its_combat_stats()
    {
        var file = new FcsFile();
        var strong = Man("10-base", "Drone", 0);
        strong.References["stats"] = [new FcsReference("20-base", 0, 100, 0)];
        var stats = Rec("20-base", FcsRecordType.Stats, "Drone stats");
        foreach (string field in new[] { "strength", "attack", "defence", "toughness2", "dexterity", "katana", "sabres", "blunt", "heavy weapons", "hackers", "poles", "dodge" })
            stats.Floats[field] = 80;
        file.Records.AddRange([strong, stats, Man("11-base", "Soldier", 30), Man("12-base", "Farmer", 5)]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");

        Assert.True(Captains.Rank(db, "10-base") > Captains.Rank(db, "11-base"));
        Assert.True(Captains.Rank(db, "11-base") > Captains.Rank(db, "12-base"));
        Assert.Equal(0, Captains.Rank(db, "99-base"));
    }

    [Fact]
    public void A_factions_block_comes_from_its_record_id_alone()
    {
        int slot = Captains.Slot(Hungry);

        Assert.Equal(slot, Captains.Slot(Hungry));
        Assert.InRange(slot, 0, Captains.Slots - 1);
        Assert.Equal(Captains.FirstBlock + slot * Captains.BlockSize, Assert.Single(Captains.Make(Game())).Block);
        Assert.True(Captains.FirstBlock > RaidLeaders.FirstBlock + 100 * RaidLeaders.All.Length && Captains.FirstBlock > Heralds.Block + 100);
    }

    [Fact]
    public void Their_records_are_three_unique_captains_their_band_and_their_raid()
    {
        var db = Game();
        var file = new FcsFile();
        file.Records.AddRange(LeaderRecords.Build(db, new HashSet<string>()));
        db.Apply(file, PrisonerDialogue.FileName);
        var captains = Captains.Make(db).Single();

        Assert.Equal(["Hunt Captain", "Tracker", "Enforcer"], Enumerable.Range(0, 3).Select(i => db.Find(captains.ManId(i))!.Name));
        Assert.All(Enumerable.Range(0, 3), i => Assert.True(db.Find(captains.ManId(i))!.GetBool("unique")));

        var band = db.Find(captains.Band)!;
        Assert.Equal(captains.Character, band.GetReferences("leader").Single().TargetStringId);
        Assert.Equal([(captains.FellowId(0), 1, 1), (captains.FellowId(1), 1, 1), (Bandit, 6, 10)],
            band.GetReferences("squad").Select(r => (r.TargetStringId, r.Values.Value0, r.Values.Value1)));
        Assert.NotNull(db.Find(captains.ScaledBand));

        var raid = db.Find(captains.Raid)!;
        Assert.Equal([captains.Character], raid.GetReferences("special leader").Select(r => r.TargetStringId));
        Assert.Equal([captains.Band], raid.GetReferences("squads to use").Select(r => r.TargetStringId));
        Assert.Null(db.Find(captains.Announcement));
    }

    [Fact]
    public void They_come_on_stage_with_a_runner_and_a_talk_among_all_three()
    {
        var captains = Captains.For(Hungry, Captains.FirstBlock, new CaptainSource(Squad, Boss, Bandit));

        Assert.NotNull(captains.Arrival);
        Assert.Equal([0, 1, 2], captains.Arrival!.Talk.Select(t => t.Speaker).Distinct().Order());
        Assert.All(Captains.Lines(), l => Assert.DoesNotMatch("[-;]", l));
        Assert.Subset(RaidLeaders.Lines().ToHashSet(), Captains.Lines().ToHashSet());
    }
}
