using OpenArms.Warden;

namespace OpenArms.Tests;

public class ReckoningSizeTests
{
    static readonly RaidLeader Moe = RaidLeaders.DustKingsServants;

    [Theory]
    [InlineData(46, 1f, 9, 30)]
    [InlineData(46, 1.5f, 9, 45)]
    [InlineData(20, 1f, 9, 13)]
    [InlineData(10, 1f, 9, 9)]
    [InlineData(0, 2f, 15, 15)]
    public void The_band_comes_up_to_65_percent_of_the_defenders_times_the_squad_size_and_never_below_its_own(
        int defenders, float squadSize, int asMade, int men) =>
        Assert.Equal(men, ReckoningSize.Men(defenders, squadSize, asMade));

    [Fact]
    public void The_share_is_65_percent() => Assert.Equal(0.65, ReckoningSize.Share);

    [Fact]
    public void Moe_and_his_band_as_made_are_nine_and_grow_with_the_squad_size()
    {
        Assert.Equal(9, ReckoningSize.AsMade(Moe, 1f));
        Assert.Equal(17, ReckoningSize.AsMade(Moe, 2f));
        Assert.Equal(12, ReckoningSize.AsMade(Moe, 1.5f));
    }

    [Theory]
    [InlineData(false, false, true, false, false, true)]
    [InlineData(false, false, false, true, true, true)]
    [InlineData(false, false, false, true, false, false)]
    [InlineData(false, false, false, false, true, false)]
    [InlineData(true, false, true, false, false, false)]
    [InlineData(false, true, true, true, true, false)]
    public void Only_standing_free_players_and_allies_hostile_to_the_raiders_defend(
        bool down, bool imprisoned, bool player, bool ally, bool hostile, bool defends) =>
        Assert.Equal(defends, ReckoningSize.Defends(down, imprisoned, player, ally, hostile));

    [Fact]
    public void The_log_line_shows_the_whole_sum() =>
        Assert.Equal("reckoning size, moe at Jetsom: 46 defenders x 0.65 x squad size 1.5 = 45, band as made 15, brings 45",
            ReckoningSize.Sum("moe", "Jetsom", 46, 1.5f, 15, 45));

    [Fact]
    public void A_scaled_band_holds_more_recruits_than_any_outpost_needs() =>
        Assert.True(ReckoningSize.Men(500, 3f, 1) < ReckoningSize.Recruits);
}
