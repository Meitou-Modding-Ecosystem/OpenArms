using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The gear of slavery (docs/open-arms.md "Enslaving and gear"): leg irons, graded cages and poles and the travel pole, made from another mod's
/// records; and what becomes of a slave let out of its cage.
/// </summary>
public sealed class SlaveGearTests
{
    #region Data

    /// <summary>
    /// The shackles, a cage, a pole, a cage no research enables, the research and the vendor list.
    /// </summary>
    const string Shackles = "1-base", Cage = "10-base", Pole = "11-base", Locked = "12-base", Research = "20-base", Vendor = "30-base";

    /// <summary>
    /// A new record, as a data file adds one.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// A game, as another mod's records: prisoner shackles and faulty ones, a cage and a pole a research enables, a cage nothing enables, a bed,
    /// and a vendor list selling the shackles.
    /// </summary>
    static GameDatabase Game()
    {
        var shackles = Rec(Shackles, FcsRecordType.Armour, "Prisoner Shackles");
        shackles.Bools["is locked"] = true;
        shackles.Ints["lock level"] = 20;
        shackles.Filenames["mesh"] = "shackles.mesh";
        var faulty = Rec("2-base", FcsRecordType.Armour, "Faulty Shackles");
        faulty.Bools["is locked"] = true;

        var cageFunction = Rec("5-base", FcsRecordType.BuildingFunctionality, "cage");
        cageFunction.Ints["function"] = 8;
        var bedFunction = Rec("6-base", FcsRecordType.BuildingFunctionality, "bed");
        bedFunction.Ints["function"] = 3;

        var file = new FcsFile();
        file.Records.AddRange([shackles, faulty, cageFunction, bedFunction,
            Building(Cage, "Prisoner Cage", cageFunction.StringId), Building(Pole, "Prisoner Pole", cageFunction.StringId),
            Building(Locked, "Unique Cage", cageFunction.StringId), Building("13-base", "Bed", bedFunction.StringId),
            ResearchRecord(Cage, Pole, "13-base"), VendorRecord()]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// A BUILDING with a functionality, a lock bonus, hardness and a cost.
    /// </summary>
    static FcsRecord Building(string id, string name, string function)
    {
        var record = Rec(id, FcsRecordType.Building, name);
        record.References["functionality"] = [new FcsReference(function, 0, 0, 0)];
        record.Ints["lock level bonus"] = 50;
        record.Floats["hardness"] = 20;
        record.Ints["build materials"] = 10;
        record.References["construction"] = [new FcsReference("40-base", 4, 0, 0)];
        return record;
    }

    /// <summary>
    /// The RESEARCH enabling the cage, the pole and the bed.
    /// </summary>
    static FcsRecord ResearchRecord(params string[] buildings)
    {
        var record = Rec(Research, FcsRecordType.Research, "Prisoners");
        record.References["enable buildings"] = [.. buildings.Select(b => new FcsReference(b, 0, 0, 0))];
        return record;
    }

    /// <summary>
    /// A VENDOR_LIST with the shackles among its items.
    /// </summary>
    static FcsRecord VendorRecord()
    {
        var record = Rec(Vendor, FcsRecordType.VendorList, "Slaver goods");
        record.References["items"] = [new FcsReference("41-base", 10, 1, 0), new FcsReference(Shackles, 30, 2, 0)];
        return record;
    }

    /// <summary>
    /// The game with the gear applied.
    /// </summary>
    static GameDatabase WithGear(GameDatabase db)
    {
        var file = new FcsFile();
        file.Records.AddRange(SlaveGear.Build(db));
        db.Apply(file, PrisonerDialogue.FileName);
        return db;
    }

    /// <summary>
    /// The records of a type Open Arms added.
    /// </summary>
    static List<GameRecord> Added(GameDatabase db, FcsRecordType type) =>
        [.. db.OfType(type).Where(r => r.StringId.EndsWith(PrisonerDialogue.FileName, StringComparison.Ordinal))];

    #endregion

    #region Gear

    [Fact]
    public void The_shackles_are_copied_into_four_grades_of_leg_irons()
    {
        var db = WithGear(Game());

        var irons = Added(db, FcsRecordType.Armour);

        Assert.Equal(SlaveGear.Irons.Select(g => g.Name), irons.Select(i => i.Name));
        Assert.All(irons, i => Assert.Equal(("shackles.mesh", true), (i.GetPath("mesh"), i.GetBool("is locked"))));
        Assert.Equal(SlaveGear.Irons.Select(g => (g.LockLevel, g.Hardness)), irons.Select(i => (i.GetInt("lock level"), i.GetFloat("hardness"))));
    }

    [Fact]
    public void Every_vendor_selling_the_shackles_sells_the_irons_at_the_same_terms()
    {
        var db = WithGear(Game());

        var items = db.Find(Vendor)!.GetReferences("items");

        var irons = Added(db, FcsRecordType.Armour).Select(i => i.StringId).ToHashSet();
        var sold = items.Where(i => irons.Contains(i.TargetStringId)).ToList();
        Assert.Equal(4, sold.Count);
        Assert.All(sold, i => Assert.Equal(new ReferenceValues(30, 2, 0), i.Values));
        Assert.Contains(items, i => i.TargetStringId == Shackles);
    }

    [Fact]
    public void Each_buildable_cage_gets_three_grades_in_its_build_group_unlocked_by_the_same_research()
    {
        var db = WithGear(Game());

        var cages = Added(db, FcsRecordType.Building).Where(b => b.Name.EndsWith("Prisoner Cage", StringComparison.Ordinal)).ToList();

        Assert.Equal(["Crude Prisoner Cage", "Reinforced Prisoner Cage", "Iron Prisoner Cage"], cages.Select(c => c.Name));
        Assert.All(cages, c => Assert.Equal("Prisoner Cage", c.GetString("building group")));
        Assert.Equal([10, 65, 75], cages.Select(c => c.GetInt("lock level bonus")));
        Assert.Equal([10f, 30f, 50f], cages.Select(c => c.GetFloat("hardness")));
        Assert.Equal([(5, 2), (15, 6), (25, 10)], cages.Select(c => (c.GetInt("build materials"), c.GetReferences("construction")[0].Values.Value0)));

        var enabled = db.Find(Research)!.GetReferences("enable buildings").Select(r => r.TargetStringId).ToList();
        Assert.All(cages, c => Assert.Contains(c.StringId, enabled));
    }

    [Fact]
    public void One_travel_pole_costs_one_building_material_and_is_as_weak_as_a_crude_one()
    {
        var db = WithGear(Game());

        var travel = Assert.Single(Added(db, FcsRecordType.Building), b => b.Name == SlaveGear.TravelPole);

        Assert.Equal((1, 0, 10, 10f), (travel.GetInt("build materials"), travel.ReferenceCount("construction"), travel.GetInt("lock level bonus"),
            travel.GetFloat("hardness")));
        Assert.Contains(travel.StringId, db.Find(Research)!.GetReferences("enable buildings").Select(r => r.TargetStringId));
    }

    [Fact]
    public void The_caravan_knows_the_travel_pole_and_no_other_cage()
    {
        var db = WithGear(Game());
        var travel = Added(db, FcsRecordType.Building).Single(b => b.Name == SlaveGear.TravelPole);
        var poles = new Overseeing.TravelPoles(db);

        Assert.True(poles.IsTravelPole(travel.StringId));
        Assert.False(poles.IsTravelPole(Pole));
        Assert.False(poles.IsTravelPole(Cage));
    }

    [Fact]
    public void A_cage_no_research_enables_and_a_building_that_is_no_cage_get_nothing()
    {
        var db = WithGear(Game());

        var names = Added(db, FcsRecordType.Building).Select(b => b.Name).ToList();

        Assert.Equal(7, names.Count);
        Assert.DoesNotContain(names, n => n.Contains("Unique", StringComparison.Ordinal) || n.Contains("Bed", StringComparison.Ordinal));
    }

    [Fact]
    public void A_second_pass_over_its_own_result_adds_nothing_new()
    {
        var db = WithGear(Game());
        int armour = db.OfType(FcsRecordType.Armour).Count(), buildings = db.OfType(FcsRecordType.Building).Count();

        WithGear(db);

        Assert.Equal((armour, buildings), (db.OfType(FcsRecordType.Armour).Count(), db.OfType(FcsRecordType.Building).Count()));
    }

    [Fact]
    public void A_game_without_shackles_or_cages_gets_no_gear()
    {
        Assert.Empty(SlaveGear.Build(new GameDatabase()));
    }

    #endregion

    #region Release

    [Theory]
    [InlineData(false, 1, true, true, ReleaseOutcome.LetOut)]
    [InlineData(false, 1, true, false, ReleaseOutcome.Freed)]
    [InlineData(false, 2, true, false, ReleaseOutcome.None)]
    [InlineData(false, 0, false, false, ReleaseOutcome.None)]
    [InlineData(false, 1, false, false, ReleaseOutcome.None)]
    [InlineData(true, 1, true, false, ReleaseOutcome.None)]
    public void A_slave_let_out_in_locked_irons_works_and_one_without_goes_free(bool player, byte state, bool owned, bool irons,
        ReleaseOutcome outcome)
    {
        Assert.Equal(outcome, SlaveRelease.Decide(player, state, owned, irons));
    }

    [Fact]
    public void A_freed_slave_has_ten_game_seconds_before_anyone_fights_it()
    {
        var starts = new HeadStarts();
        var freed = new CharacterId(3, 1);

        starts.Give(freed, 5);

        Assert.True(starts.Running(freed, 5 + 9 / World.SecondsPerGameHour));
        Assert.False(starts.Running(freed, 5 + 10 / World.SecondsPerGameHour));
        Assert.False(starts.Running(new CharacterId(4, 1), 5));
        starts.Expire(5 + 11 / World.SecondsPerGameHour);
        Assert.Equal(0, starts.Count);
    }

    [Theory]
    [InlineData(4, true, 7, 4)]
    [InlineData(4, false, 7, 7)]
    [InlineData(-1, false, 7, 7)]
    [InlineData(-1, false, -1, -1)]
    public void A_let_out_slave_keeps_a_led_master_or_takes_the_one_who_let_it_out(int current, bool led, int fallback, int master)
    {
        Assert.Equal(master, SlaveMasters.Pick(current, led, fallback));
    }

    #endregion
}
