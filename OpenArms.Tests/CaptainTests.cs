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
