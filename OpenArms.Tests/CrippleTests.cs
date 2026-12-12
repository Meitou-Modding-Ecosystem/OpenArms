using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// Slaves who can't walk (docs/open-arms.md "Slaves who can't walk"): who is let out, how many loans are fetched, the bandaging before a lift
/// and the overseer's lines.
/// </summary>
public sealed class CrippleTests
{
    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(false, true, false, false, true)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, true, true, false, false)]
    [InlineData(false, true, true, true, true)]
    [InlineData(true, false, true, true, false)]
    [InlineData(false, false, false, false, false)]
    public void A_slave_who_cant_walk_stays_in_for_work_and_goes_only_as_the_trips_carried_one(bool workHours, bool goes, bool crippled,
        bool carried, bool letOut)
    {
        Assert.Equal(letOut, Cripples.LetsOut(workHours, goes, crippled, carried));
    }

    [Theory]
    [InlineData(Mission.Market, true)]
    [InlineData(Mission.Rent, true)]
    [InlineData(Mission.MineIron, false)]
    [InlineData(Mission.None, false)]
    public void Only_selling_and_renting_carry_a_slave_who_cant_walk(Mission mission, bool carries)
    {
        Assert.Equal(carries, Cripples.Carries(mission));
    }

    [Theory]
    [InlineData(new[] { false, false }, true, 2)]
    [InlineData(new[] { false, true, true }, true, 2)]
    [InlineData(new[] { false, true, true }, false, 1)]
    [InlineData(new[] { true }, false, 0)]
    [InlineData(new bool[0], true, 0)]
    public void A_rental_trip_fetches_every_walking_slave_and_one_who_cant_walk_only_while_the_overseer_can_carry(bool[] crippled, bool canCarry,
        int fetched)
    {
        Assert.Equal(fetched, Cripples.Fetchable(crippled, canCarry));
    }

    [Theory]
    [InlineData(true, null, 0, true, true, true, BandageStep.Lift)]
    [InlineData(false, null, 0, true, true, false, BandageStep.Start)]
    [InlineData(false, null, 0, false, true, false, BandageStep.Done)]
    [InlineData(false, null, 0, true, false, false, BandageStep.Done)]
    [InlineData(false, 10.0, 10.2, true, true, true, BandageStep.Wait)]
    [InlineData(false, 10.0, 10.6, true, true, true, BandageStep.Done)]
    [InlineData(false, 10.0, 10.2, true, false, true, BandageStep.Done)]
    [InlineData(false, 10.0, 10.2, true, true, false, BandageStep.Done)]
    public void A_slave_who_cant_walk_is_bandaged_before_the_lift_until_done_or_half_an_hour_passes(bool bandaged, double? since, double now,
        bool crippled, bool needsAid, bool treats, BandageStep step)
    {
        Assert.Equal(step, SlaveCarry.BandageFor(bandaged, since, now, crippled, needsAid, treats));
    }

    [Theory]
    [InlineData(null, 5.0, true)]
    [InlineData(5.0, 5.5, false)]
    [InlineData(5.0, 6.0, true)]
    public void The_overseer_barks_about_a_slave_at_most_once_an_hour(double? last, double now, bool barks)
    {
        Assert.Equal(barks, Cripples.BarksAgain(last, now));
    }

    [Fact]
    public void The_overseer_has_ten_lines_about_a_slave_who_cant_walk_a_couple_of_them_about_himself()
    {
        Assert.Equal(10, Lines.OverseerCrippled.Length);
        Assert.Equal(10, Lines.OverseerCrippled.Distinct().Count());
        int mine = Lines.OverseerCrippled.Count(l => l.StartsWith("I ", StringComparison.Ordinal) || l.StartsWith("I'", StringComparison.Ordinal));
        Assert.InRange(mine, 1, 3);
    }
}
