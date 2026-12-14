using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// What the trip log and the desk tile say about a trip waiting at home and a captive waiting for irons (docs/open-arms.md "Missions").
/// </summary>
public sealed class TripLogTests
{
    [Fact]
    public void A_trip_waits_for_its_caravan_slaves_still_to_be_let_out_first()
    {
        var pens = new[] { (true, false, PenAction.LetOut), (true, true, PenAction.None), (false, false, PenAction.LetOut) };

        Assert.Equal("1 caravan slaves still to be let out", Missions.WaitsFor(pens));
    }

    [Fact]
    public void A_trip_with_no_caravan_slave_out_says_so()
    {
        var pens = new[] { (true, false, PenAction.None), (false, false, PenAction.Feed) };

        Assert.Equal("no caravan slave is out of its cage", Missions.WaitsFor(pens));
    }

    [Fact]
    public void A_trip_with_a_slave_out_that_is_still_not_out_with_its_caravan_says_so()
    {
        Assert.Equal("its caravan is not out", Missions.WaitsFor([(false, true, PenAction.None)]));
    }

    [Theory]
    [InlineData(true, false, DeskViews.WaitingForIrons)]
    [InlineData(true, true, DeskViews.WaitingForIrons)]
    [InlineData(false, false, DeskViews.NoLegIrons)]
    [InlineData(false, true, DeskViews.NoHiveIrons)]
    public void A_captive_waiting_for_irons_shows_whether_any_at_hand_fit_it(bool atHand, bool noShoes, string status) =>
        Assert.Equal(status, DeskViews.IronsStatus(atHand, noShoes));
}
