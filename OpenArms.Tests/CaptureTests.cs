using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using OpenArms.Captivity;
using OpenArms.Capturing;
using OpenArms.Overseeing;
using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The Capture job (docs/open-arms.md "Capturing"): what a capturer does next, which shackles fit whom, the desk's drawer, the irons for races that
/// wear no shoes, and the menu row.
/// </summary>
public sealed class CaptureTests
{
    #region Plan

    /// <summary>
    /// Characters for the scenes.
    /// </summary>
    static readonly CharacterId Near = new(1, 1), Far = new(2, 1), Hiver = new(3, 1), Prisoner = new(4, 1);

    /// <summary>
    /// A target at a distance along X.
    /// </summary>
    static CaptureTarget At(CharacterId id, float x, bool noShoes = false) => new(id, new Vector3(x, 0, 0), noShoes);

    /// <summary>
    /// A desk at a distance along X with pairs for the feet and the body.
    /// </summary>
    static CaptureDesk Desk(string site, float x, bool feet = true, bool body = true) => new(site, new Vector3(x, 0, 0), feet, body);

    /// <summary>
    /// A free cage at a distance along X.
    /// </summary>
    static CaptureCage Cage(string site, float x) => new(site, new Vector3(x, 0, 0));

    [Fact]
    public void A_shackled_captive_is_caged_before_anything_else()
    {
        var scene = new CaptureScene { Feet = true, Shackled = [At(Far, 900)], Downed = [At(Near, 10)], Cages = [Cage("cage", 0)] };

        Assert.Equal(new CaptureStep(CaptureKind.Cage, Far, "cage", new Vector3(900, 0, 0)), CaptureRules.Plan(scene));
    }

    [Fact]
    public void A_captive_goes_to_the_free_cage_nearest_it()
    {
        var scene = new CaptureScene { Shackled = [At(Far, 900)], Cages = [Cage("by me", 0), Cage("by the captive", 1000)] };

        Assert.Equal("by the captive", CaptureRules.Plan(scene)!.Site);
    }

    [Fact]
    public void With_no_free_cage_the_captive_is_carried()
    {
        var scene = new CaptureScene { Shackled = [At(Far, 900)] };

        Assert.Equal(new CaptureStep(CaptureKind.Carry, Far, null, new Vector3(900, 0, 0)), CaptureRules.Plan(scene));
    }

    [Fact]
    public void With_no_free_cage_and_the_setting_on_nobody_is_picked_up_but_shackling_goes_on()
    {
        var shackled = new CaptureScene { NeedsCage = true, Shackled = [At(Far, 900)] };
        Assert.Null(CaptureRules.Plan(shackled));

        var both = shackled with { Feet = true, Downed = [At(Near, 10)] };
        Assert.Equal(new CaptureStep(CaptureKind.Shackle, Near, null, new Vector3(10, 0, 0)), CaptureRules.Plan(both));

        var bare = new CaptureScene { NeedsCage = true, Downed = [At(Near, 10)] };
        Assert.Null(CaptureRules.Plan(bare));
        Assert.Equal(CaptureKind.Cage, CaptureRules.Plan(bare with { Cages = [Cage("cage", 50)] })!.Kind);
    }

    [Fact]
    public void Capture_on_a_body_carries_captives_by_default() => Assert.False(new OpenArmsSettings().CaptureNeedsCage);

    [Fact]
    public void Capturers_shackle_with_no_free_cage_by_default()
    {
        var settings = new OpenArmsSettings();

        Assert.True(settings.ShackleUncaged);
        Assert.Equal(new CaptureSettings(NeedsCage: false, ShacklesUncaged: true), settings.Capture);
        Assert.True(new CaptureScene().ShacklesUncaged);
    }

    [Fact]
    public void With_shackling_for_a_free_cage_only_downed_hostiles_wait_while_none_is_free()
    {
        var scene = new CaptureScene { ShacklesUncaged = false, Feet = true, Downed = [At(Near, 10)], Desks = [Desk("desk", 100)] };

        Assert.Null(CaptureRules.Plan(scene));
        Assert.Null(CaptureRules.Plan(scene with { Body = true }));
        Assert.Null(CaptureRules.Plan(scene with { Feet = false, Desks = [] }));

        var free = scene with { Cages = [Cage("cage", 50)] };
        Assert.Equal(new CaptureStep(CaptureKind.Shackle, Near, null, new Vector3(10, 0, 0)), CaptureRules.Plan(free));
        Assert.Equal(CaptureKind.Fetch, CaptureRules.Plan(free with { Feet = false })!.Kind);
    }

    [Fact]
    public void With_shackling_for_a_free_cage_only_shackled_captives_are_still_carried_and_other_work_goes_on()
    {
        var scene = new CaptureScene
        {
            ShacklesUncaged = false, Kit = true, Shackled = [At(Far, 900)], Downed = [At(Near, 10)], Hurt = [At(Prisoner, 20)],
        };

        Assert.Equal(CaptureKind.Carry, CaptureRules.Plan(scene)!.Kind);
        Assert.Equal(new CaptureStep(CaptureKind.Aid, Prisoner, null, new Vector3(20, 0, 0)), CaptureRules.Plan(scene with { Shackled = [] }));
        Assert.Equal(CaptureKind.Fetch, CaptureRules.Plan(new CaptureScene { ShacklesUncaged = false, Desks = [Desk("desk", 100)] })!.Kind);
    }

    [Theory]
    [InlineData(CaptureMode.Town, false, true)]
    [InlineData(CaptureMode.Town, true, true)]
    [InlineData(CaptureMode.Field, false, false)]
    [InlineData(CaptureMode.Field, true, true)]
    public void Capture_in_town_always_waits_for_a_free_cage_and_capture_follows_the_setting(CaptureMode mode, bool setting, bool needsCage)
    {
        Assert.Equal(needsCage, CaptureRules.NeedsCage(mode, setting));
    }

    [Fact]
    public void A_captive_carried_is_put_away_once_a_cage_is_free_and_carried_on_until_then()
    {
        var carrying = new CaptureScene { Carrying = true, Feet = true, Downed = [At(Near, 10)] };

        Assert.Null(CaptureRules.Plan(carrying));
        Assert.Equal(new CaptureStep(CaptureKind.PutAway, CharacterId.None, "cage", new Vector3(50, 0, 0)),
            CaptureRules.Plan(carrying with { Cages = [Cage("cage", 50)] }));
    }

    [Fact]
    public void With_no_pair_to_be_had_a_downed_hostile_is_caged_as_it_is()
    {
        var scene = new CaptureScene { Downed = [At(Hiver, 10, noShoes: true)], Desks = [Desk("feet only", 5, body: false)], Cages = [Cage("cage", 0)] };

        Assert.Equal(new CaptureStep(CaptureKind.Cage, Hiver, "cage", new Vector3(10, 0, 0)), CaptureRules.Plan(scene));
    }

    [Fact]
    public void The_nearest_downed_hostile_with_a_fitting_pair_is_shackled()
    {
        var scene = new CaptureScene { Feet = true, Downed = [At(Far, 900), At(Hiver, 5, noShoes: true), At(Near, 10)] };

        Assert.Equal(Near, CaptureRules.Plan(scene)!.Target);
    }

    [Fact]
    public void The_downed_hostile_the_player_pointed_at_goes_first()
    {
        var scene = new CaptureScene { Feet = true, First = Far, Downed = [At(Far, 900), At(Near, 10)] };

        Assert.Equal(Far, CaptureRules.Plan(scene)!.Target);
    }

    [Fact]
    public void Without_a_fitting_pair_the_capturer_fetches_one_from_a_desk_that_has_it()
    {
        var scene = new CaptureScene
        {
            Feet = true, Downed = [At(Hiver, 10, noShoes: true)], Desks = [Desk("feet only", 5, body: false), Desk("both", 50)],
        };

        var step = CaptureRules.Plan(scene)!;

        Assert.Equal((CaptureKind.Fetch, "both"), (step.Kind, step.Site));
    }

    [Fact]
    public void First_aid_needs_a_kit()
    {
        var hurt = new CaptureScene { Feet = true, Hurt = [At(Prisoner, 10)] };

        Assert.Null(CaptureRules.Plan(hurt));
        Assert.Equal(new CaptureStep(CaptureKind.Aid, Prisoner, null, new Vector3(10, 0, 0)), CaptureRules.Plan(hurt with { Kit = true }));
    }

    [Fact]
    public void A_capturer_with_no_shackles_stocks_up_at_the_nearest_desk()
    {
        var scene = new CaptureScene { Desks = [Desk("far", 900), Desk("near", 10)] };

        Assert.Equal("near", CaptureRules.Plan(scene)!.Site);
        Assert.Null(CaptureRules.Plan(scene with { Body = true }));
    }

    [Fact]
    public void With_nothing_around_there_is_nothing_to_do() => Assert.Null(CaptureRules.Plan(new CaptureScene { Feet = true, Kit = true }));

    [Fact]
    public void Body_irons_fit_anyone_and_leg_irons_only_a_race_with_shoes()
    {
        Assert.True(CaptureRules.Fits(false, "boots"));
        Assert.True(CaptureRules.Fits(false, "armour"));
        Assert.True(CaptureRules.Fits(true, "armour"));
        Assert.False(CaptureRules.Fits(true, "boots"));
        Assert.False(CaptureRules.Fits(false, "head"));
    }

    [Fact]
    public void Leg_irons_are_used_before_body_irons() =>
        Assert.True(CaptureRules.Preference("boots") < CaptureRules.Preference("armour"));

    [Fact]
    public void Steps_are_the_same_work_wherever_the_target_lies_now()
    {
        var step = new CaptureStep(CaptureKind.Shackle, Near, null, Vector3.Zero);

        Assert.True(step.Same(step with { At = Vector3.One }));
        Assert.False(step.Same(step with { Target = Far }));
        Assert.False(step.Same(null));
    }

    [Fact]
    public void Capture_looks_round_the_capturer_and_capture_in_town_round_its_building()
    {
        var field = CaptureArea.Of(CaptureRules.ModeOf(CaptureRules.Type), Vector3.One, new HashSet<string>());
        var town = CaptureArea.Of(CaptureRules.ModeOf(CaptureRules.TownType), Vector3.Zero, new HashSet<string>());

        Assert.Equal((3000f, 15000f), (field.Reach, field.CageReach));
        Assert.Equal((3750f, 3750f), (town.Reach, town.CageReach));
    }

    [Fact]
    public void Capture_in_town_reaches_half_again_its_towns_radius()
    {
        (Vector3, float)[] towns = [(Vector3.Zero, 2500), (new Vector3(10000, 0, 0), 1250)];

        Assert.Equal(3750f, CaptureRules.TownReach(new Vector3(500, 50, 0), towns));
        Assert.Equal(1875f, CaptureRules.TownReach(new Vector3(9500, 0, 0), towns));
        Assert.Equal(3750f, CaptureRules.TownReach(new Vector3(0, 0, 3600), towns));
        Assert.Equal(3750f, CaptureRules.TownReach(new Vector3(50000, 0, 0), towns));

        var area = CaptureArea.InTown(Vector3.One, 1875, new HashSet<string>());
        Assert.Equal((1875f, 1875f), (area.Reach, area.CageReach));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void The_players_own_slaves_are_never_captives_whatever_their_old_faction(bool hostileFaction, bool playersSlave, bool takes) =>
        Assert.Equal(takes, CaptureRules.Takes(hostileFaction, playersSlave));

    [Fact]
    public void Captives_go_only_in_the_cages_and_poles_listed()
    {
        Assert.True(CaptureArea.Of(CaptureMode.Field, default, new HashSet<string>()).Holds("anything"));
        Assert.True(CaptureArea.Of(CaptureMode.Field, default, new HashSet<string> { "pole" }).Holds("pole"));
        Assert.False(CaptureArea.Of(CaptureMode.Field, default, new HashSet<string> { "pole" }).Holds("peeler"));
        Assert.True(CaptureCages.IsPeeler("Peeler Machine"));
        Assert.False(CaptureCages.IsPeeler("Prisoner Pole"));
    }

    [Fact]
    public void Both_job_types_are_listed_in_the_readme()
    {
        Assert.Contains((int)CaptureRules.Type, NumbersTests.Listed());
        Assert.Contains((int)CaptureRules.TownType, NumbersTests.Listed());
    }

    #endregion

    #region Records

    /// <summary>
    /// A game with prisoner shackles (2 x 2), hive shackles (3 x 2), a resource storage and a table for the desk.
    /// </summary>
    static GameDatabase Game()
    {
        var shackles = Rec("1-base", FcsRecordType.Armour, "Prisoner Shackles");
        shackles.Bools["is locked"] = true;
        shackles.Ints["inventory footprint width"] = 2;
        shackles.Ints["inventory footprint height"] = 2;
        var hive = Rec("SHACKLES-BODY", FcsRecordType.Armour, "Hive Prisoner Shackles");
        hive.Bools["is locked"] = true;
        hive.Ints["inventory footprint width"] = 3;
        hive.Ints["inventory footprint height"] = 2;
        hive.References["races"] = [new FcsReference("hive-race", 0, 0, 0)];
        var storage = Rec("2-base", FcsRecordType.BuildingFunctionality, "Resource storage");
        storage.Ints["function"] = 2;
        var tableFunction = Rec("3-base", FcsRecordType.BuildingFunctionality, "table");
        tableFunction.Ints["function"] = 16;
        var table = Rec("4-base", FcsRecordType.Building, "Table");
        table.References["functionality"] = [new FcsReference(tableFunction.StringId, 0, 0, 0)];

        var file = new FcsFile();
        file.Records.AddRange([shackles, hive, storage, tableFunction, table]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// A record.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    [Fact]
    public void The_hive_shackles_are_copied_into_four_grades_of_hive_irons()
    {
        var hive = SlaveGear.Build(Game()).Where(r => r.Name.Contains("Hive", StringComparison.Ordinal)).ToList();

        Assert.Equal(SlaveGear.HiveIrons, hive.Select(r => r.Name));
        Assert.Equal([5004, 5005, 5006, 5007], hive.Select(r => r.Id));
        Assert.All(hive, r => Assert.True(r.Bools["is locked"]));
    }

    [Fact]
    public void Hive_irons_go_on_any_race_whatever_the_hive_shackles_allow()
    {
        var hive = SlaveGear.Build(Game()).Where(r => r.Name.Contains("Hive", StringComparison.Ordinal)).ToList();

        Assert.All(hive, r => Assert.False(r.References.ContainsKey("races")));
        Assert.All(hive, r => Assert.False(r.References.ContainsKey("races exclude")));
    }

    [Fact]
    public void The_slavers_hive_irons_go_on_a_race_without_shoes()
    {
        var records = CaptivityRecords.Build(Game());

        var hive = Assert.Single(records, r => r.StringId == CaptivityRecords.HiveIrons);
        Assert.Equal(CaptivityRecords.IronsAthletics, hive.Floats["athletics mult"]);
        Assert.Equal(5022, hive.Id);
        Assert.Equal(CaptivityRecords.HiveIrons, CaptivityRecords.IronsFor(noShoes: true));
        Assert.Equal(CaptivityRecords.Irons, CaptivityRecords.IronsFor(noShoes: false));
    }

    [Fact]
    public void The_desks_drawer_takes_only_shackles_and_holds_ten_of_the_biggest()
    {
        var db = Game();
        var gear = SlaveGear.Build(db);
        var shackles = DeskRecords.Shackles(db, gear);

        var desk = Assert.Single(DeskRecords.Build(db, shackles), r => r.StringId == DeskRecords.Desk);

        Assert.Equal("2-base", Assert.Single(desk.References["functionality"]).TargetStringId);
        Assert.Equal(shackles, desk.References["limit inventory"].Select(r => r.TargetStringId));
        Assert.Contains("SHACKLES-BODY", shackles);
        Assert.Contains(gear[0].StringId, shackles);
        Assert.Equal((int)FcsRecordType.Armour, desk.Ints["itemtype limit"]);
        Assert.True(desk.Bools["has inventory"]);
        Assert.Equal((3 * DeskRecords.DrawerColumns, 2 * DeskRecords.DrawerRows), (desk.Ints["storage size width"], desk.Ints["storage size height"]));
    }

    [Fact]
    public void Without_shackles_the_desk_keeps_no_drawer()
    {
        var desk = Assert.Single(DeskRecords.Build(Game()), r => r.StringId == DeskRecords.Desk);

        Assert.False(desk.References.ContainsKey("limit inventory"));
        Assert.False(desk.Bools.ContainsKey("has inventory"));
    }

    #endregion

    #region Menu row

    [Fact]
    public void The_row_is_greyed_until_a_selected_character_carries_shackles()
    {
        var view = new CaptureView(new HashSet<CharacterId> { Near }, new HashSet<CharacterId>());

        Assert.True(CaptureUi.Row(view, [Far], CaptureRules.Name, () => { }).Unavailable);
        Assert.False(CaptureUi.Row(view, [Far, Near], CaptureRules.Name, () => { }).Unavailable);
    }

    [Fact]
    public void Capture_in_town_shows_on_a_desk_a_cage_or_a_pole_but_not_on_other_buildings()
    {
        var view = CaptureView.Empty;
        var holding = new HashSet<string> { "pole" };

        Assert.Equal((CharacterId.None, "d1"), CaptureUi.Target(Building("d1", DeskRecords.Desk), view, holding));
        Assert.Equal((CharacterId.None, "p1"), CaptureUi.Target(Building("p1", "pole"), view, holding));
        Assert.Equal((CharacterId.None, "t1"), CaptureUi.Target(new UiMenuTarget(UiMenuTargetKind.Furniture, "", default) { Id = "t1", Record = "pole" }, view,
            holding));
        Assert.Null(CaptureUi.Target(Building("b1", "bed"), view, holding));
        Assert.Null(CaptureUi.Target(new UiMenuTarget(UiMenuTargetKind.WorldPoint, "", default), view, holding));
    }

    [Fact]
    public void Take_out_shows_on_an_occupied_cage_or_its_building_only()
    {
        var view = CaptureView.Empty with { Occupied = new HashSet<string> { "cage1", "pen1" } };

        Assert.Equal((CharacterId.None, "cage1"), CaptureUi.TakeOutTarget(new UiMenuTarget(UiMenuTargetKind.Furniture, "", default) { Id = "cage1" }, view));
        Assert.Equal((CharacterId.None, "pen1"), CaptureUi.TakeOutTarget(Building("pen1", "pole"), view));
        Assert.Null(CaptureUi.TakeOutTarget(Building("empty", "pole"), view));
        Assert.Null(CaptureUi.TakeOutTarget(new UiMenuTarget(UiMenuTargetKind.WorldPoint, "", default), view));
    }

    [Fact]
    public void A_take_out_lifts_at_the_cage_and_gives_up_when_the_walk_stops_or_takes_too_long()
    {
        Assert.Equal(TakeOut.Going.There, TakeOut.Of(there: true, walking: false, hours: 3));
        Assert.Equal(TakeOut.Going.Walking, TakeOut.Of(there: false, walking: false, hours: 0));
        Assert.Equal(TakeOut.Going.Walking, TakeOut.Of(there: false, walking: true, hours: 0.5));
        Assert.Equal(TakeOut.Going.Dropped, TakeOut.Of(there: false, walking: false, hours: 0.2));
        Assert.Equal(TakeOut.Going.Dropped, TakeOut.Of(there: false, walking: true, hours: TakeOut.GiveUpHours + 0.1));
    }

    /// <summary>
    /// A right-clicked building.
    /// </summary>
    static UiMenuTarget Building(string id, string record) => new(UiMenuTargetKind.Building, record, default) { Id = id, Record = record };

    #endregion

    #region Disarm

    /// <summary>
    /// A captive wearing a sword on the hip, a bow on the back, a shirt, and a knife in its pack.
    /// </summary>
    static Inventory Armed()
    {
        var inventory = new Inventory();
        inventory.Items.Add(Item("sword", "hip", FcsRecordType.Weapon));
        inventory.Items.Add(Item("bow", "back", FcsRecordType.Crossbow));
        inventory.Items.Add(Item("shirt", "shirt", FcsRecordType.Armour));
        inventory.Items.Add(Item("knife", "main", FcsRecordType.Weapon));
        return inventory;
    }

    /// <summary>
    /// An item two cells wide and three high in a section.
    /// </summary>
    static ItemInstance Item(string record, string section, FcsRecordType type) =>
        new() { Record = record, Section = section, Type = type, Width = 2, Height = 3 };

    [Fact]
    public void An_auto_shackled_prisoner_loses_its_boots_armour_helmet_and_weapons_but_keeps_its_clothes_and_pack()
    {
        var inventory = Armed();
        inventory.Items.Add(Item("boots", "boots", FcsRecordType.Armour));
        inventory.Items.Add(Item("plate", "armour", FcsRecordType.Armour));
        inventory.Items.Add(Item("helmet", "head", FcsRecordType.Armour));
        inventory.Items.Add(Item("pants", "legs", FcsRecordType.Armour));
        Assert.Equal(["sword", "bow", "boots", "plate", "helmet"], Shackling.Gear(inventory).Select(i => i.Record));
    }

    [Fact]
    public void A_captive_loses_what_it_wears_on_hip_and_back_only()
    {
        Assert.Equal(["sword", "bow"], Disarm.Weapons(Armed()).Select(i => i.Record));
    }

    [Fact]
    public void The_capturer_takes_the_weapons_into_its_inventory()
    {
        var captive = Armed();
        var capturer = new Inventory();

        Assert.Empty(Disarm.Take(captive, capturer));
        Assert.Equal(["shirt", "knife"], captive.Items.Select(i => i.Record));
        Assert.All(capturer.Items, i => Assert.Equal("main", i.Section));
        Assert.Equal(["sword", "bow"], capturer.Items.Select(i => i.Record));
    }

    [Fact]
    public void Weapons_with_no_room_are_left_for_the_ground()
    {
        var captive = Armed();
        var capturer = new Inventory(2, 3);

        var left = Disarm.Take(captive, capturer);

        Assert.Equal(["sword"], capturer.Items.Select(i => i.Record));
        Assert.Equal(["bow"], left.Select(i => i.Record));
        Assert.DoesNotContain(captive.Items, i => i.Section is "hip" or "back");
    }

    [Fact]
    public void A_capturer_without_an_inventory_leaves_every_weapon_for_the_ground()
    {
        Assert.Equal(["sword", "bow"], Disarm.Take(Armed(), null).Select(i => i.Record));
    }

    #endregion
}
