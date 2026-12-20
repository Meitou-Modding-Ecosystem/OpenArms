using OpenArms.Overseeing;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Cages own their settings and their slave (docs/open-arms.md "Overseer desk"): settings follow a cage between desks and outlive its desk and
/// its slave, a cage owns the slave last put in it, the cage picker's lines, and saving cages no desk runs.
/// </summary>
public sealed class CageTests
{
    #region Settings

    [Fact]
    public void A_cage_moved_to_another_desk_keeps_its_settings()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "cage");
        var pen = board.Desks["north"].Pens[0];
        pen.Primary = "mine";

        Assert.True(board.AddPen("south", "cage"));

        Assert.Empty(board.Desks["north"].Pens);
        Assert.Same(pen, board.Desks["south"].Pens.Single());
        Assert.Equal("mine", board.Desks["south"].Pens[0].Primary);
    }

    [Fact]
    public void A_cage_taken_off_its_desk_gets_its_settings_back_on_the_next()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "cage");
        var pen = board.Desks["north"].Pens[0];
        (pen.Follows, pen.Ration) = (true, Ration.Scraps);

        Assert.True(board.RemovePen("north", "cage"));
        Assert.Same(pen, board.Loose["cage"]);
        Assert.Same(pen, board.Kept("cage"));

        Assert.True(board.AddPen("south", "cage"));
        Assert.Empty(board.Loose);
        Assert.Equal((true, Ration.Scraps), (board.Desks["south"].Pens[0].Follows, board.Desks["south"].Pens[0].Ration));
    }

    [Fact]
    public void A_desk_that_is_gone_leaves_its_cages_settings()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "a");
        board.AddPen("north", "b");

        board.Remove("north");

        Assert.Empty(board.Desks);
        Assert.Equal(["a", "b"], board.Loose.Keys);
    }

    [Fact]
    public void A_cage_that_is_gone_is_forgotten_on_a_desk_or_off()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "a");
        board.AddPen("north", "b");
        board.AddPen("north", "c");
        board.RemovePen("north", "c");

        board.Prune(cage => cage != "a");

        Assert.Equal("a", board.Desks["north"].Pens.Single().Cage);
        Assert.Empty(board.Loose);
    }

    #endregion

    #region Ownership

    [Fact]
    public void A_slave_put_in_another_cage_belongs_to_that_cage()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "old");
        board.Desks["north"].Pens[0].Slave = 7;

        Assert.True(board.Claim("new", 7));

        Assert.Equal(0UL, board.Kept("old")!.Slave);
        Assert.Equal(7UL, board.Kept("new")!.Slave);
        Assert.Same(board.Kept("new"), board.Loose["new"]);
    }

    [Fact]
    public void A_cage_given_a_new_slave_lets_go_of_the_last()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "cage");
        board.Desks["north"].Pens[0].Slave = 7;

        Assert.True(board.Claim("cage", 9));

        Assert.Equal(9UL, board.Kept("cage")!.Slave);
        Assert.DoesNotContain(board.AllPens, p => p.Slave == 7);
    }

    [Fact]
    public void A_slave_back_in_its_own_cage_changes_nothing()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "cage");
        board.Desks["north"].Pens[0].Slave = 7;

        Assert.False(board.Claim("cage", 7));
        Assert.Equal(7UL, board.Kept("cage")!.Slave);
    }

    [Fact]
    public void A_slave_no_cage_knows_in_a_cage_never_set_up_leaves_no_record()
    {
        var board = new OverseerBoard();

        Assert.False(board.Claim("cage", 7));
        Assert.Empty(board.Loose);
    }

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    public void Only_the_players_occupied_cages_own_slaves_and_travel_poles_never_do(bool players, bool travelPole, bool empty, bool owns) =>
        Assert.Equal(owns, OverseerSystem.Owns(players, travelPole, empty));

    #endregion

    #region Picker

    [Fact]
    public void The_cage_picker_says_who_is_inside_and_which_desk_runs_it()
    {
        Assert.Equal("[x] North pen, Hungry Bandit, on this desk", DeskWindow.CageCaption(new("c", "North pen", "Hungry Bandit", "Desk", true)));
        Assert.Equal("[ ] Cage, empty, on South desk", DeskWindow.CageCaption(new("c", "Cage", "", "South desk", false)));
        Assert.Equal("[ ] Cage, empty, free", DeskWindow.CageCaption(new("c", "Cage", "", "", false)));
    }

    [Fact]
    public void The_cage_picker_tip_says_what_pressing_does()
    {
        Assert.Contains("Takes this cage off", DeskWindow.CageTip(new("c", "Cage", "", "Desk", true)));
        Assert.Contains("from South desk", DeskWindow.CageTip(new("c", "Cage", "", "South desk", false)));
        Assert.Equal("Runs this cage from this desk.", DeskWindow.CageTip(new("c", "Cage", "", "", false)));
    }

    #endregion

    #region Saving

    [Fact]
    public void Saving_keeps_the_settings_of_cages_no_desk_runs()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "cage");
        var pen = board.Desks["north"].Pens[0];
        (pen.Primary, pen.Slave, pen.Irons) = ("farm", 12, true);
        pen.SetAuto(["well", "mine"]);
        pen.BySkill = true;
        board.Remove("north");

        using var stream = new MemoryStream();
        board.Write(stream);
        stream.Position = 0;
        var loaded = new OverseerBoard();
        loaded.Read(stream);

        var back = loaded.Loose["cage"];
        Assert.Equal(("farm", 12UL, true), (back.Primary, back.Slave, back.Irons));
        Assert.Equal(["well", "mine"], back.Auto);
        Assert.True(back.BySkill);
        Assert.Empty(loaded.Desks);
    }

    [Fact]
    public void Desks_saved_before_loose_cages_load_with_none_loose()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "cage");
        board.RemovePen("north", "cage");
        board.AddPen("north", "other");

        using var stream = new MemoryStream();
        board.Write(stream);
        byte[] bytes = stream.ToArray();
        BitConverter.GetBytes(7).CopyTo(bytes, 0);
        var loaded = new OverseerBoard();
        loaded.Read(new MemoryStream(bytes));

        Assert.Equal("other", loaded.Desks["north"].Pens.Single().Cage);
        Assert.Empty(loaded.Loose);
    }

    #endregion
}
