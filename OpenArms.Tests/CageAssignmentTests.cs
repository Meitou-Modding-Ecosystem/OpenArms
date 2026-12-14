using Meitou.Simulation;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// A cage's panel says who it is assigned to (docs/open-arms.md "Overseer desk"): the desk that runs it, that desk's overseer and the slave it belongs
/// to.
/// </summary>
public sealed class CageAssignmentTests
{
    [Fact]
    public void A_cage_on_no_desk_says_so_and_nothing_more() =>
        Assert.Equal(["Desk: none"], new CageAssignment(null, null, null, null).Rows().Select(r => r.Name));

    [Fact]
    public void A_cage_on_a_desk_names_the_desk_its_overseer_and_its_slave() =>
        Assert.Equal(["Desk: Market desk", "Overseer: Taban", "Belongs to: Hungry Bandit"],
            new CageAssignment("Market desk", "Taban", "Hungry Bandit", null).Rows().Select(r => r.Name));

    [Fact]
    public void A_desk_with_no_overseer_and_an_empty_cage_say_so() =>
        Assert.Equal(["Desk: Market desk", "Overseer: none"], new CageAssignment("Market desk", null, null, null).Rows().Select(r => r.Name));

    [Theory]
    [InlineData(CageAssignment.OnLoan)]
    [InlineData(CageAssignment.WithCaravan)]
    [InlineData(CageAssignment.OutWorking)]
    public void A_slave_out_of_its_cage_is_said_to_be_where_it_is(string away) =>
        Assert.Equal($"Belongs to: Hungry Bandit ({away})", new CageAssignment("Desk", "Taban", "Hungry Bandit", away).Rows().Last().Name);

    [Fact]
    public void Every_row_has_a_tooltip_and_fits_the_bar()
    {
        var rows = new CageAssignment(new string('d', 40), new string('o', 40), new string('s', 40), CageAssignment.WithCaravan).Rows().ToList();

        Assert.Equal(3, rows.Count);
        Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.Tooltip)));
        Assert.All(rows, r => Assert.True(r.Name.Length <= 80));
        Assert.All(rows.Select(r => r.Tooltip), t => Assert.DoesNotMatch("[;–—]", t));
    }

    [Fact]
    public void A_world_with_no_desks_or_cages_assigns_nothing()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));

        Assert.Empty(CageAssignment.Of(world, new Meitou.Data.GameDatabase(), new OverseerBoard()));
    }
}
