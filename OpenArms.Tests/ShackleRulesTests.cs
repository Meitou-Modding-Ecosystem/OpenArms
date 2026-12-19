using System.Numerics;
using System.Reflection;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// When the overseer auto-shackles a pen's captive (docs/open-arms.md "Overseer"): on entering the cage, before being let out and at the cage's
/// hourly look, never in between; the look takes unworn shackles off its captives.
/// </summary>
public sealed class ShackleRulesTests
{
    /// <summary>
    /// The host's faction, a clan's and an NPC faction.
    /// </summary>
    const int Host = 2, Clan = 5, Stranger = 0;

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, false, false, false)]
    public void The_overseer_shackles_on_entry_on_leaving_and_at_the_hourly_look_only(bool isNew, bool leaving, bool inspect, bool now)
    {
        Assert.Equal(now, OverseerBoard.ShackleNow(isNew, leaving, inspect));
    }

    [Fact]
    public void A_cage_is_looked_over_once_an_hour()
    {
        var pen = new Pen("cell");
        Assert.True(pen.InspectionDue(10));

        pen.Looked(10, 42);

        Assert.Equal((10d, 42ul), (pen.Inspected, pen.Checked));
        Assert.False(pen.InspectionDue(10.99));
        Assert.True(pen.InspectionDue(10 + OverseerBoard.InspectHours));
    }

    [Fact]
    public void The_hourly_look_comes_after_feeding_and_shackling_and_before_letting_out()
    {
        Assert.Equal(PenAction.Inspect, OverseerBoard.ActionAt(true, true, true, true, inspect: true));
        Assert.Equal(PenAction.Inspect, OverseerBoard.ActionAt(false, true, false, false, inspect: true));
        Assert.Equal(PenAction.Shackle, OverseerBoard.ActionAt(true, true, false, true, ironsDue: true, inspect: true));
        Assert.Equal(PenAction.Feed, OverseerBoard.ActionAt(true, true, true, true, hungry: true, inspect: true));
    }

    [Fact]
    public void A_new_prisoner_is_shackled_at_once_then_only_at_the_next_hourly_look()
    {
        using var world = World();
        var (desk, pen, cage) = Pen(world, irons: true);
        var prisoner = Spawn(world, "Prisoner", Stranger, player: false);
        Assert.True(world.Fixtures.Imprison(world, prisoner, cage));

        Assert.Equal(prisoner, PenSight.Of(world, desk, pen)!.Unironed);

        // Looked over (it got out of its irons since): not again until the hour is up.
        pen.Looked(world.GameHours, world.LastingIds.GetOrGive(prisoner).Value);
        Assert.Null(PenSight.Of(world, desk, pen)!.Unironed);

        world.GameHours += OverseerBoard.InspectHours;
        var sight = PenSight.Of(world, desk, pen)!;
        Assert.Equal(prisoner, sight.Unironed);
        Assert.Equal(PenAction.Shackle, sight.Action);
    }

    [Fact]
    public void Without_auto_shackle_the_hourly_look_still_comes_but_shackles_nobody()
    {
        using var world = World();
        var (desk, pen, cage) = Pen(world, irons: false);
        var prisoner = Spawn(world, "Prisoner", Stranger, player: false);
        Assert.True(world.Fixtures.Imprison(world, prisoner, cage));

        var sight = PenSight.Of(world, desk, pen)!;

        Assert.Null(sight.Unironed);
        Assert.Equal(PenAction.Inspect, sight.Action);
    }

    [Fact]
    public void Another_players_character_is_shackled_like_an_npc_but_the_cage_owners_own_are_left_alone()
    {
        using var world = World();
        var (desk, pen, cage) = Pen(world, irons: true);
        var clansman = Spawn(world, "Clansman", Clan, player: true);
        Assert.True(world.Fixtures.Imprison(world, clansman, cage));

        Assert.Equal(clansman, PenSight.Of(world, desk, pen)!.Unironed);

        var (ownDesk, ownPen, ownCage) = Pen(world, irons: true, id: "own");
        var own = Spawn(world, "Own", Host, player: true);
        Assert.True(world.Fixtures.Imprison(world, own, ownCage));
        var ownSight = PenSight.Of(world, ownDesk, ownPen)!;

        Assert.Null(ownSight.Unironed);
        Assert.Equal(PenAction.None, ownSight.Action);
    }

    [Fact]
    public void The_hourly_look_takes_unworn_shackles_into_the_overseers_pack_and_leaves_worn_ones()
    {
        using var world = World();
        var (desk, pen, cage) = Pen(world, irons: false);
        var prisoner = Spawn(world, "Prisoner", Stranger, player: false);
        Assert.True(world.Fixtures.Imprison(world, prisoner, cage));
        var captive = Cold(world, prisoner);
        var loose = Irons("main", locked: false);
        var worn = Irons("boots", locked: true);
        captive.Inventory!.Items.AddRange([loose, worn]);
        var overseer = Spawn(world, "Taban", Host, player: true);
        world.Characters.TryResolveNext(overseer, out int slot);

        OverseerJob.Inspect(world, slot, PenSight.Of(world, desk, pen)!);

        Assert.Equal([worn], captive.Inventory.Items);
        Assert.Contains(Cold(world, overseer).Inventory!.Items, i => i.Record == loose.Record && i.Section != "boots");
        Assert.Equal(world.GameHours, pen.Inspected);
        Assert.False(pen.InspectionDue(world.GameHours));
    }

    [Fact]
    public void A_pens_last_look_is_saved_and_an_older_save_looks_again_at_once()
    {
        var board = new OverseerBoard();
        var pen = new Pen("cell");
        pen.Looked(12.5, 77);
        board.Of("desk").Pens.Add(pen);
        using var stream = new MemoryStream();
        board.Write(stream);
        stream.Position = 0;

        var read = new OverseerBoard();
        read.Read(stream);
        var back = read.Desks["desk"].Pens[0];

        Assert.Equal((12.5, 77ul), (back.Inspected, back.Checked));
        Assert.True(new Pen("old").InspectionDue(0));
    }

    /// <summary>
    /// A world with the host's faction and a clan's.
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
    /// A desk of the host's running one locked cage.
    /// </summary>
    static (Desk Desk, Pen Pen, Fixture Cage) Pen(World world, bool irons, string id = "cell")
    {
        var cage = new Fixture
        {
            Id = id, Building = id + "-building", Kind = FixtureKind.Cage, Owner = Host, Position = new Vector3(10, 0, 10),
            Lock = new LockState { Level = 50, Locked = true },
        };
        var index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FixtureRegistry.IndexBuilding is gone: update the test's cage setup.");
        index.Invoke(world.Fixtures, [cage.Building, new List<Fixture> { cage }]);
        var desk = new Desk(id + "-desk");
        var pen = new Pen(id) { Irons = irons };
        desk.Pens.Add(pen);
        return (desk, pen, cage);
    }

    static CharacterId Spawn(World world, string name, int faction, bool player) =>
        world.Characters.Spawn(new CharacterHot { Health = 100 },
            new CharacterCold { Name = name, Faction = faction, IsPlayer = player, Inventory = new Inventory(), Medical = new MedicalState([]) }, 0);

    static CharacterCold Cold(World world, CharacterId who)
    {
        world.Characters.TryResolveNext(who, out int slot);
        return world.Characters.Cold(slot)!;
    }

    static ItemInstance Irons(string section, bool locked) => new()
    {
        Record = "irons-" + section, Section = section, Type = FcsRecordType.Armour, IsLocked = true,
        Lock = new LockState { Level = 10, Locked = locked },
    };
}
