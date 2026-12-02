using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// An overseer beating a slave that misbehaves (docs/open-arms.md "Overseer desk"): who deserves it and when a beating ends.
/// </summary>
public sealed class DisciplineTests
{
    [Theory]
    [InlineData(true, 0, 0, Misdeed.Plotting)]
    [InlineData(true, 90, 100, Misdeed.Plotting)]
    [InlineData(false, 26, 24, Misdeed.Temper)]
    [InlineData(false, 26, 23.9, Misdeed.None)]
    [InlineData(false, 25, 1000, Misdeed.None)]
    [InlineData(false, 10, double.PositiveInfinity, Misdeed.None)]
    public void A_whisperer_is_always_beaten_and_a_hot_temper_once_a_day(bool whispering, double volatility, double since, Misdeed expected)
    {
        Assert.Equal(expected, OverseerDiscipline.Of(whispering, volatility, since));
    }

    [Fact]
    public void The_temper_threshold_is_where_rebellions_start()
    {
        Assert.Equal(Misdeed.None, OverseerDiscipline.Of(false, CaptiveRules.RebellionThreshold, double.PositiveInfinity));
        Assert.Equal(0, CaptiveRules.RebellionChance(CaptiveRules.RebellionThreshold));
    }

    [Theory]
    [InlineData(true, true, false, 10, 0.1, true)]
    [InlineData(false, false, false, 10, 0.1, true)]
    [InlineData(false, true, true, 10, 0.1, true)]
    [InlineData(false, true, false, 1001, 0.1, true)]
    [InlineData(false, true, false, 10, 1, true)]
    [InlineData(false, true, false, 999, 0.9, false)]
    public void A_beating_ends_with_the_slave_down_dead_caged_gone_or_after_an_hour(bool down, bool alive, bool caged, float fromDesk, double hours,
        bool over)
    {
        Assert.Equal(over, OverseerDiscipline.Over(down, alive, caged, fromDesk, hours));
    }
}
