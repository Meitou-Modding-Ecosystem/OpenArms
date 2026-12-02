using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The cage's panel bars (docs/open-arms.md "Volatility and resistance"): a captive's volatility, resistance and hunger under the Condition bar.
/// </summary>
public sealed class CagePanelTests
{
    [Fact]
    public void A_prisoner_shows_resistance_and_hunger_but_no_volatility()
    {
        var record = new CaptiveRecord { Bond = Bond.HeldByPlayer, Volatility = 40, Resistance = 72.4 };

        var rows = CagePanel.Rows([CageReading.Of("Ruka", record, 1.5f)]).ToList();

        Assert.Equal(["Resistance", "Hunger"], rows.Select(r => r.Name));
        Assert.Equal(("72 / 100", 0.724f), (rows[0].Value, rows[0].Fraction), new FractionComparer());
        Assert.Equal(("Malnourished", 0.5f), (rows[1].Value, rows[1].Fraction), new FractionComparer());
        Assert.Equal("Hunger 150 of 300", rows[1].Tooltip);
    }

    [Fact]
    public void A_caged_slave_shows_its_volatility_too()
    {
        var record = new CaptiveRecord { Bond = Bond.OwnedByPlayer, Volatility = 35, Resistance = 60 };

        var rows = CagePanel.Rows([CageReading.Of("Ruka", record, 0.5f)]).ToList();

        Assert.Equal(["Volatility", "Resistance", "Hunger"], rows.Select(r => r.Name));
        Assert.Equal("35 / 100", rows[0].Value);
        Assert.Equal("Starving", rows[2].Value);
    }

    [Fact]
    public void Two_captives_are_named_and_a_third_does_not_fit()
    {
        var slave = new CaptiveRecord { Bond = Bond.OwnedByPlayer };
        var held = new[] { "Ruka", "Tam", "Oslo" }.Select(n => CageReading.Of(n, slave, 3)).ToList();

        var rows = CagePanel.Rows(held).ToList();

        Assert.Equal(6, rows.Count);
        Assert.Equal(["Ruka: Volatility", "Tam: Volatility"], rows.Where(r => r.Name.EndsWith("Volatility", StringComparison.Ordinal)).Select(r => r.Name));
        Assert.Equal("Fed", rows[2].Value);
    }

    [Fact]
    public void Hunger_reads_fed_malnourished_or_starving()
    {
        Assert.Equal(Fed.Fed, CaptiveSystem.FedOf(2));
        Assert.Equal(Fed.Malnourished, CaptiveSystem.FedOf(1.99f));
        Assert.Equal(Fed.Starving, CaptiveSystem.FedOf(0.99f));
    }

    /// <summary>
    /// Compares a bar's value exactly and its fraction to within a rounding.
    /// </summary>
    sealed class FractionComparer : IEqualityComparer<(string Value, float Fraction)>
    {
        public bool Equals((string Value, float Fraction) x, (string Value, float Fraction) y) =>
            x.Value == y.Value && Math.Abs(x.Fraction - y.Fraction) < 1e-4f;

        public int GetHashCode((string Value, float Fraction) obj) => obj.Value.GetHashCode(StringComparison.Ordinal);
    }
}
