using System.Numerics;
using OpenArms.Warden;

namespace OpenArms.Tests;

/// <summary>
/// The stand-off spot of a staged raid (docs/open-arms.md "Raid leaders"): out of every turret's reach and past the outpost's edge by the margin,
/// as near as that allows, on the way the raid comes from.
/// </summary>
public sealed class StandOffTests
{
    /// <summary>
    /// An outpost at the origin of radius 1250 with a harpoon turret (range 1200) at its eastern edge.
    /// </summary>
    static readonly (Vector2 At, float Range)[] EastTurret = [(new Vector2(1250, 0), 1200)];

    [Fact]
    public void The_spot_is_past_the_reach_of_every_turret_even_one_standing_high()
    {
        var spot = StandOff.Find(Vector2.Zero, 1250, EastTurret, new Vector2(10000, 0), _ => true)!.Value;

        float reach = 1200 * MathF.Sqrt(1.5f);
        Assert.True(Vector2.Distance(spot, EastTurret[0].At) >= reach + StandOff.Margin);
        Assert.True(Vector2.Distance(spot, EastTurret[0].At) < reach + StandOff.Margin + 50);
        Assert.Equal(0, spot.Y, 3);
    }

    [Fact]
    public void With_no_turrets_it_stands_just_past_the_edge()
    {
        var spot = StandOff.Find(Vector2.Zero, 1250, [], new Vector2(0, -5000), _ => true)!.Value;

        Assert.Equal(new Vector2(0, -(1250 + StandOff.Margin)), spot);
    }

    [Fact]
    public void It_lies_on_the_side_the_raid_comes_from()
    {
        var spot = StandOff.Find(Vector2.Zero, 1250, EastTurret, new Vector2(-10000, 0), _ => true)!.Value;

        Assert.True(spot.X < 0);
        Assert.True(StandOff.Clear(spot, Vector2.Zero, 1250, EastTurret));
    }

    [Fact]
    public void Ground_nobody_can_walk_turns_the_line_and_no_ground_at_all_gives_none()
    {
        var spot = StandOff.Find(Vector2.Zero, 1250, EastTurret, new Vector2(10000, 0), p => p.Y > 500);

        Assert.NotNull(spot);
        Assert.True(spot!.Value.Y > 500);
        Assert.True(StandOff.Clear(spot.Value, Vector2.Zero, 1250, EastTurret));
        Assert.Null(StandOff.Find(Vector2.Zero, 1250, EastTurret, new Vector2(10000, 0), _ => false));
    }

    [Fact]
    public void A_band_at_its_spot_is_left_to_talk_and_one_man_wandering_off_sends_it_back()
    {
        Assert.False(RaidStage.Strayed([0, RaidStage.Spread, 2 * RaidStage.Spread]));
        Assert.True(RaidStage.Strayed([0, 2 * RaidStage.Spread + 1]));
        Assert.False(RaidStage.Strayed([]));
    }

    [Fact]
    public void Each_man_has_his_own_place_round_the_spot_and_the_leader_stands_on_it()
    {
        var spot = new Vector2(500, -300);
        var places = Enumerable.Range(0, 17).Select(i => RaidStage.Place(spot, i)).ToList();

        Assert.Equal(spot, places[0]);
        Assert.Equal(places.Count, places.Distinct().Count());
        Assert.All(places, p => Assert.InRange(Vector2.Distance(p, spot), 0, RaidStage.Spread * 4));
    }
}
