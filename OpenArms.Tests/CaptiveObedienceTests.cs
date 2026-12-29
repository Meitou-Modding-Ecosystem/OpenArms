using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;
using OpenArms.Captivity;

namespace OpenArms.Tests;

/// <summary>
/// What a slave under its guards counts as (docs/open-arms.md "Playing as a slave"): walking where they sent it, fighting for its master, led out
/// of its cell by the game's slave work, at its day's work; and how long a chase goes on.
/// </summary>
public sealed class CaptiveObedienceTests
{
    static readonly CharacterId Slave = new(7, 1);

    static RunningTask Run(TaskType row, TaskSource source = TaskSource.Order, long tick = 10) =>
        new(CharacterTask.Follow, row, source, -1, CharacterId.None, null, tick);

    [Fact]
    public void A_walk_its_guards_ordered_is_obeying_and_a_later_order_of_the_players_is_not()
    {
        var orders = new CaptivityOrders();
        var ours = Run(TaskType.MoveCusOrdered);
        orders.Gave(Slave, ours);

        Assert.True(orders.Ours(Slave, ours));
        Assert.True(orders.Ours(Slave, Run(TaskType.MoveCusOrdered)));
        Assert.False(orders.Ours(Slave, Run(TaskType.MoveCusOrdered, tick: 11)));
        Assert.False(orders.Ours(Slave, null));
        Assert.False(orders.Ours(new CharacterId(8, 1), ours));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void Only_an_order_none_of_ours_started_is_the_players(bool order, bool ours, bool players) =>
        Assert.Equal(players, CaptivityOrders.PlayersOrder(order, ours));

    [Fact]
    public void Obeying_the_guards_walk_lets_a_slave_far_from_its_minder_be()
    {
        bool obeying = Minder.Obeys(obeysState: true, hasJob: true, CaptivityOrders.PlayersOrder(order: true, ours: true));

        Assert.False(Minder.Escaping(Minder.Reach * 5, obeying));
    }

    [Fact]
    public void The_record_of_orders_starts_again_when_full()
    {
        var orders = new CaptivityOrders();
        for (int i = 0; i < CaptivityOrders.Most; i++) orders.Gave(new CharacterId(i, 1), Run(TaskType.MoveCusOrdered));

        var newcomer = new CharacterId(CaptivityOrders.Most, 1);
        orders.Gave(newcomer, Run(TaskType.MoveCusOrdered));

        Assert.True(orders.Ours(newcomer, Run(TaskType.MoveCusOrdered)));
        Assert.False(orders.Ours(new CharacterId(0, 1), Run(TaskType.MoveCusOrdered)));
    }

    [Theory]
    [InlineData(true, 3, 3, true)]
    [InlineData(true, 5, 3, false)]
    [InlineData(true, -1, 3, false)]
    [InlineData(false, 3, 3, false)]
    public void Only_a_fight_against_the_owners_people_is_an_escape_at_once(bool inCombat, int targetFaction, int owner, bool fights) =>
        Assert.Equal(fights, EscapeWarning.FightsOwner(inCombat, targetFaction, owner));

    [Theory]
    [InlineData(false, false, TaskType.FollowSlavemaster, TaskSource.Job, true)]
    [InlineData(false, false, TaskType.FollowSlavemaster, TaskSource.Goal, true)]
    [InlineData(true, false, TaskType.FollowSlavemaster, TaskSource.Job, false)]
    [InlineData(false, true, TaskType.FollowSlavemaster, TaskSource.Job, false)]
    [InlineData(false, false, TaskType.FollowSlavemaster, TaskSource.Order, false)]
    [InlineData(false, false, TaskType.MoveCusOrdered, TaskSource.Order, false)]
    public void A_captive_the_games_slave_work_leads_out_of_its_cell_between_roll_calls_goes_back(bool caged, bool downOrCarried, TaskType row,
        TaskSource source, bool ledOut) =>
        Assert.Equal(ledOut, CaptivitySystem.LedOut(caged, downOrCarried, row, source));

    [Fact]
    public void An_idle_captive_out_of_its_cell_is_left_to_the_player() => Assert.False(CaptivitySystem.LedOut(false, false, null, null));

    [Theory]
    [InlineData(true, false, false, null, true)]
    [InlineData(false, true, false, 50f, true)]
    [InlineData(false, true, false, CaptiveWork.NodeReach, true)]
    [InlineData(false, true, false, CaptiveWork.NodeReach + 1, false)]
    [InlineData(false, true, false, null, true)]
    [InlineData(false, true, true, 50f, false)]
    [InlineData(false, false, false, 50f, false)]
    public void A_slave_out_at_its_days_work_counts_as_working_without_a_machine_of_its_own(bool operating, bool sent, bool downOrCaged,
        float? fromMachine, bool works) =>
        Assert.Equal(works, CaptivitySystem.Works(operating, sent, downOrCaged, fromMachine));

    [Theory]
    [InlineData(10, 10.5, 2, false)]
    [InlineData(10, 10.5, 0, true)]
    [InlineData(10, 10 + CaptivityCrew.ChaseHours, 2, true)]
    [InlineData(10, 9, 2, true)]
    public void The_guards_give_up_a_chase_with_none_of_them_standing_or_after_an_hour(double since, double now, int standing, bool givesUp) =>
        Assert.Equal(givesUp, CaptivityCrew.GivesUp(since, now, standing));

    [Fact]
    public void Until_its_escort_has_come_a_captive_answers_to_its_place_guards()
    {
        Assert.Equal(3, CaptivityRules.MasterOf(Stage.Travelling, escort: 1, minder: 2, place: 3, ownerCharacters: true, escortHere: false));
        Assert.Equal(1, CaptivityRules.MasterOf(Stage.Travelling, escort: 1, minder: 2, place: 3, ownerCharacters: true, escortHere: true));
    }

    [Theory]
    [InlineData(5.9, false)]
    [InlineData(6, true)]
    [InlineData(7.9, true)]
    [InlineData(8, false)]
    [InlineData(17, false)]
    public void A_captive_down_at_roll_call_starts_its_day_only_that_morning(double hour, bool starts) =>
        Assert.Equal(starts, CaptivityRules.StartHours(hour));

    [Theory]
    [InlineData((byte)0, false)]
    [InlineData((byte)1, false)]
    [InlineData((byte)2, true)]
    [InlineData((byte)3, true)]
    public void An_ex_slave_lying_low_is_still_an_escapee_to_its_guards(byte state, bool escapee) =>
        Assert.Equal(escapee, CaptivitySystem.Escapee(state));

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void A_captive_down_or_carried_is_never_warned_or_chased(bool down, bool carried, bool helpless) =>
        Assert.Equal(helpless, EscapeWarning.Helpless(down, carried));

    [Theory]
    [InlineData(0.4f, true)]
    [InlineData(0f, false)]
    public void A_guard_catches_a_slave_only_when_it_sees_it(float view, bool spots) =>
        Assert.Equal(spots, CaptiveWorld.Spots(view));

    [Fact]
    public void The_engines_sight_ray_is_found() => Assert.True(EngineSight.Found);

    [Fact]
    public void The_ray_to_a_caged_slave_stops_short_of_its_bars()
    {
        var eye = new System.Numerics.Vector3(0, 0, 0);
        var at = new System.Numerics.Vector3(0, 0, 100);

        Assert.Equal(at, EngineSight.RayEnd(eye, at, caged: false));
        Assert.Equal(new System.Numerics.Vector3(0, 0, 100 - EngineSight.CageSlack), EngineSight.RayEnd(eye, at, caged: true));
        Assert.Equal(eye, EngineSight.RayEnd(eye, new System.Numerics.Vector3(0, 0, 10), caged: true));
    }

    [Theory]
    [InlineData(Stage.Captured, true)]
    [InlineData(Stage.Caged, true)]
    [InlineData(Stage.Waiting, true)]
    [InlineData(Stage.Travelling, true)]
    [InlineData(Stage.FirstDay, false)]
    [InlineData(Stage.Working, false)]
    public void Every_stage_without_a_breakfast_of_its_own_gets_the_morning_ration(Stage stage, bool rationed) =>
        Assert.Equal(rationed, CaptivityRules.Rationed(stage));

    [Theory]
    [InlineData(null, 5L, 6.0, true)]
    [InlineData(4L, 5L, 7.5, true)]
    [InlineData(5L, 5L, 12.0, false)]
    [InlineData(4L, 5L, 5.5, false)]
    public void The_ration_comes_once_a_game_day_from_roll_call(long? last, long today, double hour, bool due) =>
        Assert.Equal(due, CaptivityRules.RationDue(last, today, hour));

    [Fact]
    public void A_daily_ration_outpaces_a_days_hunger()
    {
        // Measured in a 10 day playtest: about 0.17 hunger a game day; the ration gives 0.3 below 1.5.
        float hunger = 1.69f;
        for (int day = 0; day < 20; day++) hunger = CaptivityRules.Fed(hunger - 0.17f);

        Assert.True(hunger >= CaptivityRules.FeedBelow - 0.17f, $"hunger fell to {hunger}");
    }

    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(false, false, true, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    public void An_escort_member_is_sent_after_the_player_unless_down_fighting_or_following(bool down, bool fighting, bool following, bool sent) =>
        Assert.Equal(sent, Escort.Follows(down, fighting, following));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_captive_caught_on_the_road_stays_with_its_escort(bool onRoad, bool carriedBack) =>
        Assert.Equal(carriedBack, CaptivityCrew.CarriedBack(onRoad));

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, false)]
    [InlineData(false, true, false, false)]
    public void An_escort_member_is_the_players_owner_only_on_the_road_out_of_a_cell(bool travelling, bool setOut, bool caged, bool owns) =>
        Assert.Equal(owns, Escort.Owns(travelling, setOut, caged));

    [Fact]
    public void An_escort_member_counts_as_tending_the_player_only_while_it_gives_it_first_aid()
    {
        CharacterId other = new(8, 1);
        RunningTask Aid(TaskType row, CharacterId target) => new(CharacterTask.Follow, row, TaskSource.Order, -1, target, null, 0);

        Assert.True(Escort.Treating(Aid(TaskType.FirstAidOrder, Slave), Slave));
        Assert.True(Escort.Treating(Aid(TaskType.FirstAidRobot, Slave), Slave));
        Assert.False(Escort.Treating(Aid(TaskType.FirstAidOrder, other), Slave));
        Assert.False(Escort.Treating(Aid(TaskType.StayCloseToTarget, Slave), Slave));
        Assert.False(Escort.Treating(null, Slave));
    }

    [Theory]
    [InlineData(0f, true)]
    [InlineData(Escort.GuideLead, true)]
    [InlineData(Escort.GuideLead + 1, false)]
    public void The_escorts_guide_stops_for_the_player_once_it_is_too_far_ahead(float apart, bool goes) =>
        Assert.Equal(goes, Escort.Goes(apart));

    [Fact]
    public void Guards_are_copied_from_the_nearest_squad_big_enough_never_a_lone_one_when_a_bigger_is_round()
    {
        Assert.Equal("gang", Guards.Pick([("boss", 1, 5f), ("gang", 6, 300f)]));
        Assert.Equal("near", Guards.Pick([("far", 8, 300f), ("near", CaptivityRules.ReinforcementSize, 20f)]));
        Assert.Equal("boss", Guards.Pick([("boss", 1, 5f)]));
        Assert.Null(Guards.Pick([]));
    }

    [Theory]
    [InlineData(3, 5, true)]
    [InlineData(5, 5, false)]
    public void The_old_escort_puts_down_a_player_it_carries_once_it_is_sold_to_another_faction(int carrier, int owner, bool putsDown) =>
        Assert.Equal(putsDown, Escort.PutsDown(carrier, owner));

    [Theory]
    [InlineData(true, 0f, true)]
    [InlineData(true, Escort.TownCageReach, true)]
    [InlineData(true, Escort.TownCageReach + 1, false)]
    [InlineData(false, 0f, false)]
    public void A_runaway_taken_by_slavers_at_the_end_of_the_road_counts_as_sold(bool travelling, float apart, bool end) =>
        Assert.Equal(end, Escort.EndOfRoad(travelling, apart));

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.01f, true)]
    public void A_player_losing_blood_is_bandaged_on_its_feet(float rate, bool bleeds) =>
        Assert.Equal(bleeds, Escort.Bleeds(rate));

    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(false, false, false, true, true)]
    [InlineData(true, false, false, false, true)]
    [InlineData(false, true, false, false, true)]
    [InlineData(false, false, true, false, true)]
    public void A_slave_walking_where_its_guards_sent_it_is_only_taken_back_never_warned(bool searching, bool onGrace, bool helpless, bool ourOrder,
        bool ignored) =>
        Assert.Equal(ignored, EscapeWarning.Ignores(searching, onGrace, helpless, ourOrder));

    [Fact]
    public void A_grace_held_open_for_a_slave_getting_up_is_not_taken_for_a_clock_gone_back()
    {
        Assert.False(EscapeWarning.Over(10 + EscapeWarning.RecoverHours, 10));
        Assert.True(EscapeWarning.Over(10 + EscapeWarning.RecoverHours, 10 + EscapeWarning.RecoverHours));
    }
}
