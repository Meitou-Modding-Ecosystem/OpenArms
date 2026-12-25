using Meitou.Simulation.Crime;
using OpenArms.Overseeing;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The bounty line on a desk's cage tiles and the Prisoners window (docs/open-arms.md "Overseer desk"), and the tiles' text wrapping onto more
/// lines instead of running past the tile.
/// </summary>
public sealed class BountyLineTests
{
    #region Data

    /// <summary>
    /// A pen holding <paramref name="captive"/> with <paramref name="bounties"/>.
    /// </summary>
    static PenView Pen(string captive, params BountyView[] bounties) =>
        new("cage", "Cage", "", "Prisoner Cage", 20, true, default, captive, "Locked in", null, null, null, null, 7, 19) { Bounties = bounties };

    /// <summary>
    /// A ledger with an entry per (faction, name, amount, claimed).
    /// </summary>
    static BountyLedger Ledger(params (int Faction, string Name, int Amount, bool Claimed)[] entries)
    {
        var ledger = new BountyLedger();
        foreach (var (faction, name, amount, claimed) in entries)
        {
            var entry = ledger.Get(faction, name);
            entry.Amount = amount;
            entry.Claimed = claimed;
        }

        return ledger;
    }

    #endregion

    #region Bounties

    [Fact]
    public void A_captives_bounties_are_each_factions_unclaimed_amount_largest_first()
    {
        var ledger = Ledger((3, "United Cities", 1200, false), (5, "Holy Nation", 5000, false), (7, "Shek Kingdom", 800, true), (9, "Traders Guild", 0, false));

        Assert.Equal([new BountyView("Holy Nation", 5000), new BountyView("United Cities", 1200)], DeskViews.BountiesOf(ledger));
    }

    [Fact]
    public void A_bounty_no_faction_books_and_no_ledger_show_none()
    {
        Assert.Empty(DeskViews.BountiesOf(Ledger((BountyLedger.NoFaction, "", 3000, false))));
        Assert.Empty(DeskViews.BountiesOf(null));
    }

    [Fact]
    public void The_tile_line_adds_up_the_bounties_and_its_tooltip_lists_them()
    {
        var wanted = Pen("Lark", new("Holy Nation", 5000), new("United Cities", 1200));

        Assert.Equal("Bounty: c.6200", DeskWindow.BountyText(wanted));
        Assert.Equal("Wanted by:\nHoly Nation: c.5000\nUnited Cities: c.1200", DeskWindow.BountyTip(wanted));
        Assert.Equal("Bounty: none", DeskWindow.BountyText(Pen("Rook")));
        Assert.Equal("No faction has a bounty on this captive.", DeskWindow.BountyTip(Pen("Rook")));
    }

    #endregion

    #region Wrapping

    [Fact]
    public void The_desk_window_is_ten_percent_wider_than_before() => Assert.Equal(1340 * 1.1f, DeskWindow.Width, 0.5f);

    [Theory]
    [InlineData(DeskViews.NoLegIrons)]
    [InlineData(DeskViews.NoHiveIrons)]
    [InlineData(DeskViews.WaitingForIrons)]
    public void A_long_tile_line_wraps_onto_lines_that_each_fit_the_tile(string text)
    {
        float width = DeskWindow.TileWidth - 16;

        var lines = DeskWindow.Wrapped(text, width);

        Assert.InRange(lines.Count, 1, DeskWindow.MostLines);
        Assert.All(lines, l => Assert.Equal(1f, DeskKit.Fit(l, width).Scale));
        Assert.Equal(text, string.Join(' ', lines));
    }

    [Fact]
    public void Text_past_the_most_lines_goes_on_the_last()
    {
        string text = string.Join(' ', Enumerable.Repeat("word", 60));

        var lines = DeskWindow.Wrapped(text, 100);

        Assert.Equal(DeskWindow.MostLines, lines.Count);
        Assert.Equal(text, string.Join(' ', lines));
        Assert.Equal([""], DeskWindow.Wrapped("", 100));
    }

    #endregion
}
