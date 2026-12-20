using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// A market or rental trip with no dealer loaded near enough walks to a town that keeps one (docs/open-arms.md "Missions"), and a slave with no
/// workplace stays in its cage through the work hours (docs/open-arms.md "Overseer desk").
/// </summary>
public sealed class DealerTownTests
{
    #region Towns

    [Theory]
    [InlineData(3, 0, false, true)]
    [InlineData(3, 0, true, false)]
    [InlineData(0, 0, false, false)]
    [InlineData(-1, 0, false, false)]
    public void A_town_is_dealt_with_only_of_another_faction_not_hostile_to_the_player(int faction, int player, bool hostile, bool open) =>
        Assert.Equal(open, DealerTowns.Open(faction, player, (_, _) => hostile));

    [Fact]
    public void A_sale_heads_for_the_nearest_town_that_keeps_a_slaver()
    {
        DealerTown far = new("Far", new Vector3(9000, 0, 0), 2500), near = new("Near", new Vector3(-3000, 0, 0), 2500);

        Assert.Same(near, DealerTowns.Choose([far, near], Vector3.Zero, null, new Random(1)));
        Assert.Null(DealerTowns.Choose([], Vector3.Zero, null, new Random(1)));
    }

    [Fact]
    public void A_loan_draws_a_town_within_its_range_else_takes_the_nearest()
    {
        DealerTown a = new("A", new Vector3(1000, 0, 0), 500), b = new("B", new Vector3(2000, 0, 0), 500), c = new("C", new Vector3(90000, 0, 0), 500);

        var drawn = Enumerable.Range(0, 40).Select(i => DealerTowns.Choose([a, b, c], Vector3.Zero, 5000, new Random(i))!.Name).ToHashSet();
        Assert.Equal(["A", "B"], drawn.Order());
        Assert.Same(c, DealerTowns.Choose([c], Vector3.Zero, 5000, new Random(1)));
    }

    [Fact]
    public void A_towns_people_are_its_residents_bar_squads_and_default_residents_each_led_by_its_leader()
    {
        var town = new TownData
        {
            Id = "town", Name = "Town", Residents = [new("shop", 0, 0, 0)], BarSquads = [new("bar", 0, 0, 0), new("shop", 0, 0, 0)],
            DefaultResident = [new("home", 0, 0, 0)], RoamingSquads = [new("patrol", 0, 0, 0)],
        };
        var squad = new SquadTemplate { Id = "shop", Name = "Shop", Leader = new("trader", 0, 0, 0), Squad = [new("guard", 0, 0, 0)], Squad2 = [new("porter", 0, 0, 0)] };

        Assert.Equal(["shop", "bar", "home"], DealerTowns.Squads(town));
        Assert.Equal([("trader", true), ("guard", false), ("porter", false)], DealerTowns.Members(squad));
    }

    #endregion

    #region Work

    [Fact]
    public void A_pen_lets_its_slave_out_to_work_only_with_a_workplace_that_stands()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = 2;
        world.Buildings.Add(new BuildSite { Id = "bench", Record = "bench", Owner = 2, Complete = true, Materials = [] });
        world.Buildings.Add(new BuildSite { Id = "theirs", Record = "bench", Owner = 5, Complete = true, Materials = [] });
        world.Buildings.Add(new BuildSite { Id = "frame", Record = "bench", Owner = 2, Complete = false, Materials = [] });

        Assert.False(Workplaces.Has(world, new Pen("cage")));
        Assert.True(Workplaces.Has(world, Worked("bench")));
        Assert.False(Workplaces.Has(world, Worked("theirs")));
        Assert.False(Workplaces.Has(world, Worked("frame")));
        Assert.False(Workplaces.Has(world, Worked("gone")));
    }

    /// <summary>
    /// A pen working <paramref name="site"/> in its second slot.
    /// </summary>
    static Pen Worked(string site)
    {
        var pen = new Pen("cage");
        pen.SetAuto([site]);
        return pen;
    }

    #endregion
}
