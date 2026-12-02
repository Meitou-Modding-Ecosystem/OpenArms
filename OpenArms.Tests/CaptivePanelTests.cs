using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// A captive's character panel lines (docs/open-arms.md "Volatility and resistance"): its volatility and resistance under State and Goal.
/// </summary>
public sealed class CaptivePanelTests
{
    [Fact]
    public void A_prisoner_shows_resistance_but_no_volatility()
    {
        var record = new CaptiveRecord { Bond = Bond.HeldByPlayer, Volatility = 40, Resistance = 72.4 };

        var line = Assert.Single(CaptivePanel.Lines(CaptiveReading.Of(record)));

        Assert.Equal(("Resistance", "72 / 100"), (line.Label, line.Value));
        Assert.Equal(0.724f, line.Bar!.Value, 4);
    }

    [Fact]
    public void A_slave_of_the_players_shows_volatility_then_resistance()
    {
        var record = new CaptiveRecord { Bond = Bond.OwnedByPlayer, Volatility = 35, Resistance = 60 };

        var lines = CaptivePanel.Lines(CaptiveReading.Of(record)).ToList();

        Assert.Equal(["Volatility", "Resistance"], lines.Select(l => l.Label));
        Assert.Equal("35 / 100", lines[0].Value);
    }

    [Fact]
    public void A_player_character_held_as_a_slave_shows_nothing()
    {
        var record = new CaptiveRecord { Bond = Bond.PlayerIsSlave };

        Assert.Empty(CaptivePanel.Lines(CaptiveReading.Of(record)));
    }
}
