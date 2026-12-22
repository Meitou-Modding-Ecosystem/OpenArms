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
        file.Records.AddRange(Metals());
        file.Records.AddRange([shackles, faulty, cageFunction, bedFunction,
            Building(Cage, "Prisoner Cage", cageFunction.StringId), Building(Pole, "Prisoner Pole", cageFunction.StringId),
            Building(Locked, "Unique Cage", cageFunction.StringId), Building("13-base", "Bed", bedFunction.StringId),
            ResearchRecord(Cage, Pole, "13-base"), VendorRecord()]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// Iron plates under another mod's id, and copper and copper alloy plates under the game's; no steel.
    /// </summary>
    const string OtherIronPlates = "50-base";

    /// <summary>
    /// The metals of <see cref="Game"/>.
    /// </summary>
    static FcsRecord[] Metals() =>
    [
        Rec(OtherIronPlates, FcsRecordType.Item, "Iron Plates"),
        Rec(SlaveGear.Copper, FcsRecordType.Item, "Copper"),
        Rec(SlaveGear.CopperAlloyPlates, FcsRecordType.Item, "Copper Alloy Plates"),
    ];

    /// <summary>
    /// A record's links in <paramref name="list"/> as (item, v0).
    /// </summary>
    static List<(string, int)> Links(GameRecord record, string list) => [.. record.GetReferences(list).Select(r => (r.TargetStringId, r.Values.Value0))];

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
    public void Four_grades_of_cage_sit_in_the_mods_own_category_under_fixed_ids()
    {
        var db = WithGear(Game());

        var cages = SlaveGear.CageGrades.Select((_, i) => db.Find($"{SlaveGear.FirstCageId + i}-{PrisonerDialogue.FileName}")!).ToList();

        Assert.Equal(["Crude Prisoner Cage", "Prisoner Cage", "Reinforced Prisoner Cage", "Iron Prisoner Cage"], cages.Select(c => c.Name));
        Assert.All(cages, c => Assert.Equal((SlaveGear.BuildCategory, ""), (c.GetString("building category"), c.GetString("building group"))));
        Assert.Equal([10, 50, 65, 75], cages.Select(c => c.GetInt("lock level bonus")));
        Assert.Equal([10f, 20f, 30f, 50f], cages.Select(c => c.GetFloat("hardness")));
    }

    [Fact]
    public void The_crude_reinforced_and_iron_cages_cost_their_own_metals_and_the_plain_one_the_games()
    {
        var db = WithGear(Game());

        var cages = SlaveGear.CageGrades.Select((_, i) => db.Find($"{SlaveGear.FirstCageId + i}-{PrisonerDialogue.FileName}")!).ToList();

        Assert.Equal([1, 10, 1, 2], cages.Select(c => c.GetInt("build materials")));
        Assert.Equal([(SlaveGear.Copper, 1)], Links(cages[0], "construction"));
        Assert.Equal([("40-base", 4)], Links(cages[1], "construction"));
        Assert.Equal([(OtherIronPlates, 1)], Links(cages[2], "construction"));
        Assert.Equal([(OtherIronPlates, 2), (SlaveGear.CopperAlloyPlates, 1)], Links(cages[3], "construction"));
    }

    [Fact]
    public void Each_grade_of_irons_has_its_own_recipe_and_the_hive_irons_the_same_leaving_out_a_metal_the_game_lacks()
    {
        var game = Game();
        var hive = Rec("SHACKLES-BODY", FcsRecordType.Armour, "Hive Prisoner Shackles");
        hive.Bools["is locked"] = true;
        var file = new FcsFile();
        file.Records.Add(hive);
        game.Apply(file, "gamedata.base");

        var db = WithGear(game);

        var irons = Added(db, FcsRecordType.Armour);
        List<(string, int)>[] recipes =
        [
            [(OtherIronPlates, 100)],
            [(SlaveGear.Copper, 100), (OtherIronPlates, 100)],
            [(SlaveGear.CopperAlloyPlates, 100), (OtherIronPlates, 100)],
            [(SlaveGear.CopperAlloyPlates, 100)],
        ];
        Assert.Equal(8, irons.Count);
        Assert.Equal([.. recipes, .. recipes], irons.Select(i => Links(i, "ingredients")));
    }

    [Fact]
    public void A_prisoner_pole_copies_the_games_pole_in_the_mods_category()
    {
        var db = WithGear(Game());

        var pole = db.Find($"{SlaveGear.PoleId}-{PrisonerDialogue.FileName}")!;

        Assert.Equal((SlaveGear.PrisonerPole, SlaveGear.BuildCategory, 50, 10), (pole.Name, pole.GetString("building category"),
            pole.GetInt("lock level bonus"), pole.GetInt("build materials")));
    }

    [Fact]
    public void One_travel_pole_costs_one_building_material_and_is_as_weak_as_a_crude_one()
    {
        var db = WithGear(Game());

        var travel = db.Find(SlaveGear.TravelPoleRecord)!;

        Assert.Equal((SlaveGear.TravelPole, SlaveGear.BuildCategory), (travel.Name, travel.GetString("building category")));
        Assert.Equal((1, 0, 10, 10f), (travel.GetInt("build materials"), travel.ReferenceCount("construction"), travel.GetInt("lock level bonus"),
            travel.GetFloat("hardness")));
    }

    [Fact]
    public void The_caravan_knows_the_travel_pole_by_its_id_and_no_other_cage()
    {
        var db = WithGear(Game());
        var travel = db.Find(SlaveGear.TravelPoleRecord)!;

        Assert.True(Overseeing.TravelPoles.IsTravelPole(travel.StringId));
        Assert.False(Overseeing.TravelPoles.IsTravelPole(Pole));
        Assert.False(Overseeing.TravelPoles.IsTravelPole(Cage));
        Assert.False(Overseeing.TravelPoles.IsTravelPole($"{SlaveGear.PoleId}-{PrisonerDialogue.FileName}"));
    }

    [Fact]
    public void The_games_own_cage_and_pole_are_the_looks_when_present_and_a_bed_gets_nothing()
    {
        var game = Game();
        var file = new FcsFile();
        var vanillaCage = Building("1783-gamedata.base", "Prisoner Cage", "5-base");
        vanillaCage.Filenames["mesh"] = "vanilla-cage.mesh";
        var vanillaPole = Building("18913-small_changes_otto.mod", "Prisoner Pole", "5-base");
        vanillaPole.Filenames["mesh"] = "vanilla-pole.mesh";
        file.Records.AddRange([vanillaCage, vanillaPole]);
        game.Apply(file, "gamedata.base");

        var db = WithGear(game);

        var added = Added(db, FcsRecordType.Building);
        Assert.Equal(6, added.Count);
        Assert.Equal("vanilla-pole.mesh", db.Find(SlaveGear.TravelPoleRecord)!.GetPath("mesh"));
        Assert.All(added.Where(b => b.Name.EndsWith("Cage", StringComparison.Ordinal)), c => Assert.Equal("vanilla-cage.mesh", c.GetPath("mesh")));
        Assert.DoesNotContain(added, b => b.Name.Contains("Bed", StringComparison.Ordinal) || b.Name.Contains("Unique", StringComparison.Ordinal));
    }

    [Fact]
    public void The_gear_changes_no_research_of_the_game()
    {
        var db = Game();

        Assert.DoesNotContain(SlaveGear.Build(db), r => r.RecordType == FcsRecordType.Research);
        Assert.Equal(3, db.Find(Research)!.ReferenceCount("enable buildings"));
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

    #region Smithy

    /// <summary>
    /// The Weapon Smith with another mod's functionality, and the game's own one kept beside it.
    /// </summary>
    static GameDatabase WithSmith(GameDatabase db)
    {
        var mine = Rec("60-base", FcsRecordType.BuildingFunctionality, "better smithing");
        var basic = Rec(IronsSmithy.WeaponSmithing, FcsRecordType.BuildingFunctionality, "weapon smith basic");
        basic.References["weapon crafts"] = [new FcsReference("61-base", 0, 0, 0)];
        var smith = Rec(IronsSmithy.WeaponSmith, FcsRecordType.Building, "Weapon Smith");
        smith.References["functionality"] = [new FcsReference(mine.StringId, 0, 0, 0)];
        var file = new FcsFile();
        file.Records.AddRange([mine, basic, smith]);
        db.Apply(file, "gamedata.base");
        return db;
    }

    [Fact]
    public void Every_Weapon_Smith_functionality_lists_the_graded_irons_and_keeps_its_weapons()
    {
        var db = WithSmith(Game());
        var gear = SlaveGear.Build(db);
        var irons = SlaveGear.Made(gear);

        var file = new FcsFile();
        file.Records.AddRange(gear);
        file.Records.AddRange(IronsSmithy.Build(db, irons));
        db.Apply(file, PrisonerDialogue.FileName);

        Assert.Equal(4, irons.Count);
        Assert.All(["60-base", IronsSmithy.WeaponSmithing], f => Assert.Equal(irons, db.Find(f)!.GetReferences("armour crafts").Select(r => r.TargetStringId)));
        Assert.Equal(1, db.Find(IronsSmithy.WeaponSmithing)!.ReferenceCount("weapon crafts"));
    }

    [Fact]
    public void Weapon_Smith_II_and_III_list_the_irons_too()
    {
        var db = Game();
        var file = new FcsFile();
        foreach (var (building, functionality) in IronsSmithy.WeaponSmiths.Skip(1))
        {
            var function = Rec(functionality, FcsRecordType.BuildingFunctionality, "weapon smith");
            function.References["weapon crafts"] = [new FcsReference("61-base", 0, 0, 0)];
            var smith = Rec(building, FcsRecordType.Building, "Weapon Smith");
            smith.References["functionality"] = [new FcsReference(functionality, 0, 0, 0)];
            file.Records.AddRange([function, smith]);
        }
        db.Apply(file, "gamedata.base");
        var gear = SlaveGear.Build(db);
        var irons = SlaveGear.Made(gear);

        var changes = IronsSmithy.Build(db, irons).ToList();

        Assert.Equal(["2103-gamedata.base", "2104-gamedata.base"], changes.Select(c => c.StringId));
        Assert.All(changes, c => Assert.Equal(irons, c.References["armour crafts"].Select(r => r.TargetStringId)));
    }

    [Fact]
    public void A_mod_bench_that_crafts_weapons_lists_the_irons_and_others_do_not()
    {
        var db = Game();
        var forge = Rec("5033302-UWE.mod", FcsRecordType.BuildingFunctionality, "weapon smith 4");
        forge.References["weapon crafts"] = [new FcsReference("61-base", 0, 0, 0)];
        var tailor = Rec("5033310-UWE.mod", FcsRecordType.BuildingFunctionality, "clothing bench 2");
        tailor.References["armour crafts"] = [new FcsReference("62-base", 0, 0, 0)];
        var file = new FcsFile();
        file.Records.AddRange([forge, tailor]);
        db.Apply(file, "UWE.mod");
        var irons = SlaveGear.Made(SlaveGear.Build(db));

        var changes = IronsSmithy.Build(db, irons).ToList();

        Assert.Equal([forge.StringId], changes.Select(c => c.StringId));
        Assert.Equal(irons, changes[0].References["armour crafts"].Select(r => r.TargetStringId));
    }

    [Fact]
    public void The_Heavy_Armour_Smithy_lists_the_irons_beside_its_armour()
    {
        var db = Game();
        var (building, functionality) = IronsSmithy.HeavyArmourSmithy;
        var plate = Rec(functionality, FcsRecordType.BuildingFunctionality, "armour plate");
        plate.References["armour crafts"] = [new FcsReference("62-base", 0, 0, 0)];
        var other = Rec("63-base", FcsRecordType.BuildingFunctionality, "better plate");
        var smithy = Rec(building, FcsRecordType.Building, "Heavy Armour Smithy");
        smithy.References["functionality"] = [new FcsReference(other.StringId, 0, 0, 0)];
        var file = new FcsFile();
        file.Records.AddRange([plate, other, smithy]);
        db.Apply(file, "gamedata.base");
        var gear = SlaveGear.Build(db);
        var irons = SlaveGear.Made(gear);

        var changes = IronsSmithy.Build(db, irons).ToList();
        var mod = new FcsFile();
        mod.Records.AddRange(gear);
        mod.Records.AddRange(changes);
        db.Apply(mod, PrisonerDialogue.FileName);

        Assert.Equal([functionality, other.StringId], changes.Select(c => c.StringId));
        Assert.Equal(["62-base", .. irons], db.Find(functionality)!.GetReferences("armour crafts").Select(r => r.TargetStringId));
        Assert.Equal(irons, db.Find(other.StringId)!.GetReferences("armour crafts").Select(r => r.TargetStringId));
    }

    [Fact]
    public void No_smith_or_no_irons_changes_nothing()
    {
        Assert.Empty(IronsSmithy.Build(Game(), ["5000-OpenArms.mod"]));
        Assert.Empty(IronsSmithy.Build(WithSmith(Game()), []));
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

    [Theory]
    [InlineData(true, 1, true, true)]
    [InlineData(true, 2, true, true)]
    [InlineData(true, 0, false, false)]
    [InlineData(true, 1, false, false)]
    [InlineData(false, 1, true, false)]
    public void A_slave_the_player_recruits_is_freed_and_one_enslaved_elsewhere_is_not(bool player, byte state, bool owned, bool freed) =>
        Assert.Equal(freed, SlaveRelease.FreedOnJoining(player, state, owned));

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

    #region Shackle locks

    [Fact]
    public void Only_lockable_shackles_without_a_lock_get_a_new_one_worn_or_not()
    {
        static Meitou.Simulation.Items.ItemInstance Piece(string section, bool lockable, bool hasLock) => new()
        {
            Record = "irons", Section = section, Type = FcsRecordType.Armour, IsLocked = lockable,
            Lock = hasLock ? new Meitou.Simulation.Locks.LockState { Level = 10, Locked = false } : null,
        };

        Assert.True(ShackleLocks.Lost(Piece("boots", lockable: true, hasLock: false)));
        Assert.True(ShackleLocks.Lost(Piece("armour", lockable: true, hasLock: false)));
        Assert.False(ShackleLocks.Lost(Piece("boots", lockable: true, hasLock: true)));
        Assert.False(ShackleLocks.Lost(Piece("boots", lockable: false, hasLock: false)));
        Assert.True(ShackleLocks.Lost(Piece("main", lockable: true, hasLock: false)));
        Assert.False(ShackleLocks.Lost(Piece("main", lockable: true, hasLock: true)));
    }

    [Fact]
    public void A_new_lock_is_locked_at_the_records_level_and_hardness()
    {
        var irons = new FcsRecord { StringId = "5000-OpenArms.mod", RecordType = FcsRecordType.Armour, Name = "Rusty Leg Irons", Flags = 0x10 };
        irons.Ints["lock level"] = 10;
        irons.Floats["hardness"] = 10;
        irons.Bools["is locked"] = true;
        var file = new FcsFile();
        file.Records.Add(irons);
        var db = new GameDatabase();
        db.Apply(file, "OpenArms.mod");

        var fresh = ShackleLocks.Fresh(db.Find(irons.StringId));

        Assert.Equal((10, 10f, true), (fresh.Level, fresh.Hardness, fresh.EffectivelyLocked));
        Assert.Equal(0, ShackleLocks.Fresh(null).Level);
    }

    [Fact]
    public void Bought_shackles_in_a_pack_get_a_lock_and_count_as_a_usable_pair()
    {
        var irons = new FcsRecord { StringId = "5000-OpenArms.mod", RecordType = FcsRecordType.Armour, Name = "Rusty Leg Irons", Flags = 0x10 };
        irons.Ints["lock level"] = 10;
        irons.Bools["is locked"] = true;
        var file = new FcsFile();
        file.Records.Add(irons);
        var db = new GameDatabase();
        db.Apply(file, "OpenArms.mod");
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var pack = new Meitou.Simulation.Items.Inventory();
        var bought = new Meitou.Simulation.Items.ItemInstance { Record = irons.StringId, Section = "main", Type = FcsRecordType.Armour, IsLocked = true };
        pack.Items.Add(bought);
        world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Taban", Faction = 2, Inventory = pack }, 0);
        Assert.Empty(OpenArms.Capturing.CaptureScan.Pairs(pack));

        new ShackleLocks(db).SlowWorld(world);

        Assert.Equal((10, true), (bought.Lock?.Level, bought.Lock?.Locked));
        Assert.Same(bought, Assert.Single(OpenArms.Capturing.CaptureScan.Pairs(pack)));
    }

    #endregion
}
