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

        Assert.Equal(("RST", "72 / 100"), (line.Label, line.Value));
        Assert.Equal(0.724f, line.Bar!.Value, 4);
    }

    [Fact]
    public void A_slave_of_the_players_shows_resistance_then_volatility_on_one_row()
    {
        var record = new CaptiveRecord { Bond = Bond.OwnedByPlayer, Volatility = 35, Resistance = 60.4 };

        var line = Assert.Single(CaptivePanel.Lines(CaptiveReading.Of(record)));

        Assert.Equal(("RST/VOL", "60 / 35"), (line.Label, line.Value));
        Assert.Null(line.Bar);
    }

    [Fact]
    public void Where_the_status_shows_volatility_a_slaves_row_is_resistance_alone()
    {
        var reading = CaptiveReading.Of(new CaptiveRecord { Bond = Bond.OwnedByPlayer, Volatility = 35.2, Resistance = 60.4 });

        var line = Assert.Single(CaptivePanel.Lines(reading, statusShown: true));

        Assert.Equal(("RST", "60 / 100"), (line.Label, line.Value));
        Assert.Equal("VOL 35", CaptivePanel.Status(reading));
    }

    [Fact]
    public void Volatility_is_explained_on_the_resistance_line_only_where_the_status_tooltip_does_not()
    {
        var slave = new CaptiveReading(35, 60);

        Assert.Contains("Volatility", Assert.Single(CaptivePanel.Lines(slave, statusShown: true)).Tooltip);
        Assert.DoesNotContain("Volatility", Assert.Single(CaptivePanel.Lines(slave, statusShown: true, explained: true)).Tooltip);
        Assert.DoesNotContain("Volatility", Assert.Single(CaptivePanel.Lines(new CaptiveReading(null, 60), statusShown: true)).Tooltip);
    }

    [Fact]
    public void A_prisoner_has_no_status_value()
    {
        Assert.Null(CaptivePanel.Status(CaptiveReading.Of(new CaptiveRecord { Bond = Bond.HeldByPlayer, Resistance = 50 })));
    }

    [Fact]
    public void The_status_value_registers_exactly_when_the_engine_has_the_hook()
    {
        bool hook = typeof(Meitou.Game.Ui.UiRegistration).GetMethod("AddCharacterStatusValue") is not null;
        bool? added = null;
        var host = new Meitou.Game.Ui.UiHost();

        using var scope = host.Register(new Extension(r => added = CaptivePanel.AddStatus(r, _ => "VOL 1")));

        Assert.Equal(hook, added);
    }

    sealed class Extension(Action<Meitou.Game.Ui.UiRegistration> register) : Meitou.Game.Ui.IUiExtension
    {
        public string Id => "test";
        public void Register(Meitou.Game.Ui.UiRegistration registration) => register(registration);
    }

    [Fact]
    public void A_player_character_held_as_a_slave_shows_nothing()
    {
        var record = new CaptiveRecord { Bond = Bond.PlayerIsSlave };

        Assert.Empty(CaptivePanel.Lines(CaptiveReading.Of(record)));
    }
}
