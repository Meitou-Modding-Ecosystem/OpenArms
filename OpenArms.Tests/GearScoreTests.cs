using Meitou.Data.Gameplay.Combat;
using OpenArms.Strength;
using OpenArms.Warden;

namespace OpenArms.Tests;

public class GearScoreTests
{
    static readonly Fighter Junk = new(0, FighterRace.Greenlander, WeaponClass.Sabre, 5, ArmourWeight.Light, 30);
    static readonly Fighter Good = new(0, FighterRace.Greenlander, WeaponClass.Katana, 70, ArmourWeight.Medium, 50);

    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    [InlineData(1000)]
    public void The_stats_found_make_the_kit_worth_the_points(double points)
    {
        double stats = GearScore.StatsFor(Junk, points);
        Assert.InRange(GearScore.Worth(Junk, stats), points * 0.99, points * 1.01);
    }

    [Fact]
    public void Better_gear_needs_lower_stats_for_the_same_points() =>
        Assert.True(GearScore.StatsFor(Good, ReckoningPoints.Elite) < GearScore.StatsFor(Junk, ReckoningPoints.Elite));

    [Fact]
    public void A_kit_worth_more_than_the_points_at_the_lowest_stats_stays_at_the_lowest()
    {
        Assert.True(GearScore.Worth(Good, GearScore.LowestStats) > ReckoningPoints.Fighter);
        Assert.Equal(GearScore.LowestStats, GearScore.StatsFor(Good, ReckoningPoints.Fighter));
    }

    [Fact]
    public void Points_past_the_highest_stats_stop_there() => Assert.Equal(GearScore.HighestStats, GearScore.StatsFor(Junk, 100_000));

    [Fact]
    public void The_heaviest_armour_above_cloth_sets_the_weight_and_its_pieces_the_quality()
    {
        var (weight, quality) = GearScore.Weighed([(ArmourClass.Cloth, 90), (ArmourClass.Light, 20), (ArmourClass.Medium, 40), (ArmourClass.Medium, 60)]);
        Assert.Equal(ArmourWeight.Medium, weight);
        Assert.Equal(50, quality);
    }

    [Fact]
    public void Cloth_alone_is_no_armour() => Assert.Equal((ArmourWeight.None, 50.0), GearScore.Weighed([(ArmourClass.Cloth, 80)]));

    [Fact]
    public void Elites_are_worth_three_fighters()
    {
        Assert.Equal(300, ReckoningPoints.For(elite: true));
        Assert.Equal(100, ReckoningPoints.For(elite: false));
    }

    [Fact]
    public void Each_price_is_logged_with_the_gear_it_read() =>
        Assert.Equal("reckoning points, moe's band: Moe (Greenlander, Sabre level 5, Light armour quality 30) at stats 31.5 = 300 points",
            ReckoningPoints.Line("moe", "Moe", Junk, 31.5, 300.2));

    [Fact]
    public void Every_priced_stat_includes_what_the_score_reads() =>
        Assert.Contains(Meitou.Data.Gameplay.Bodies.StatsEnumerated.Strength, CharacterScore.Priced);
}
