using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// The F10 row that starts the selected overseer's trip (docs/open-arms.md "Missions").
/// </summary>
public sealed class TripDebugTests
{
    static readonly CharacterId Taban = new(3, 1), Holt = new(4, 1);

    /// <summary>
    /// An overseer at the desk "Slave desk" with <paramref name="mission"/>.
    /// </summary>
    static MissionDebug Overseer(Mission mission, bool trip = false, bool resting = false, int ready = 2, int loansOver = 0, bool hours = true,
        CharacterId? who = null) => new(who ?? Taban, "Taban", "Slave desk", mission, trip, resting, ready, loansOver, hours);

    /// <summary>
    /// Runs the row with <paramref name="selected"/> selected; the commands it queued.
    /// </summary>
    static (string Status, List<SimCommand> Queued) Run(IReadOnlyList<MissionDebug>? trips, params CharacterId[] selected)
    {
        var queued = new List<SimCommand>();
        string status = TripDebug.Run(new DebugCommandContext("", selected, Vector3.Zero, 90, queued.Add), trips);
        return (status, queued);
    }

    [Theory]
    [InlineData(Mission.Market, false, 1, 0, true)]
    [InlineData(Mission.Market, false, 0, 0, false)]
    [InlineData(Mission.Market, true, 1, 0, false)]
    [InlineData(Mission.None, false, 1, 0, false)]
    [InlineData(Mission.Rent, false, 0, 1, true)]
    [InlineData(Mission.Market, false, 0, 1, false)]
    [InlineData(Mission.MineIron, false, 3, 0, true)]
    public void A_trip_starts_with_a_mission_slaves_to_take_or_a_loan_to_fetch_and_none_under_way(Mission mission, bool trip, int ready,
        int loansOver, bool starts)
    {
        Assert.Equal(starts, TripDebug.Starts(mission, trip, ready, loansOver));
    }

    [Fact]
    public void A_selected_market_overseer_is_sent_and_the_row_says_so()
    {
        var (status, queued) = Run([Overseer(Mission.Market, resting: true)], Taban);

        var start = Assert.IsType<StartTripCommand>(Assert.Single(queued));
        Assert.Equal((Taban, 90L), (start.Overseer, start.Tick));
        Assert.Equal("Taban sets out from Slave desk on its market trip with 2 slaves. Its rest is cut short.", status);
    }

    [Fact]
    public void A_rental_overseer_fetches_its_loans_over_first()
    {
        var (status, _) = Run([Overseer(Mission.Rent, ready: 1, loansOver: 2)], Taban);
        Assert.Equal("Taban sets out from Slave desk on its rental trip with 1 slave, fetching 2 loans over first.", status);
    }

    [Fact]
    public void A_mining_trip_outside_its_hours_warns_it_heads_home_at_the_node()
    {
        var (status, _) = Run([Overseer(Mission.MineCopper, hours: false)], Taban);
        Assert.EndsWith("Its pens' work hours are off, so it heads home once it reaches the node.", status, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_is_queued_for_someone_who_cannot_set_out_and_the_row_says_why()
    {
        Assert.Equal("Select an overseer first.", Run([Overseer(Mission.Market)]).Status);
        Assert.Equal("No world is running.", Run(null, Taban).Status);

        var cases = new (MissionDebug? Trip, string Says)[]
        {
            (null, "has no overseer job at a desk"),
            (Overseer(Mission.None), "is the plain Overseer at Slave desk"),
            (Overseer(Mission.Market, trip: true), "is already on its market trip"),
            (Overseer(Mission.Market, ready: 0), "has no caravan slave ready"),
        };
        foreach (var (trip, says) in cases)
        {
            var (status, queued) = Run(trip is null ? [] : [trip], Taban);
            Assert.Empty(queued);
            Assert.Contains(says, status, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Each_selected_overseer_that_can_set_out_is_sent()
    {
        var (_, queued) = Run([Overseer(Mission.Market), Overseer(Mission.Rent, who: Holt)], Taban, Holt);
        Assert.Equal([Taban, Holt], queued.Cast<StartTripCommand>().Select(c => c.Overseer));
    }
}
