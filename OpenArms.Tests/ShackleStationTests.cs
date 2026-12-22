using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The Shackle Station (docs/open-arms.md "Enslaving and gear"): a bench of the mod's own that makes every grade of irons and nothing else, from the
/// imported model or the Weapon Smith, with two use nodes in front of the model.
/// </summary>
public sealed class ShackleStationTests
{
    #region Data

    /// <summary>
    /// Two grades of irons, as <see cref="SlaveGear.Made"/> names them.
    /// </summary>
    static readonly string[] Irons = ["5000-OpenArms.mod", "5004-OpenArms.mod"];

    /// <summary>
    /// A new record, as a data file adds one.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// The game's Weapon Smith and its functionality (crafting, weapon smithing, one operator, a clip, Iron Plates), and optionally the imported
    /// model's building.
    /// </summary>
    static GameDatabase Game(bool model = true)
    {
        var smithing = Rec(IronsSmithy.WeaponSmithing, FcsRecordType.BuildingFunctionality, "weapon smith basic");
        smithing.Ints["function"] = CraftBench.CraftingFunction;
        smithing.Ints["stat used"] = 7;
        smithing.Ints["max operators"] = 1;
        smithing.References["weapon crafts"] = [new FcsReference("61-base", 0, 0, 0)];
        smithing.References["animation"] = [new FcsReference("208-gamedata.base", 0, 0, 0)];
        smithing.References["consumes"] = [new FcsReference("42159-gamedata.base", 0, 100, 0)];
        var smith = Rec(IronsSmithy.WeaponSmith, FcsRecordType.Building, "Weapon Smith");
        smith.References["functionality"] = [new FcsReference(smithing.StringId, 0, 0, 0)];
        smith.References["construction"] = [new FcsReference("580-gamedata.base", 15, 0, 0)];
        smith.Instances.Add(new FcsInstance { Id = "usenode001", Target = DeskRecords.UseNode, Position = new Vector3(2, 0, 18) });
        var file = new FcsFile();
        file.Records.AddRange([smithing, smith]);
        var db = new GameDatabase();
        db.Apply(file, "gamedata.base");
        if (!model) return db;

        var look = Rec(ShackleStation.StationLook, FcsRecordType.Building, "Shackle Station model");
        look.Floats["scale"] = 1;
        look.References["parts"] = [new FcsReference("900101-OpenArms.mod", 0, 0, 0)];
        look.References["construction"] = [new FcsReference("580-gamedata.base", 5, 0, 0)];
        var mod = new FcsFile();
        mod.Records.Add(look);
        db.Apply(mod, PrisonerDialogue.FileName);
        return db;
    }

    /// <summary>
    /// <paramref name="db"/> with the station's records applied, as the late data phase adds them.
    /// </summary>
    static GameDatabase Built(GameDatabase db)
    {
        var file = new FcsFile();
        file.Records.AddRange(ShackleStation.Build(db, Irons));
        db.Apply(file, PrisonerDialogue.FileName);
        return db;
    }

    #endregion

    #region Building

    [Fact]
    public void The_station_is_the_model_in_the_open_arms_menu_for_ten_materials()
    {
        var station = Built(Game()).Find(ShackleStation.Station)!;

        Assert.Equal(("Shackle Station", SlaveGear.BuildCategory), (station.Name, station.GetString("building category")));
        Assert.Equal(["900101-OpenArms.mod"], station.GetReferences("parts").Select(p => p.TargetStringId));
        Assert.Equal(ShackleStation.Materials, station.GetInt("build materials"));
        Assert.Equal(ShackleStation.Materials, station.GetReferences("construction").Single().Values.Value0);
        Assert.Equal([ShackleStation.Function], station.GetReferences("functionality").Select(f => f.TargetStringId));
    }

    [Fact]
    public void Its_two_use_nodes_stand_side_by_side_in_front_and_face_the_bench()
    {
        var station = Built(Game()).Find(ShackleStation.Station)!;

        var nodes = station.Instances.Values.Where(i => i.Target == DeskRecords.UseNode).OrderBy(i => i.Position.X).ToList();

        Assert.Equal([new Vector3(-ShackleStation.NodeSpread, 0, ShackleStation.NodeFront), new Vector3(ShackleStation.NodeSpread, 0, ShackleStation.NodeFront)],
            nodes.Select(n => n.Position));
        Assert.All(nodes, n =>
        {
            // The marker is the node's local -X: turned, it points from the front back at the bench (-Z).
            var marker = Vector3.Transform(-Vector3.UnitX, n.Rotation);
            Assert.Equal(-1, marker.Z, 3);
            Assert.Equal(0, marker.X, 3);
        });
    }

    [Fact]
    public void Its_bench_crafts_only_the_irons_as_the_weapon_smith_works()
    {
        var db = Built(Game());

        var function = db.Find(ShackleStation.Function)!;
        var machine = MachineData.From(db, db.Find(ShackleStation.Station)!)!;

        Assert.Equal(Irons, function.GetReferences("armour crafts").Select(r => r.TargetStringId));
        Assert.Equal(0, function.ReferenceCount("weapon crafts"));
        Assert.Equal((CraftBench.CraftingFunction, 7, 1), (machine.Function, machine.Stat, machine.MaxOperators));
        Assert.Equal(["208-gamedata.base"], function.GetReferences("animation").Select(a => a.TargetStringId));
        Assert.NotNull(machine.Craft);
        Assert.Equal(1, db.Find(IronsSmithy.WeaponSmithing)!.ReferenceCount("weapon crafts"));
    }

    [Fact]
    public void Without_the_model_the_station_looks_like_the_weapon_smith_and_keeps_its_use_nodes()
    {
        var station = Built(Game(model: false)).Find(ShackleStation.Station)!;

        Assert.Equal(["usenode001"], station.Instances.Keys);
        Assert.Equal([ShackleStation.Function], station.GetReferences("functionality").Select(f => f.TargetStringId));
    }

    [Fact]
    public void No_irons_or_no_weapon_smith_makes_no_station()
    {
        Assert.Empty(ShackleStation.Build(Game(), []));
        Assert.Empty(ShackleStation.Build(new GameDatabase(), Irons));
    }

    [Fact]
    public void The_data_file_has_the_station_and_the_rusty_irons_research_unlocks_it()
    {
        var file = OpenArmsData.Build(SlaveGearDb());
        var rusty = file.Records.Single(r => r.StringId == "4924-OpenArms.mod");

        Assert.True(OpenArmsData.HasStation(file));
        Assert.Contains(ShackleStation.Station, rusty.References["enable buildings"].Select(b => b.TargetStringId));
    }

    /// <summary>
    /// <see cref="Game"/> with the game's prisoner shackles, so the mod makes irons.
    /// </summary>
    static GameDatabase SlaveGearDb()
    {
        var db = Game();
        var shackles = Rec("1-base", FcsRecordType.Armour, "Prisoner Shackles");
        shackles.Bools["is locked"] = true;
        var file = new FcsFile();
        file.Records.Add(shackles);
        db.Apply(file, "base.mod");
        return db;
    }

    [Fact]
    public void The_build_text_has_no_dash_or_semicolon() => Assert.DoesNotMatch("[-;–—]", ShackleStation.Description);

    #endregion
}
