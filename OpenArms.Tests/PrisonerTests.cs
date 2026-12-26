using System.Numerics;
using Meitou.Data;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using OpenArms.Overseeing;
using OpenArms.Prisoners;
using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The Prisoners window (docs/open-arms.md "Prisoners window"): its records of work hours, mood and income, their view across the network, and what
/// the window and its town panel line make of them.
/// </summary>
public sealed class PrisonerTests
{
    #region Records

    [Fact]
    public void Work_hours_add_up_by_job_and_rank_most_first()
    {
        var records = new PrisonerRecords();
        records.Worked(1, 10, Jobs.Building("well"), 2);
        records.Worked(1, 10, Jobs.Building("farm"), 3);
        records.Worked(1, 11, Jobs.Building("well"), 4);
        records.Worked(1, 11, Jobs.Loan, 0);

        var town = Views.Of(records, 11, new Dictionary<int, IReadOnlyList<string>> { [1] = ["desk"] }).Towns[1];

        Assert.Equal([new JobHours(Jobs.Building("well"), 6), new JobHours(Jobs.Building("farm"), 3)], town.Jobs);
        Assert.Equal([5.0, 4.0], town.Days.Select(d => d.Hours));
    }

    [Fact]
    public void Only_the_last_30_days_are_kept()
    {
        var records = new PrisonerRecords();
        records.Worked(1, 0, Jobs.Loan, 1);
        records.Worked(1, 29, Jobs.Loan, 1);
        records.Earned(2, 0, Income.Sale, 500);
        records.Earned(2, 29, Income.Sale, 200);

        records.Trim(29);
        Assert.Equal([0L, 29L], records.Towns[1].Keys);

        records.Trim(30);
        Assert.Equal([29L], records.Towns[1].Keys);
        Assert.Equal([29L], records.Income[2].Keys);

        records.Trim(60);
        Assert.Empty(records.Towns);
        Assert.Empty(records.Income);
    }

    [Fact]
    public void A_days_mood_averages_its_samples_and_keeps_the_peak_and_the_last_counts()
    {
        var records = new PrisonerRecords();
        records.Sample(1, 3, [new Captive(10, 60), new Captive(30, 40), new Captive(null, 80)]);
        records.Sample(1, 3, [new Captive(40, 50)]);

        var day = records.Towns[1][3];
        Assert.Equal(30, day.Volatility);
        Assert.Equal(55, day.Resistance);
        Assert.Equal(40, day.Peak);
        Assert.Equal(1, day.Held);
        Assert.Equal(1, day.Restless);
    }

    [Theory]
    [InlineData(25, false)]
    [InlineData(25.5, true)]
    public void A_slave_is_restless_past_the_rebellion_threshold(double volatility, bool restless) =>
        Assert.Equal(restless, PrisonerRecords.Restless(volatility));

    [Fact]
    public void Money_is_booked_by_faction_day_and_kind_and_nothing_for_no_faction()
    {
        var records = new PrisonerRecords();
        records.Earned(2, 4, Income.Rent, 400);
        records.Earned(2, 4, Income.Rent, 400);
        records.Earned(2, 4, Income.Bounty, 3000);
        records.Earned(-1, 4, Income.Sale, 900);
        records.Earned(2, 4, Income.Sale, 0);

        var line = Assert.Single(Views.Of(records, 4, new Dictionary<int, IReadOnlyList<string>>()).Income[2]);
        Assert.Equal(new IncomeLine(4, 800, 0, 3000), line);
        Assert.Equal(3800, line.Total);
        Assert.False(records.Income.ContainsKey(-1));
    }

    [Fact]
    public void The_records_survive_a_save()
    {
        var records = new PrisonerRecords();
        records.Worked(1, 7, Jobs.Of(Mission.MineCopper), 2.5);
        records.Sample(1, 7, [new Captive(26, 70)]);
        records.Earned(2, 7, Income.Sale, 1200);
        using var stream = new MemoryStream();
        records.Write(new BinaryWriter(stream));
        stream.Position = 0;

        var read = new PrisonerRecords();
        read.Read(new BinaryReader(stream));

        var day = read.Towns[1][7];
        Assert.Equal(2.5, day.Hours[Jobs.Of(Mission.MineCopper)]);
        Assert.Equal((26.0, 70.0, 26.0, 1, 1), (day.Volatility!.Value, day.Resistance!.Value, day.Peak, day.Held, day.Restless));
        Assert.Equal(1200, read.Income[2][7].Cats[(int)Income.Sale]);
    }

    [Fact]
    public void A_newer_save_layout_leaves_the_records_empty()
    {
        var read = new PrisonerRecords();
        read.Read(new BinaryReader(new MemoryStream([99])));

        Assert.Empty(read.Towns);
        Assert.Empty(read.Income);
    }

    #endregion

    #region Earnings and the system

    [Fact]
    public void Payments_are_kept_per_world_until_taken()
    {
        using var one = NewWorld();
        using var two = NewWorld();
        Earnings.Add(one, 2, Income.Rent, 400);
        Earnings.Add(one, -1, Income.Rent, 400);
        Earnings.Add(two, 2, Income.Sale, 0);

        Assert.Equal([(2, Income.Rent, 400L)], Earnings.Take(one));
        Assert.Empty(Earnings.Take(one));
        Assert.Empty(Earnings.Take(two));
    }

    [Fact]
    public void The_system_books_payments_lists_each_bases_desks_and_saves()
    {
        using var world = NewWorld();
        var town = world.Buildings.AddTown(Vector3.Zero, Host, "Jetsom");
        world.Buildings.Add(new BuildSite { Id = "desk", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [], Town = town.Number });
        world.Buildings.Add(new BuildSite { Id = "theirs", Record = DeskRecords.Desk, Owner = 9, Complete = true, Materials = [], Town = town.Number });
        world.GameHours = 24 * 5 + 3;
        var overseers = new OverseerSystem(new GameDatabase(), () => new CaptiveLedger());
        var system = new PrisonerSystem(() => overseers, () => new CaptiveLedger());
        Earnings.Add(world, Host, Income.Bounty, 2500);

        system.SlowWorld(world);

        var view = Assert.IsType<PrisonerView>(system.Publish(world));
        Assert.Equal(5, view.Today);
        Assert.Equal(["desk"], view.Towns[town.Number].Desks);
        Assert.Equal(new IncomeLine(5, 0, 0, 2500), Assert.Single(view.Income[Host]));

        using var stream = new MemoryStream();
        system.Write(stream);
        stream.Position = 0;
        var loaded = new PrisonerSystem(() => overseers, () => new CaptiveLedger());
        loaded.Read(stream);
        Assert.Equal(2500, loaded.Records.Income[Host][5].Cats[(int)Income.Bounty]);
    }

    [Fact]
    public void A_desk_in_no_base_or_of_no_player_is_left_out()
    {
        using var world = NewWorld();
        world.Buildings.Add(new BuildSite { Id = "loose", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        var town = world.Buildings.AddTown(new Vector3(5000, 0, 5000), 9, "Theirs");
        world.Buildings.Add(new BuildSite { Id = "theirs", Record = DeskRecords.Desk, Owner = 9, Complete = true, Materials = [], Town = town.Number });

        Assert.Empty(PrisonerSystem.DesksByTown(world));
    }

    #endregion

    #region Network

    [Fact]
    public void The_view_crosses_whole()
    {
        var view = new PrisonerView
        {
            Today = 12,
            Towns = new Dictionary<int, TownHistory>
            {
                [3] = new(["desk"], [new JobHours(Jobs.Loan, 8)], [new MoodDay(11, 30.5, null, 41, 4, 2, 6.5), new MoodDay(12, null, 60, 0, 1, 0, 0)]),
            },
            Income = new Dictionary<int, IReadOnlyList<IncomeLine>> { [2] = [new IncomeLine(12, 400, 900, 0)] },
        };
        var codec = new PrisonerViewCodec();
        using var stream = new MemoryStream();
        codec.Write(new BinaryWriter(stream), view);
        codec.Write(new BinaryWriter(stream), view);
        stream.Position = 0;

        var reader = new BinaryReader(stream);
        foreach (var read in new[] { codec.Read(reader), codec.Read(reader) })
        {
            Assert.Equal(12, read.Today);
            var town = read.Towns[3];
            Assert.Equal(["desk"], town.Desks);
            Assert.Equal(view.Towns[3].Jobs, town.Jobs);
            Assert.Equal(view.Towns[3].Days, town.Days);
            Assert.Equal(view.Income[2], read.Income[2]);
            Assert.Equal((1, 0), (town.Held, town.Restless));
        }
    }

    #endregion

    #region Window

    [Fact]
    public void The_town_line_shows_only_on_a_players_base_with_a_desk()
    {
        var history = new TownHistory(["desk"], [], []);
        var records = new PrisonerView { Towns = new Dictionary<int, TownHistory> { [1] = history, [2] = new([], [], []) } };

        Assert.Same(history, PrisonerUi.Line(records, 1, owned: true));
        Assert.Null(PrisonerUi.Line(records, 1, owned: false));
        Assert.Null(PrisonerUi.Line(records, 2, owned: true));
        Assert.Null(PrisonerUi.Line(records, 3, owned: true));
        Assert.Equal("4 held, 1 restless", PrisonerWindow.Counts(4, 1));
    }

    [Fact]
    public void A_cage_moves_only_to_another_desk_that_reaches_it_and_has_room()
    {
        var full = Desk("full", Enumerable.Range(0, Overseeing.Desk.MaxPens).Select(i => "f" + i).ToArray(), "cage");
        var here = Desk("here", ["cage"], "cage");
        var there = Desk("there", [], "cage");
        var far = Desk("far", []);
        DeskView[] desks = [full, here, there, far];

        Assert.Equal([there], PrisonerWindow.Targets(desks, "here", "cage"));
        Assert.Equal([here, there], PrisonerWindow.Targets(desks, "", "cage"));
    }

    [Fact]
    public void The_free_cages_are_those_no_desk_runs_each_once()
    {
        var one = Desk("one", ["run"], "run", "free", "b-free");
        var two = Desk("two", [], "free", "b-free");
        var cages = PrisonerWindow.FreeCages([one, two]);

        Assert.Equal(["b-free", "free"], cages.Select(c => c.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_cages_row_shows_volatility_only_for_a_slave()
    {
        var slave = Pen("cage", "Rook", enslaved: true, (30, 70));
        var prisoner = Pen("cell", "Lark", enslaved: false, (10, 90));
        var empty = Pen("pole", "", enslaved: false, null);

        Assert.Equal(["Cage cage", "Rook", "yes", "none", "", "Locked in", "30", "70"], PrisonerWindow.PenCells(slave));
        Assert.Equal(["Cage cell", "Lark", "no", "none", "", "Locked in", "", "90"], PrisonerWindow.PenCells(prisoner));
        Assert.Equal(["Cage pole", "nobody", "", "", "", "Locked in", "", ""], PrisonerWindow.PenCells(empty));
    }

    [Fact]
    public void A_cages_bounty_cell_adds_up_the_bounties_and_its_tooltip_names_each_faction()
    {
        var wanted = Pen("cell", "Lark", enslaved: false, null) with { Bounties = [new("Holy Nation", 5000), new("United Cities", 1200)] };

        Assert.Equal("c.6200", PrisonerWindow.PenCells(wanted)[3]);
        Assert.Equal("Wanted by:\nHoly Nation: c.5000\nUnited Cities: c.1200", PrisonerWindow.PenTips(wanted)[3]);
        Assert.Equal("", PrisonerWindow.PenTips(Pen("pole", "", enslaved: false, null))[3]);
    }

    [Fact]
    public void Income_sums_the_kept_days_and_today()
    {
        IncomeLine[] lines = [new(3, 400, 0, 0), new(5, 400, 1200, 2500)];

        var (days, today) = PrisonerWindow.IncomeTotals(lines, 5);
        Assert.Equal((800L, 1200L, 2500L, 4500L), (days.Rent, days.Sale, days.Bounty, days.Total));
        Assert.Equal(lines[1], today);
        Assert.Equal(0, PrisonerWindow.IncomeTotals(lines, 6).Today.Total);
    }

    [Fact]
    public void The_trend_compares_the_newest_day_with_a_week_before()
    {
        MoodDay Day(long day, double? volatility) => new(day, volatility, null, volatility ?? 0, 1, 0, 0);

        Assert.Equal("No slave's volatility read yet.", PrisonerWindow.Trend([Day(1, null)]));
        Assert.Equal("Average volatility 12.0", PrisonerWindow.Trend([Day(1, 12)]));
        Assert.Equal("Average volatility 20.0, rising since day 3 (+8)", PrisonerWindow.Trend([Day(2, 12), Day(5, 15), Day(9, 20)]));
        Assert.Equal("Average volatility 11.5, steady since day 1 (-0.5)", PrisonerWindow.Trend([Day(0, 12), Day(3, 11.5)]));
        Assert.Equal("Average volatility 4.0, falling since day 1 (-8)", PrisonerWindow.Trend([Day(0, 12), Day(3, 4)]));
    }

    [Fact]
    public void Jobs_are_named_by_building_mission_or_loan()
    {
        Assert.Equal("Rented out", Jobs.Name(Jobs.Loan, null));
        Assert.Equal("well", Jobs.Name(Jobs.Building("well"), new GameDatabase()));
        Assert.Equal("Mining iron with the caravan", Jobs.Name(Jobs.Of(Mission.MineIron), null));
        Assert.Equal("Working with the caravan", Jobs.Name(Jobs.Of(Mission.Rent), null));
        Assert.Equal("5.5 h", PrisonerWindow.HoursText(5.5));
        Assert.Equal("12 h", PrisonerWindow.HoursText(12.2));
    }

    #endregion

    #region Helpers

    const int Host = 2;

    static World NewWorld()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        return world;
    }

    static DeskView Desk(string site, string[] pens, params string[] reach) =>
        new(site, site, "", [.. pens.Select(p => Pen(p, "", false, null))], [.. reach.Select(c => new CageChoice(c, c, "", pens.Contains(c) ? site : "", pens.Contains(c)))], []);

    static PenView Pen(string cage, string slave, bool enslaved, (double, double)? numbers) =>
        new(cage, "Cage " + cage, "", "Cage", 10, true, LockResult.None, slave, DeskViews.LockedIn, numbers, null, null, null, 7, 19, Enslaved: enslaved);

    #endregion
}
