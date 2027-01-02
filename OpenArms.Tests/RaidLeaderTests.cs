using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Warden;

namespace OpenArms.Tests;

/// <summary>
/// The named raid leaders (docs/open-arms.md "Raid leaders"): the Dust Prince's records made from the Dust King's, his lines, and the book's note
/// that a standing's leader came.
/// </summary>
public sealed class RaidLeaderTests
{
    #region Game

    /// <summary>
    /// The Dust Prince.
    /// </summary>
    static readonly RaidLeader Prince = RaidLeaders.DustPrince;

    /// <summary>
    /// A record.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// A line saying <paramref name="text"/>, followed by <paramref name="next"/>.
    /// </summary>
    static FcsRecord Line(string id, string text, params string[] next)
    {
        var line = Rec(id, FcsRecordType.DialogueLine, "DIALOGUE_LINE");
        line.Strings["text0"] = text;
        line.References["effects"] = [new FcsReference("90-base", 0, 0, 0)];
        if (next.Length > 0) line.References["lines"] = [.. next.Select(n => new FcsReference(n, 0, 0, 0))];
        return line;
    }

    /// <summary>
    /// A dialogue opening with <paramref name="first"/>.
    /// </summary>
    static FcsRecord Dialogue(string id, string name, string first)
    {
        var dialogue = Rec(id, FcsRecordType.Dialogue, name);
        dialogue.References["conditions"] = [new FcsReference("91-base", 1, 0, 0)];
        dialogue.References["lines"] = [new FcsReference(first, 0, 0, 0)];
        return dialogue;
    }

    /// <summary>
    /// The Dust Bandits, the Dust King with his package, his raiders, the standard assault and the bandit squad. His package holds a generic
    /// dialogue, two he has words for (one of two lines), one whose lines he lacks words for (it gained a line from another mod) and his tower line.
    /// </summary>
    static GameDatabase Game()
    {
        var king = Rec(RaidLeaders.DustKing, FcsRecordType.Character, "Dust King");
        king.Bools["unique"] = true;
        king.Ints["combat stats"] = 45;
        king.References["dialogue package"] = [new FcsReference("13527-Escapes.mod", 0, 0, 0), new FcsReference(RaidLeaders.DustKingPackage, 0, 0, 0)];

        var raiders = Rec(RaidLeaders.DustKingRaiders, FcsRecordType.SquadTemplate, "Dust bandit raiders 01");
        raiders.References["leader"] = [new FcsReference(RaidLeaders.DustKing, 1, 100, 0)];
        raiders.References["squad"] = [new FcsReference("510-gamedata.base", 15, 20, 0)];

        var package = Rec(RaidLeaders.DustKingPackage, FcsRecordType.DialoguePackage, "Dust King");
        package.References["inheritsFrom"] = [new FcsReference("3137-gamedata.base", 0, 0, 0)];
        package.References["dialogs"] =
        [
            new FcsReference("13467-Escapes.mod", 8, 0, 0), new FcsReference("45194-Dialogue.mod", 28, 0, 0),
            new FcsReference("45205-Dialogue.mod", 32, 0, 0), new FcsReference("45219-Dialogue.mod", 15, 0, 0),
            new FcsReference("45497-Dialogue.mod", 9, 0, 0),
        ];

        var file = new FcsFile();
        file.Records.AddRange([
            Rec(RaidLeaders.DustBandits, FcsRecordType.Faction, "Dust Bandits"), king, raiders, package,
            Rec(RaidLeaders.StandardAssault, FcsRecordType.FactionCampaign, "BASE- standard assault AI"),
            Rec(RaidLeaders.DustBanditSquad, FcsRecordType.SquadTemplate, "Dust Bandit squad"),
            Dialogue("13467-Escapes.mod", "steal from bandit normal", "1-base"), Line("1-base", "Thief!"),
            Dialogue("45194-Dialogue.mod", "Interrupted dust king", "45195-Dialogue.mod"),
            Line("45195-Dialogue.mod", "Don't mess with the Dust King!", "45196-Dialogue.mod"), Line("45196-Dialogue.mod", "I'll stab you!"),
            Dialogue("45205-Dialogue.mod", "Dust King loots sword", "45206-Dialogue.mod"), Line("45206-Dialogue.mod", "Gimme your sword!"),
            Dialogue("45219-Dialogue.mod", "Defeat squad dust king", "45220-Dialogue.mod"), Line("45220-Dialogue.mod", "You can't beat me!", "2-base"),
            Line("2-base", "Another mod's line"),
            Dialogue("45497-Dialogue.mod", "Dust king shoo", "45498-Dialogue.mod"), Line("45498-Dialogue.mod", "How'd you find my tower?"),
        ]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// The game with the leaders' records applied; the Dust King given the prisoner conversation when <paramref name="attached"/>.
    /// </summary>
    static GameDatabase WithLeaders(GameDatabase db, bool attached = true)
    {
        var file = new FcsFile();
        file.Records.AddRange(LeaderRecords.Build(db, attached ? new HashSet<string> { RaidLeaders.DustKing } : []));
        db.Apply(file, PrisonerDialogue.FileName);
        return db;
    }

    /// <summary>
    /// A record's links in <paramref name="list"/>.
    /// </summary>
    static List<string> Links(GameRecord record, string list) => [.. record.GetReferences(list).Select(r => r.TargetStringId)];

    #endregion

    #region Records

    [Fact]
    public void The_Dust_Prince_is_a_unique_copy_of_his_father_under_his_own_name_and_fixed_ids()
    {
        var db = WithLeaders(Game());

        var prince = db.Find(Prince.Character)!;
        Assert.Equal("6000-OpenArms.mod", Prince.Character);
        Assert.Equal(("Dust Prince", FcsRecordType.Character, true, 45), (prince.Name, prince.Type, prince.GetBool("unique"), prince.GetInt("combat stats")));
        Assert.Equal(["13527-Escapes.mod", Prince.Package, PrisonerDialogue.Package], Links(prince, "dialogue package"));
    }

    [Fact]
    public void He_gets_the_prisoner_conversation_only_where_his_father_does()
    {
        var prince = WithLeaders(Game(), attached: false).Find(Prince.Character)!;

        Assert.DoesNotContain(PrisonerDialogue.Package, Links(prince, "dialogue package"));
    }

    [Fact]
    public void His_band_is_his_fathers_raiding_party_with_him_at_its_head()
    {
        var band = WithLeaders(Game()).Find(Prince.Band)!;

        Assert.Equal(FcsRecordType.SquadTemplate, band.Type);
        Assert.Equal((Prince.Character, 1, 100), band.GetReferences("leader").Select(l => (l.TargetStringId, l.Values.Value0, l.Values.Value1)).Single());
        Assert.Equal(["510-gamedata.base"], Links(band, "squad"));
    }

    [Fact]
    public void His_raid_is_a_hostile_assault_he_leads_that_the_faction_never_rolls_by_itself()
    {
        var raid = WithLeaders(Game()).Find(Prince.Raid)!;

        Assert.Equal(FcsRecordType.FactionCampaign, raid.Type);
        Assert.True(raid.GetBool("is hostile"));
        Assert.False(raid.GetBool("territorial triggers"));
        Assert.Equal(0, raid.GetFloat("chance per day"));
        Assert.Equal((0, 30), (raid.GetInt("key"), raid.GetInt("num forces")));
        Assert.Equal([RaidLeaders.StandardAssault], Links(raid, "inherits from"));
        Assert.Equal([Prince.Character], Links(raid, "special leader"));
        Assert.Equal([Prince.Band, RaidLeaders.DustBanditSquad], Links(raid, "squads to use"));
        Assert.Equal([Prince.Announcement], Links(raid, "dialog announcement"));
        Assert.Empty(raid.GetReferences("world state"));
        Assert.Empty(raid.GetReferences("victory trigger"));
    }

    [Fact]
    public void His_speech_gives_every_line_in_order_with_his_band_shouting_after_the_first()
    {
        var db = WithLeaders(Game());

        var said = new List<(int Speaker, string Text)>();
        for (var next = Links(db.Find(Prince.Announcement)!, "lines").SingleOrDefault(); next is not null;)
        {
            var line = db.Find(next)!;
            said.Add((line.GetInt("speaker"), line.GetString("text0")));
            next = Links(line, "lines").SingleOrDefault();
        }

        Assert.Equal(Prince.Announce.Length + 1, said.Count);
        Assert.Equal((0, Prince.Announce[0][0]), said[0]);
        Assert.Equal((3, Prince.Crowd[0]), said[1]);
        Assert.Equal((0, Prince.Announce[^1][0]), said[^1]);
    }

    [Fact]
    public void His_package_says_his_fathers_lines_in_his_own_words_and_leaves_out_what_does_not_fit()
    {
        var db = WithLeaders(Game());

        var dialogs = db.Find(Prince.Package)!.GetReferences("dialogs").ToList();
        Assert.Equal([8, 28, 32], dialogs.Select(d => d.Values.Value0));
        Assert.Equal("13467-Escapes.mod", dialogs[0].TargetStringId);

        var interrupted = db.Find(dialogs[1].TargetStringId)!;
        Assert.EndsWith(PrisonerDialogue.FileName, interrupted.StringId);
        Assert.Equal(["91-base"], Links(interrupted, "conditions"));
        var first = db.Find(Links(interrupted, "lines").Single())!;
        var second = db.Find(Links(first, "lines").Single())!;
        Assert.Equal<string>(Prince.Retexts["45194-Dialogue.mod"]["45195-Dialogue.mod"], [first.GetString("text0"), first.GetString("text1")]);
        Assert.Equal(["90-base"], Links(first, "effects"));
        Assert.Equal(Prince.Retexts["45194-Dialogue.mod"]["45196-Dialogue.mod"][2], second.GetString("text2"));
        Assert.Equal("", second.GetString("text3"));
    }

    [Fact]
    public void A_leader_whose_source_records_are_gone_is_left_out()
    {
        var db = new GameDatabase();

        Assert.Empty(LeaderRecords.Build(db, new HashSet<string>()));
        Assert.False(LeaderRecords.Usable(db, Prince));
    }

    [Fact]
    public void Every_leader_has_a_block_of_its_own_and_fits_in_it()
    {
        Assert.Equal(RaidLeaders.All.Length, RaidLeaders.All.Select(l => l.Block).Distinct().Count());
        foreach (var leader in RaidLeaders.All)
        {
            Assert.Equal(0, (leader.Block - RaidLeaders.FirstBlock) % 100);
            int lines = leader.Announce.Length + 1 + leader.Retexts.Sum(d => d.Value.Count + 1);
            Assert.True(RaidLeader.LineStart + lines <= 100, leader.Key);
            Assert.Same(leader, RaidLeaders.Of(leader.Faction));
        }
    }

    [Fact]
    public void Leader_lines_keep_the_punctuation_rule() =>
        Assert.All(RaidLeaders.Lines().Append(Prince.Coming), line => Assert.DoesNotMatch("[-;\u2013\u2014]", line));

    #endregion

    #region Book

    [Fact]
    public void A_top_tier_standing_awaits_its_leader_until_he_comes_and_a_save_keeps_that()
    {
        var book = new WardenBook();
        book.Earn(2, 5, 20000);
        for (int i = 0; i < WardenRules.TopTier; i++) book.Open(2, 5);
        book.Earn(2, 6, 100);

        Assert.Equal([(2, 5)], book.AwaitingLeader());
        book.MeetLeader(2, 5);
        Assert.Empty(book.AwaitingLeader());

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var loaded = new WardenBook();
        loaded.Read(stream);
        Assert.True(loaded.Find(2, 5)!.LeaderMet);
        Assert.False(loaded.Find(2, 6)!.LeaderMet);
    }

    [Fact]
    public void A_save_from_before_the_leaders_loads_with_its_leaders_still_to_come()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(1);
            w.Write(1);
            w.Write(2);
            w.Write(5);
            w.Write(20000.0);
            w.Write(WardenRules.TopTier);
            w.Write(double.NegativeInfinity);
            w.Write(false);
        }
        stream.Position = 0;

        var book = new WardenBook();
        book.Read(stream);

        Assert.Equal(WardenRules.TopTier, book.TierOf(2, 5));
        Assert.Equal([(2, 5)], book.AwaitingLeader());
    }

    #endregion
}
