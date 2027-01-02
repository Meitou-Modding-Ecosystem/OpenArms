using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// Stray slaves (docs/open-arms.md "Stray slaves"): a slave of the player's loose in the base with no pen is taken into an empty cage of the nearest
/// desk whose own slave is gone.
/// </summary>
public sealed class StraySlaveTests
{
    const int Host = 2, Stranger = 0;

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, false)]
    public void A_pen_takes_in_a_stray_only_with_its_cage_empty_and_its_slave_gone(bool empty, bool gone, bool onLoan, bool adopts) =>
        Assert.Equal(adopts, StraySlaves.Adopts(empty, gone, onLoan));

    [Fact]
    public void A_stray_slave_in_the_base_is_taken_into_a_pen_whose_slave_is_gone()
    {
        using var world = World();
        var board = Board(world);
        var pen = board.AllPens.Single();
        pen.Slave = world.LastingIds.GetOrGive(Spawn(world, "Free bandit", Stranger, new Vector3(5000, 0, 0))).Value;
        pen.Caravan = CaravanKind.Follow;
        pen.Away = true;
        var stray = Slave(world, new Vector3(20, 0, 0));
        var lines = new List<string>();

        StraySlaves.Step(world, new GameDatabase(), board, lines.Add);

        Assert.Equal(world.LastingIds.GetOrGive(stray).Value, pen.Slave);
        Assert.Equal(CaravanKind.Home, pen.Caravan);
        Assert.False(pen.Away);
        Assert.Contains(lines, l => l.StartsWith("stray: Stray had no cage", StringComparison.Ordinal));
    }

    [Fact]
    public void A_pen_whose_slave_is_out_working_keeps_it_and_a_far_stray_is_left_alone()
    {
        using var world = World();
        var board = Board(world);
        var pen = board.AllPens.Single();
        var worker = Slave(world, new Vector3(30, 0, 0));
        pen.Slave = world.LastingIds.GetOrGive(worker).Value;
        Slave(world, new Vector3(20, 0, 0));

        StraySlaves.Step(world, new GameDatabase(), board, null);
        Assert.Equal(world.LastingIds.GetOrGive(worker).Value, pen.Slave);

        pen.Slave = 0;
        var far = Slave(world, new Vector3(100000, 0, 0));
        StraySlaves.Step(world, new GameDatabase(), board, null);
        Assert.NotEqual(world.LastingIds.GetOrGive(far).Value, pen.Slave);
    }

    #region Rig

    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        return world;
    }

    static OverseerBoard Board(World world)
    {
        world.Buildings.Add(new BuildSite { Id = "desk", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        var cage = new Fixture { Id = "cell", Building = "cell-building", Kind = FixtureKind.Cage, Owner = Host, Position = new Vector3(10, 0, 10) };
        var index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FixtureRegistry.IndexBuilding is gone: update the test's cage setup.");
        index.Invoke(world.Fixtures, [cage.Building, new List<Fixture> { cage }]);
        var board = new OverseerBoard();
        Assert.True(board.AddPen("desk", "cell"));
        return board;
    }

    static CharacterId Slave(World world, Vector3 at)
    {
        var slave = Spawn(world, "Stray", Stranger, at);
        world.Characters.TryResolveNext(slave, out int slot);
        FixtureRegistry.Enslave(world, world.Characters.Cold(slot)!, Host);
        return slave;
    }

    static CharacterId Spawn(World world, string name, int faction, Vector3 at) =>
        world.Characters.Spawn(new CharacterHot { Health = 100, Position = at },
            new CharacterCold { Name = name, Faction = faction, Inventory = new Inventory(), Medical = new MedicalState([]) }, 0);

    #endregion
}
