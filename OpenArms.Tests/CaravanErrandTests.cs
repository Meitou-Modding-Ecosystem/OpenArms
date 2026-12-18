using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// A caravan on a mission's trip shows where it is going (docs/open-arms.md "Missions"): the overseer's status names the town, the overseer calls
/// it out on the road, and its slaves' talk names what they are being taken to do.
/// </summary>
public sealed class CaravanErrandTests
{
    #region Status

    [Theory]
    [InlineData(Mission.Market, TripLeg.Going, "Stack", null, false, "Taking slaves to market in Stack")]
    [InlineData(Mission.Market, TripLeg.Going, null, "Slave Trader", false, "Taking slaves to Slave Trader")]
    [InlineData(Mission.Market, TripLeg.Going, null, null, false, "Looking for a slaver")]
    [InlineData(Mission.Market, TripLeg.Going, null, null, true, "Gathering slaves for market")]
    [InlineData(Mission.Rent, TripLeg.Going, "Squin", "Police Captain", false, "Renting slaves out in Squin")]
    [InlineData(Mission.Rent, TripLeg.Going, null, "Police Captain", false, "Renting slaves out to Police Captain")]
    [InlineData(Mission.Rent, TripLeg.Fetching, null, null, false, "Fetching slaves back from a loan")]
    [InlineData(Mission.Rent, TripLeg.Fetching, "Squin", null, false, "Fetching rented slaves back from Squin")]
    [InlineData(Mission.Rent, TripLeg.Returning, "Squin", null, false, "Heading home with the caravan")]
    [InlineData(Mission.MineIron, TripLeg.Going, null, null, false, "Taking slaves to mine iron")]
    [InlineData(Mission.MineCopper, TripLeg.Working, null, null, false, "Mining copper with the slaves")]
    [InlineData(Mission.MineStone, TripLeg.Going, null, null, true, "Gathering slaves to mine stone")]
    [InlineData(Mission.LawEnforcement, TripLeg.Going, "Stoat", null, false, "Taking prisoners to the jail in Stoat")]
    [InlineData(Mission.LawEnforcement, TripLeg.Going, null, null, false, "Looking for a jail")]
    [InlineData(Mission.LawEnforcement, TripLeg.Going, null, null, true, "Gathering prisoners for the law")]
    public void The_overseers_status_says_what_it_does_and_where(Mission mission, TripLeg leg, string? town, string? dealer, bool gathering,
        string doing) =>
        Assert.Equal(doing, CaravanErrands.Doing(new CaravanTrip(mission, leg, town, dealer, gathering)));

    [Fact]
    public void Only_an_overseer_out_on_a_trip_has_the_caravan_status()
    {
        var overseer = new CharacterId(4, 1);
        var errands = new CaravanErrands(new Dictionary<CharacterId, CaravanTrip>
        {
            [overseer] = new(Mission.Market, TripLeg.Going, "Stack", null, false),
        }, new Dictionary<ulong, CaravanTrip>());

        var status = errands.StatusOf(overseer);
        Assert.NotNull(status);
        Assert.Equal((CaravanErrands.Label, "Taking slaves to market in Stack"), (status.Label, status.Value));
        Assert.Null(errands.StatusOf(new CharacterId(5, 1)));
        Assert.Null(CaravanErrands.Empty.StatusOf(overseer));
    }

    [Theory]
    [InlineData("Shinobi Citizen", 2185.8905, "On loan to Shinobi Citizen until day 91, 01:53")]
    [InlineData(null, 48, "On loan to a borrower until day 2, 00:00")]
    [InlineData("Pacifier Mack", 71.9999, "On loan to Pacifier Mack until day 3, 00:00")]
    public void A_slave_on_loan_says_whom_it_is_lent_to_and_until_when(string? borrower, double until, string text) =>
        Assert.Equal(text, CaravanErrands.OnLoan(borrower, until));

    [Fact]
    public void A_slave_on_loan_has_the_loan_status()
    {
        var slave = new CharacterId(6, 1);
        var errands = new CaravanErrands(new Dictionary<CharacterId, CaravanTrip>(), new Dictionary<ulong, CaravanTrip>(),
            new Dictionary<CharacterId, string> { [slave] = CaravanErrands.OnLoan("Shinobi Citizen", 2185.89) });

        var status = errands.StatusOf(slave);

        Assert.NotNull(status);
        Assert.Equal(CaravanErrands.LoanLabel, status.Label);
        Assert.StartsWith("On loan to Shinobi Citizen", status.Value);
        Assert.Null(errands.StatusOf(new CharacterId(7, 1)));
    }

    [Fact]
    public void A_status_fits_the_panel()
    {
        var long_ = new string('x', 30);
        foreach (var mission in Enum.GetValues<Mission>())
        foreach (var leg in Enum.GetValues<TripLeg>())
            Assert.True(CaravanErrands.Doing(new CaravanTrip(mission, leg, long_, long_, false)).Length <= 64, $"{mission} {leg}");
    }

    #endregion

    #region Bark

    [Theory]
    [InlineData("Stack", null, 0.0, true)]
    [InlineData("Stack", "Squin", 0.0, true)]
    [InlineData("Stack", "Stack", 0.5, false)]
    [InlineData("Stack", "Stack", 1.0, true)]
    [InlineData(null, null, 5.0, false)]
    public void The_overseer_calls_out_a_new_town_at_once_and_the_same_one_every_hour(string? place, string? announced, double since, bool says) =>
        Assert.Equal(says, Missions.Announces(place, announced, since));

    [Fact]
    public void The_overseer_has_two_dozen_ways_to_call_out_each_town_and_each_names_it()
    {
        foreach (var lines in new[] { Lines.OverseerToMarket, Lines.OverseerToRent, Lines.OverseerToFetch, Lines.OverseerToJail })
        {
            Assert.True(lines.Length >= 24);
            Assert.Equal(lines.Length, lines.Distinct().Count());
            Assert.All(lines, l => Assert.Contains("{0}", l));
            Assert.All(lines, l => Assert.Contains("Redemption", string.Format(l, "Redemption")));
        }
    }

    [Fact]
    public void The_town_named_is_the_one_whose_reach_holds_the_dealer()
    {
        DealerTown stack = new("Stack", new Vector3(0, 0, 0), 1000), squin = new("Squin", new Vector3(1500, 0, 0), 1000);

        Assert.Equal("Squin", DealerTowns.At([stack, squin], new Vector3(1000, 0, 0)));
        Assert.Equal("Stack", DealerTowns.At([stack, squin], new Vector3(400, 0, 0)));
        Assert.Null(DealerTowns.At([stack, squin], new Vector3(0, 0, 5000)));
    }

    #endregion

    #region Talk

    [Theory]
    [InlineData(Mission.Market, TripLeg.Going, Errand.Market)]
    [InlineData(Mission.Rent, TripLeg.Going, Errand.Rent)]
    [InlineData(Mission.Rent, TripLeg.Fetching, Errand.Rent)]
    [InlineData(Mission.MineStone, TripLeg.Working, Errand.Mine)]
    [InlineData(Mission.MineIron, TripLeg.Going, Errand.Mine)]
    [InlineData(Mission.Market, TripLeg.Returning, Errand.Home)]
    [InlineData(Mission.LawEnforcement, TripLeg.Going, Errand.Law)]
    [InlineData(Mission.LawEnforcement, TripLeg.Returning, Errand.Home)]
    [InlineData(Mission.None, TripLeg.Going, Errand.None)]
    public void A_caravan_slaves_errand_follows_the_trip(Mission mission, TripLeg leg, Errand errand) =>
        Assert.Equal(errand, new CaravanTrip(mission, leg, null, null, false).Errand);

    [Fact]
    public void The_town_token_names_the_slaves_trip_town_and_leaves_other_tokens_alone()
    {
        var errands = new CaravanErrands(new Dictionary<CharacterId, CaravanTrip>(), new Dictionary<ulong, CaravanTrip>
        {
            [7] = new(Mission.Market, TripLeg.Going, "Stack", null, false),
            [8] = new(Mission.Market, TripLeg.Going, null, null, true),
        });

        Assert.Equal("Stack", errands.Token(CaravanErrands.TownToken, 7));
        Assert.Equal(CaravanErrands.NoTown, errands.Token(CaravanErrands.TownToken, 8));
        Assert.Equal(CaravanErrands.NoTown, errands.Token(CaravanErrands.TownToken, 9));
        Assert.Null(errands.Token("OTHER_TOKEN", 7));
        Assert.Equal(Errand.Market, errands.ErrandOf(7));
        Assert.Equal(Errand.None, errands.ErrandOf(9));
    }

    [Fact]
    public void Every_errand_has_lines_for_anyone_and_for_a_hiver_who_says_this_one()
    {
        var errands = Enum.GetValues<Errand>().Where(e => e != Errand.None).ToList();

        Assert.Equal(errands.Order(), Lines.CaravanOpening.Keys.Order());
        Assert.All(Lines.CaravanOpening.Values, lines =>
        {
            Assert.True(lines.Anyone.Length >= 6);
            Assert.True(lines.Hive.Length >= 3);
            Assert.All(lines.Hive, l => Assert.Contains("this one", l, StringComparison.OrdinalIgnoreCase));
            Assert.All(lines.Anyone.Concat(lines.Hive), l => Assert.DoesNotMatch("[-;–—]", l.Replace("/OPENARMS_TOWN/", "")));
        });
        Assert.All(Lines.CaravanOpening.Values.SelectMany(l => l.Anyone.Concat(l.Hive)).Where(l => l.Contains('/')),
            l => Assert.Contains("/" + CaravanErrands.TownToken + "/", l));
    }

    [Fact]
    public void Each_errand_has_a_root_over_the_captive_root_and_a_hivers_root_over_that()
    {
        var records = PrisonerDialogue.Build();
        var captive = records.Single(r => r.Name == "Open Arms: captive, not secured");
        int captiveScore = captive.Ints["score bonus"];
        var errandCondition = records.Single(r => r.RecordType == FcsRecordType.DialogAction && r.Ints.GetValueOrDefault("condition name") == CaravanErrands.OnErrand);

        foreach (var errand in Lines.CaravanOpening.Keys)
        {
            var anyone = records.Single(r => r.Name == $"Open Arms: caravan, {errand}");
            var hive = records.Single(r => r.Name == $"Open Arms: caravan, {errand}, hive");

            Assert.Equal(captiveScore + 1, anyone.Ints["score bonus"]);
            Assert.Equal(captiveScore + 2, hive.Ints["score bonus"]);
            Assert.Contains(anyone.References["conditions"], c => c.TargetStringId == errandCondition.StringId && c.Value0 == (int)errand);
            Assert.Equal(anyone.References["conditions"].Count + 1, hive.References["conditions"].Count);
            Assert.True(Id(anyone) > Id(captive), "made after every other root, so their ids stay");
        }
    }

    /// <summary>
    /// A record's number.
    /// </summary>
    static int Id(FcsRecord record) => int.Parse(record.StringId[..record.StringId.IndexOf('-')]);

    #endregion
}
