using OpenArms.Warden;

namespace OpenArms.Tests;

public class ReckoningClockTests
{
    [Theory]
    [InlineData(5, null, false)]
    [InlineData(11.9, null, false)]
    [InlineData(12.1, null, true)]
    [InlineData(6, 3.9, false)]
    [InlineData(6, 4.1, true)]
    [InlineData(12.1, 1.0, true)]
    public void A_reckoning_lasts_4_hours_from_its_first_fight_and_12_at_most(double hours, double? sinceFight, bool timedOut) =>
        Assert.Equal(timedOut, ReckoningClock.TimedOut(hours, sinceFight));

    [Theory]
    [InlineData(8, null)]
    [InlineData(8, 2.0)]
    [InlineData(3, null)]
    public void The_game_sees_no_timeout_until_then(double hours, double? sinceFight) =>
        Assert.False(ReckoningClock.Seen(hours, sinceFight) > ReckoningClock.GameLimit);

    [Theory]
    [InlineData(13, null)]
    [InlineData(5, 4.5)]
    [InlineData(4.5, 4.5)]
    public void The_game_sees_a_timeout_once_it_is_due(double hours, double? sinceFight) =>
        Assert.True(ReckoningClock.Seen(hours, sinceFight) > ReckoningClock.GameLimit);

    [Fact]
    public void The_running_engine_has_the_assault_step() => Assert.NotNull(ReckoningClock.Target());
}
