using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// A shared game's desks (docs/open-arms.md "Multiplayer"): a desk works its own faction's base only, never the buildings and cages of another clan
/// that stands near it.
/// </summary>
public sealed class ClanBaseTests
{
    /// <summary>
    /// The host's faction and a clan's.
    /// </summary>
    const int Host = 2, Clan = 5;

    /// <summary>
    /// The workplaces' building record and its functionality.
    /// </summary>
    const string Bench = "bench", BenchFunction = "bench-function";

    [Fact]
    public void A_desk_offers_and_takes_only_its_own_factions_workplaces()
    {
        using var world = World();
        world.Buildings.Add(new BuildSite { Id = "desk", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        world.Buildings.Add(new BuildSite { Id = "ours", Record = Bench, Owner = Host, Complete = true, Materials = [], Position = new Vector3(50, 0, 0) });
        world.Buildings.Add(new BuildSite { Id = "theirs", Record = Bench, Owner = Clan, Complete = true, Materials = [], Position = new Vector3(40, 0, 0) });
        var system = new OverseerSystem(Data(), () => new CaptiveLedger());
        system.Board.AddPen("desk", "cell");
        var pen = system.Board.Desks["desk"].PenOf("cell")!;

        system.Inputs(world, [new SetWorkCommand("desk", "cell", "theirs") { Tick = 0 }]);
        Assert.Null(pen.Primary);

        system.Inputs(world, [new SetAutoWorkCommand("desk", "cell", ["theirs", "ours"], false) { Tick = 0 }]);
        Assert.Equal(["ours"], pen.Auto);

        system.Inputs(world, [new SetWorkCommand("desk", "cell", "ours") { Tick = 0 }]);
        Assert.Equal("ours", pen.Primary);
        Assert.Equal(["ours"], Workplaces.Near(world, Data(), Vector3.Zero, OverseerSystem.DeskReach, Host));
    }

    [Fact]
    public void An_overseer_feeds_and_clears_only_its_own_factions_cages()
    {
        using var world = World();
        var theirs = Cage(world, "theirs", Clan, new Vector3(20, 0, 0));
        var hungry = Spawn(world, "Hungry", hunger: 0.5f);
        Assert.True(world.Fixtures.Imprison(world, hungry, theirs));

        Assert.Null(Captives.Near(world, Vector3.Zero, OverseerSystem.DeskReach, _ => false, Host));
        Assert.Same(theirs, Captives.Near(world, Vector3.Zero, OverseerSystem.DeskReach, _ => false, Clan));

        var body = Cage(world, "grave", Clan, new Vector3(30, 0, 0));
        var dead = Spawn(world, "Dead", hunger: 3);
        Assert.True(world.Fixtures.Imprison(world, dead, body));
        Assert.True(world.Characters.TryResolveNext(dead, out int slot));
        world.Characters.Cold(slot)!.Medical!.Kill();

        Assert.Null(Corpses.Near(world, Vector3.Zero, OverseerSystem.DeskReach, Host));
        Assert.Same(body, Corpses.Near(world, Vector3.Zero, OverseerSystem.DeskReach, Clan));
    }

    [Fact]
    public void A_slave_let_out_obeys_its_own_factions_nearest_squad()
    {
        using var world = World();
        var hosts = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(10, 0, 0) },
            new CharacterCold { Name = "Host", Faction = Host, IsPlayer = true, SquadId = 1 }, 0);
        var clans = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(100, 0, 0) },
            new CharacterCold { Name = "Clansman", Faction = Clan, IsPlayer = true, SquadId = 2 }, 0);
        Assert.False(hosts.IsNone || clans.IsNone);

        Assert.Equal(2, SlaveMasters.NearestPlayerSquad(world, Vector3.Zero, Clan));
        Assert.Equal(1, SlaveMasters.NearestPlayerSquad(world, Vector3.Zero, Host));
        Assert.Equal(-1, SlaveMasters.NearestPlayerSquad(world, Vector3.Zero, 0));
    }

    [Fact]
    public void A_travel_pole_takes_only_its_own_factions_caravan_slaves()
    {
        using var world = World();
        var pole = Cage(world, "pole", Clan, new Vector3(10, 0, 0), SlaveGear.TravelPoleRecord);
        var slave = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(20, 0, 0) },
            new CharacterCold { Name = "Hosts slave", Faction = 0, SlaveState = 1, SlaveOwner = Host, Medical = new MedicalState([]) }, 0);
        var board = new OverseerBoard();
        board.AddPen("desk", "cell");
        var pen = board.Desks["desk"].PenOf("cell")!;
        pen.Slave = world.LastingIds.GetOrGive(slave).Value;
        pen.Away = true;
        var poles = new TravelPoles();

        poles.Pole(world, board, pole.Building, new HashSet<string>());
        Assert.True(world.Characters.TryResolveNext(slave, out int slot));
        Assert.False(world.Characters.Cold(slot)!.IsImprisoned);

        world.Characters.Cold(slot)!.SlaveOwner = Clan;
        poles.Pole(world, board, pole.Building, new HashSet<string>());
        Assert.Equal(pole.Id, world.Characters.Cold(slot)!.InWhat);
    }

    [Fact]
    public void A_desks_overseer_takes_back_only_its_own_factions_runaway()
    {
        using var world = World();
        world.Buildings.Add(new BuildSite { Id = "desk", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(5, 0, 0) },
            new CharacterCold { Name = "Overseer", Faction = Host, IsPlayer = true, SquadId = 1 }, 0);
        Assert.True(world.Characters.TryResolveNext(overseer, out int boss));
        world.Characters.Cold(boss)!.Jobs.Add(new PermaJob(OverseerJob.Type, "desk"));
        var medical = new MedicalState([]);
        var runaway = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(20, 0, 0) },
            new CharacterCold { Name = "Runaway", Faction = 0, SlaveState = 2, SlaveOwner = Clan, Medical = medical }, 0);
        Assert.True(world.Characters.TryResolveNext(runaway, out int slot));
        world.Characters.Cold(slot)!.Medical!.KnockOut(90);
        var board = new OverseerBoard();
        board.AddPen("desk", "cell");
        board.Desks["desk"].PenOf("cell")!.Slave = world.LastingIds.GetOrGive(runaway).Value;
        var chase = new OverseerChase();

        chase.Step(world, board);
        Assert.Equal(Clan, world.Characters.Cold(slot)!.SlaveOwner);
        Assert.Equal(2, world.Characters.Cold(slot)!.SlaveState);

        world.Characters.Cold(slot)!.SlaveOwner = Host;
        chase.Step(world, board);
        Assert.Equal(Host, world.Characters.Cold(slot)!.SlaveOwner);
        Assert.Equal(1, world.Characters.Cold(slot)!.SlaveState);
    }

    [Fact]
    public void A_loan_of_a_slave_now_another_clans_ends_and_the_overseer_keeps_off_it()
    {
        using var world = World();
        world.Buildings.Add(new BuildSite { Id = "desk", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(5, 0, 0) },
            new CharacterCold { Name = "Overseer", Faction = Host, IsPlayer = true, SquadId = 1 }, 0);
        Assert.True(world.Characters.TryResolveNext(overseer, out int boss));
        world.Characters.Cold(boss)!.Jobs.Add(new PermaJob(OverseerJob.Type, "desk"));
        var borrower = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(3000, 0, 0) },
            new CharacterCold { Name = "Borrower", Faction = 0, SquadId = 7 }, 0);
        var slave = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(3000, 0, 0) },
            new CharacterCold { Name = "Slave", Faction = 0, SlaveState = 1, SlaveOwner = Clan, SlaveMaster = 7, Medical = new MedicalState([]) }, 0);
        var board = new OverseerBoard();
        board.AddPen("desk", "cell");
        var pen = board.Desks["desk"].PenOf("cell")!;
        pen.Slave = world.LastingIds.GetOrGive(slave).Value;
        pen.Borrower = world.LastingIds.GetOrGive(borrower).Value;
        pen.LoanUntil = world.GameHours - 1;

        Loans.Collect(world, board);

        Assert.False(pen.OnLoan);
        Assert.True(world.Characters.TryResolveNext(slave, out int slot));
        Assert.Equal(7, world.Characters.Cold(slot)!.SlaveMaster);
    }

    [Fact]
    public void A_cage_owns_only_its_own_factions_slave()
    {
        using var world = World();
        world.Buildings.Add(new BuildSite { Id = "desk", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        var cell = Cage(world, "cell", Host, new Vector3(10, 0, 0));
        var slave = world.Characters.Spawn(new CharacterHot { Health = 100, Position = new Vector3(10, 0, 0) },
            new CharacterCold { Name = "Clans slave", Faction = 0, SlaveState = 1, SlaveOwner = Clan, Medical = new MedicalState([]) }, 0);
        Assert.True(world.Fixtures.Imprison(world, slave, cell));
        var system = new OverseerSystem(Data(), () => new CaptiveLedger());
        system.Board.AddPen("desk", "cell");
        var pen = system.Board.Desks["desk"].PenOf("cell")!;

        system.SlowWorld(world);
        Assert.Equal(0UL, pen.Slave);

        Assert.True(world.Characters.TryResolveNext(slave, out int slot));
        world.Characters.Cold(slot)!.SlaveOwner = Host;
        system.SlowWorld(world);
        Assert.Equal(world.LastingIds.GetOrGive(slave).Value, pen.Slave);
    }

    /// <summary>
    /// A character of no played faction with <paramref name="hunger"/>.
    /// </summary>
    static CharacterId Spawn(World world, string name, float hunger)
    {
        var medical = new MedicalState([]) { Hunger = hunger };
        return world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = name, Faction = 0, Medical = medical }, 0);
    }

    /// <summary>
    /// The game data with the workplaces' building: a bench whose functionality a character operates (function 1).
    /// </summary>
    static GameDatabase Data()
    {
        var function = new FcsRecord { StringId = BenchFunction, Flags = 0x10, Name = "bench work", RecordType = FcsRecordType.BuildingFunctionality };
        function.Ints["function"] = 1;
        var bench = new FcsRecord { StringId = Bench, Flags = 0x10, Name = "Bench", RecordType = FcsRecordType.Building };
        bench.References["functionality"] = [new FcsReference(BenchFunction, 0, 0, 0)];

        var file = new FcsFile();
        file.Records.AddRange([function, bench]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// A world the host plays at <see cref="Host"/> with a clan at <see cref="Clan"/>.
    /// </summary>
    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        var add = typeof(PlayerRoster).GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        add.Invoke(world.Players, [Clan]);
        return world;
    }

    /// <summary>
    /// A cage of <paramref name="owner"/> at <paramref name="at"/> (its building's record <paramref name="record"/>), indexed in the world's
    /// fixtures.
    /// </summary>
    static Fixture Cage(World world, string id, int owner, Vector3 at, string record = "")
    {
        var cage = new Fixture { Id = id, Building = id + "-building", Kind = FixtureKind.Cage, Owner = owner, Position = at, RecordId = record };
        var index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FixtureRegistry.IndexBuilding is gone: update the test's cage setup.");
        index.Invoke(world.Fixtures, [cage.Building, new List<Fixture> { cage }]);
        return cage;
    }
}
