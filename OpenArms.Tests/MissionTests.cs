using Meitou.Simulation.Factions;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// Overseer missions (docs/open-arms.md "Missions"): the jobs the desk offers, when a desk sets out, which nodes a miner digs, which pens go,
/// fighting back on a trip, and saving a trip.
/// </summary>
public sealed class MissionTests
{
    #region No dealer

    [Theory]
    [InlineData(Mission.Market, true)]
    [InlineData(Mission.Rent, true)]
    [InlineData(Mission.LawEnforcement, true)]
    [InlineData(Mission.MineIron, false)]
    [InlineData(Mission.None, false)]
    public void Only_sales_loans_and_hand_ins_need_someone_to_go_to(Mission mission, bool deals) => Assert.Equal(deals, Missions.Deals(mission));

    [Theory]
    [InlineData(24 * 3 + 5.9, -1, false)]
    [InlineData(24 * 3 + 6, -1, true)]
    [InlineData(24 * 3 + 11.9, 2, true)]
    [InlineData(24 * 3 + 8, 3, false)]
    [InlineData(24 * 3 + 12, -1, false)]
    [InlineData(24 * 4 + 7, 3, true)]
    public void An_overseer_with_nobody_to_deal_with_says_so_once_each_morning(double hours, int toldDay, bool tells) =>
        Assert.Equal(tells, Missions.Tells(hours, toldDay));

    [Fact]
    public void The_desk_names_what_the_mission_lacks()
    {
        Assert.StartsWith("No slaver to sell to.", Missions.Problem(Mission.Market));
        Assert.StartsWith("No one to rent slaves to.", Missions.Problem(Mission.Rent));
        Assert.StartsWith("No jail to hand prisoners in at.", Missions.Problem(Mission.LawEnforcement));
        Assert.Equal(10, Lines.OverseerNoJail.Length);
        Assert.NotEmpty(Lines.OverseerNoSlaver);
        Assert.NotEmpty(Lines.OverseerNoBorrower);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-80, false)]
    public void A_dealer_who_takes_the_overseer_for_an_enemy_is_no_dealer(int relation, bool friendly)
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var relations = FactionRelations.Build([Faction("slavers", [("player", relation)]), Faction("player", [("slavers", relation)])]);
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "overseer", Faction = 1 }, 0);
        var dealer = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "slaver", Faction = 0 }, 0);

        Assert.Equal(friendly, Missions.Friendly(world, relations, overseer, dealer));
    }

    [Fact]
    public void A_roaming_squad_borrows_no_slaves_and_a_pinned_or_settled_one_may()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Platoons.Add(new Platoon { Id = world.Platoons.NextId(), Origin = 0, TemplateId = "patrol", Key = 1, Faction = 0, SquadId = 7 });
        world.Platoons.Add(new Platoon
        {
            Id = world.Platoons.NextId(), Origin = 0, TemplateId = "unloaded", Key = 2, Faction = 0,
        });

        var roaming = Missions.Roaming(world);

        Assert.Equal([7], roaming);
    }

    /// <summary>
    /// A faction with its relations to others by id.
    /// </summary>
    static FactionData Faction(string id, (string, int)[] relations) =>
        new() { Id = id, Name = id, Relations = relations.ToDictionary(r => r.Item1, r => r.Item2) };

    #endregion

    #region Jobs

    [Fact]
    public void The_desk_offers_the_overseer_job_and_one_job_per_mission()
    {
        var offers = Missions.Offers().ToList();

        Assert.Equal(6, offers.Count);
        Assert.All(offers, o => Assert.Equal([DeskRecords.Desk], o.Buildings));
        Assert.Equal("Work as: market overseer", offers[0].Caption);
        Assert.True(Missions.IsOverseer(OverseerJob.Type));
        Assert.All(Missions.Jobs, j => Assert.True(Missions.IsOverseer(j.Type)));
        Assert.Equal(Mission.Rent, Missions.MissionOf((Meitou.Data.Gameplay.Ai.TaskType)Missions.RentType));
        Assert.Equal(Mission.None, Missions.MissionOf(OverseerJob.Type));
        Assert.Equal("Work as: law enforcement", offers[5].Caption);
        Assert.Equal(Mission.LawEnforcement, Missions.MissionOf((Meitou.Data.Gameplay.Ai.TaskType)Missions.LawType));
    }

    [Fact]
    public void Every_offer_on_the_desk_is_one_the_game_accepts()
    {
        var offers = Missions.Offers().Append(OverseerJob.Offer()).Append(GuardJob.Offer());

        Assert.All(offers, o => Assert.Null(o.Refusal()));
    }

    [Fact]
    public void The_job_types_are_listed_in_the_readme()
    {
        Assert.Subset(NumbersTests.Listed(), Missions.Jobs.Select(j => (int)j.Type).ToHashSet());
    }

    #endregion

    #region Rules

    [Theory]
    [InlineData(Mission.Market, 1, 0, false, true)]
    [InlineData(Mission.Market, 0, 0, true, false)]
    [InlineData(Mission.Rent, 2, 0, false, true)]
    [InlineData(Mission.Rent, 0, 1, false, true)]
    [InlineData(Mission.Rent, 0, 0, true, false)]
    [InlineData(Mission.MineIron, 1, 0, true, true)]
    [InlineData(Mission.MineIron, 1, 0, false, false)]
    [InlineData(Mission.MineStone, 0, 0, true, false)]
    [InlineData(Mission.LawEnforcement, 1, 0, false, true)]
    [InlineData(Mission.LawEnforcement, 0, 2, true, false)]
    [InlineData(Mission.None, 3, 3, true, false)]
    public void A_desk_sets_out_with_slaves_to_sell_or_lend_a_loan_to_fetch_or_work_hours_at_the_node(Mission mission, int ready, int loansOver,
        bool workHours, bool setsOut)
    {
        Assert.Equal(setsOut, Missions.ShouldSetOut(mission, ready, loansOver, workHours));
    }

    [Theory]
    [InlineData(Mission.MineCopper, false, 0, true, "No slave goes mining")]
    [InlineData(Mission.MineIron, true, 0, true, "No caravan slave can go mining")]
    [InlineData(Mission.MineStone, true, 2, false, "Mining waits")]
    [InlineData(Mission.MineCopper, true, 1, true, null)]
    [InlineData(Mission.Market, false, 0, false, null)]
    [InlineData(Mission.None, false, 0, false, null)]
    public void A_mining_desk_says_why_its_caravan_stays_home(Mission mission, bool caravanPens, int ready, bool workHours, string? starts)
    {
        string? why = Missions.StaysHome(mission, caravanPens, ready, workHours);

        if (starts is null) Assert.Null(why);
        else Assert.StartsWith(starts, why);
    }

    [Fact]
    public void Only_a_mining_desk_says_it_found_no_node_and_names_its_ore()
    {
        Assert.StartsWith("No copper", Missions.NoNode(Mission.MineCopper));
        Assert.StartsWith("No iron", Missions.NoNode(Mission.MineIron));
        Assert.StartsWith("No stone", Missions.NoNode(Mission.MineStone));
        Assert.Null(Missions.NoNode(Mission.Rent));
    }

    [Theory]
    [InlineData(50, Pace.Lead, Pace.Lead)]
    [InlineData(200, Pace.Lead, Pace.Wait)]
    [InlineData(400, Pace.Lead, Pace.GoBack)]
    [InlineData(100, Pace.Wait, Pace.Wait)]
    [InlineData(60, Pace.Wait, Pace.Lead)]
    [InlineData(400, Pace.Wait, Pace.GoBack)]
    [InlineData(200, Pace.GoBack, Pace.GoBack)]
    [InlineData(70, Pace.GoBack, Pace.Lead)]
    public void An_overseer_waits_for_a_slave_that_fell_behind_and_walks_back_to_one_far_behind(float farthest, Pace was, Pace pace)
    {
        Assert.Equal(pace, Missions.PaceFor(farthest, was));
    }

    [Theory]
    [InlineData(10.0, 10.2, false)]
    [InlineData(10.0, 10.3, true)]
    public void An_overseer_fetches_a_slave_it_could_not_gather_in_a_quarter_hour(double since, double now, bool givesUp)
    {
        Assert.Equal(givesUp, Missions.GivesUp(since, now));
    }

    [Theory]
    [InlineData(0.05, 500f, false, CarryStep.Lift)]
    [InlineData(0.1, 500f, false, CarryStep.Lift)]
    [InlineData(0.15, 150f, false, CarryStep.Move)]
    [InlineData(0.15, 200f, false, CarryStep.Move)]
    [InlineData(0.15, 250f, false, CarryStep.Leave)]
    [InlineData(0.05, 5f, true, CarryStep.Lift)]
    [InlineData(0.15, 5f, true, CarryStep.End)]
    [InlineData(double.PositiveInfinity, 100f, false, CarryStep.Move)]
    public void An_overseer_picks_up_a_slave_moves_it_beside_itself_when_it_comes_no_nearer_or_leaves_one_too_far(double hours, float distance,
        bool moved, CarryStep step)
    {
        Assert.Equal(step, SlaveCarry.StepFor(hours, distance, moved));
    }

    [Theory]
    [InlineData(true, 60f, true)]
    [InlineData(true, 50f, true)]
    [InlineData(true, 40f, false)]
    [InlineData(false, 500f, false)]
    public void An_overseer_puts_a_carried_slave_down_once_it_can_walk_off_the_spot_it_was_lifted_from(bool canWalk, float carried, bool putsDown)
    {
        Assert.Equal(putsDown, SlaveCarry.PutsDown(canWalk, carried));
    }

    [Theory]
    [InlineData(Mission.MineCopper, "Copper", true)]
    [InlineData(Mission.MineIron, "Raw Iron", true)]
    [InlineData(Mission.MineStone, "Raw Stone", true)]
    [InlineData(Mission.MineStone, "Raw Iron", false)]
    [InlineData(Mission.Market, "Raw Iron", false)]
    public void A_miner_digs_the_node_whose_output_names_its_ore(Mission mission, string item, bool digs)
    {
        Assert.Equal(digs, Missions.Digs(mission, item));
    }

    [Theory]
    [InlineData(Mission.None, false, true, true)]
    [InlineData(Mission.None, false, false, false)]
    [InlineData(Mission.Market, false, true, false)]
    [InlineData(Mission.Market, true, true, true)]
    [InlineData(Mission.Market, true, false, false)]
    public void A_pen_on_caravan_duty_goes_when_the_player_sends_it_or_a_mission_is_on_its_trip(Mission mission, bool trip, bool follows, bool goes)
    {
        var desk = new Desk("desk") { Mission = mission, JobMission = mission, Trip = trip };

        Assert.Equal(goes, desk.Goes(new Pen("cage") { Follows = follows }));
    }

    [Fact]
    public void Only_the_pens_of_todays_mission_go_and_go_with_the_overseer_follows_its_job()
    {
        var desk = new Desk("desk") { Mission = Mission.MineCopper, JobMission = Mission.None, Trip = true };
        Pen copper = new("a") { Caravan = CaravanKind.MineCopper }, rent = new("b") { Caravan = CaravanKind.Rent }, follow = new("c") { Caravan = CaravanKind.Follow },
            home = new("d");
        desk.Pens.AddRange([copper, rent, follow, home]);

        Assert.Equal((true, false, false, false), (desk.Goes(copper), desk.Goes(rent), desk.Goes(follow), desk.Goes(home)));
        Assert.Equal([Mission.MineCopper, Mission.Rent], desk.CaravanMissions());
        desk.JobMission = Mission.Market;
        Assert.Equal([Mission.MineCopper, Mission.Rent, Mission.Market], desk.CaravanMissions());
        Assert.Equal(Mission.LawEnforcement, Missions.MissionOf(CaravanKind.Police));
        Assert.Equal(Mission.Market, Missions.MissionOf(CaravanKind.Sell));
    }

    [Fact]
    public void The_overseer_takes_the_missions_in_turn_with_a_day_of_base_work_between()
    {
        var days = new List<string>();
        (int turn, bool baseDay) = (-1, false);
        for (int i = 0; i < 5; i++)
        {
            (turn, baseDay) = Missions.Next(turn, baseDay, 2, baseWork: true);
            days.Add(baseDay ? "base" : turn.ToString());
        }

        Assert.Equal(["base", "0", "base", "1", "base"], days);

        (turn, baseDay) = (-1, false);
        days.Clear();
        for (int i = 0; i < 3; i++)
        {
            (turn, baseDay) = Missions.Next(turn, baseDay, 2, baseWork: false);
            days.Add(baseDay ? "base" : turn.ToString());
        }

        Assert.Equal(["0", "1", "0"], days);
        Assert.Equal((-1, true), Missions.Next(-1, false, 0, true));
    }

    [Fact]
    public void The_towns_offered_are_those_in_range_nearest_first_and_always_the_nearest()
    {
        DealerTown near = new("Near", new(1000, 0, 0), 500, "n"), far = new("Far", new(200000, 0, 0), 500, "f"), mid = new("Mid", new(5000, 0, 0), 500, "m");

        Assert.Equal(["n", "m"], DealerTowns.InRange([far, near, mid], default, 110000, 12).Select(t => t.Id));
        Assert.Equal(["f"], DealerTowns.InRange([far], default, 110000, 12).Select(t => t.Id));
        Assert.Equal(["n"], DealerTowns.InRange([far, near, mid], default, 110000, 1).Select(t => t.Id));
        Assert.True(near.Holds(new(1400, 0, 0)));
        Assert.False(near.Holds(new(1600, 0, 0)));
    }

    [Fact]
    public void A_renting_overseer_looks_11_km_out()
    {
        Assert.Equal(110000, Missions.RentRange);
    }

    #endregion

    #region Setting out

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, false)]
    public void Only_a_slave_out_already_or_in_locked_irons_counts_toward_setting_out(bool outAlready, bool irons, bool leaves) =>
        Assert.Equal(leaves, Missions.CanLeave(outAlready, irons));

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(750, false)]
    public void A_deal_that_sold_or_lent_nobody_sends_the_overseer_home_to_rest(long dealt, bool rests) =>
        Assert.Equal(rests, Missions.RestsAfter(dealt));

    #endregion

    #region Fighting

    [Theory]
    [InlineData(true, false, true, Defence.Stop)]
    [InlineData(true, true, true, Defence.Stop)]
    [InlineData(true, false, false, Defence.Wait)]
    [InlineData(true, true, false, Defence.Wait)]
    [InlineData(false, true, false, Defence.Resume)]
    [InlineData(false, true, true, Defence.Resume)]
    [InlineData(false, false, true, Defence.None)]
    [InlineData(false, false, false, Defence.None)]
    public void An_attacked_overseer_drops_the_trips_order_fights_and_then_goes_on(bool attacked, bool fighting, bool ordered, Defence expected) =>
        Assert.Equal(expected, Missions.DefenceFor(attacked, fighting, ordered));

    [Fact]
    public void A_new_trip_is_not_fighting()
    {
        Assert.False(new Trip(TripLeg.Going, 0).Fighting);
    }

    #endregion

    #region Interrupting

    [Theory]
    [InlineData(false, 0.01, false, false)]
    [InlineData(false, 0.02, false, true)]
    [InlineData(false, 0.5, true, false)]
    [InlineData(false, 1.0, true, true)]
    [InlineData(true, 0.0, true, true)]
    public void An_overseer_stopped_by_another_order_is_sent_on_as_soon_as_it_stands(bool moved, double since, bool walking, bool resends) =>
        Assert.Equal(resends, Missions.Resends(moved, since, walking));

    [Fact]
    public void Only_turning_the_overseers_jobs_off_ends_its_trip()
    {
        using var world = new Meitou.Simulation.World(new Meitou.Simulation.WorldSettings { Seed = 3, PublishSnapshots = false },
            new Meitou.Simulation.OpenGroundWalkability((_, _) => 0));
        var cold = new Meitou.Simulation.CharacterCold { Name = "Taban", Orders = Meitou.Simulation.Player.CharacterOrders.Jobs };
        var taban = world.Characters.Spawn(new Meitou.Simulation.CharacterHot { Health = 100 }, cold, 0);

        Assert.True(Missions.JobsOn(world, taban));

        cold.Orders = 0;
        Assert.False(Missions.JobsOn(world, taban));
    }

    #endregion

    #region Saving

    [Fact]
    public void Saving_keeps_a_desk_on_its_trip()
    {
        var board = new OverseerBoard();
        board.AddPen("desk", "cage");
        board.Desks["desk"].Trip = true;

        using var stream = new MemoryStream();
        board.Write(stream);
        stream.Position = 0;
        var loaded = new OverseerBoard();
        loaded.Read(stream);

        Assert.True(loaded.Desks["desk"].Trip);
        Assert.Single(loaded.Desks["desk"].Pens);
    }

    [Fact]
    public void Desks_saved_before_missions_are_on_no_trip()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(4);
            w.Write(1);
            w.Write("desk");
            w.Write(1);
            foreach (string text in (string[])["cage", "Pen", "mine", ""]) w.Write(text);
            foreach (int value in (int[])[7, 19, 30]) w.Write(value);
            w.Write(false);
            w.Write(5UL);
            w.Write((byte)Ration.Full);
            w.Write(true);
            w.Write(false);
            w.Write(130.5);
            w.Write(42UL);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        var desk = board.Desks["desk"];
        Assert.False(desk.Trip);
        Assert.Equal((true, 130.5, 42UL), (desk.Pens[0].Follows, desk.Pens[0].LoanUntil, desk.Pens[0].Borrower));
    }

    #endregion
}
