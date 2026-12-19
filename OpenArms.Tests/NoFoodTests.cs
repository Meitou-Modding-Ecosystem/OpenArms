using Meitou.Simulation;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// A hungry slave with no food to be had (docs/open-arms.md "Overseer"): it is not fed first, so the overseer still lets it out, and the tile says so.
/// </summary>
public sealed class NoFoodTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void A_hungry_slave_is_fed_first_only_while_there_is_food(bool hungry, bool foodAtHand, bool first)
    {
        Assert.Equal(first, OverseerBoard.FeedsFirst(hungry, foodAtHand));
    }

    [Fact]
    public void A_hungry_slave_in_locked_irons_is_let_out_in_its_work_hours_when_there_is_no_food()
    {
        var desk = new Desk("desk");
        var pen = new Pen("cell");
        var cage = new Meitou.Simulation.Locks.Fixture
        {
            Id = "cell", Building = "cell-building", Kind = Meitou.Simulation.Locks.FixtureKind.Cage,
            Lock = new Meitou.Simulation.Locks.LockState { Level = 50, Locked = true },
        };
        var slave = new CharacterId(1, 1);

        var fed = new PenSight(desk, pen, cage, slave, CharacterId.None, LockedIrons: true, Working: true, Hungry: true);
        var unfed = fed with { NoFood = true };

        Assert.Equal(PenAction.Feed, fed.Action);
        Assert.Equal(PenAction.LetOut, unfed.Action);
    }

    [Fact]
    public void With_no_overseer_and_no_desk_standing_there_is_no_food_at_hand()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));

        Assert.False(PenSight.FoodAtHand(world, new Desk("gone")));
    }
}
