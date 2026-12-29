using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Movement;
using OpenArms.Captivity;
using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Playing as a slave (docs/open-arms.md "Playing as a slave"): standing, the leash, the guards' puzzle, bribes, scrounging, fellow slaves, the road to
/// Eyesocket or Rebirth, the records, the replies and saving.
/// </summary>
public sealed class CaptivityTests
{
    #region Standing

    [Fact]
    public void Standing_stays_between_0_and_100_and_100_lets_the_slave_ask()
    {
        Assert.Equal(100, CaptivityRules.Add(95, 10));
        Assert.Equal(0, CaptivityRules.Add(5, -20));
        Assert.False(CaptivityRules.MayAsk(99.9));
        Assert.True(CaptivityRules.MayAsk(100));
    }

    [Fact]
    public void Each_whole_hour_of_work_gives_2_and_each_quiet_day_4()
    {
        var captive = new PlayerCaptive();
        CaptivityBook.Worked(captive, 1.5);
        Assert.Equal(2, captive.Standing);
        CaptivityBook.Worked(captive, 0.5);
        Assert.Equal(4, captive.Standing);

        CaptivityBook.CountDay(captive, 10);
        CaptivityBook.CountDay(captive, 12);
        Assert.Equal(12, captive.Standing);
    }

    [Fact]
    public void A_day_with_trouble_gives_nothing_and_being_caught_costs_20()
    {
        var captive = new PlayerCaptive { Standing = 50 };
        CaptivityBook.CountDay(captive, 3);
        CaptivityBook.Caught(captive);
        CaptivityBook.CountDay(captive, 4);

        Assert.Equal(30, captive.Standing);
        Assert.False(captive.Trouble);
    }

    [Fact]
    public void Recapture_or_a_blow_sets_standing_to_0_and_a_sale_starts_it_again()
    {
        var captive = new PlayerCaptive { Standing = 70, Summoned = true };
        CaptivityBook.Disgraced(captive);
        Assert.Equal(0, captive.Standing);
        Assert.False(captive.Summoned);

        captive.Standing = 40;
        captive.Bribable.Add(9);
        CaptivityBook.Sold(captive, "eyesocket slavers");
        Assert.Equal(0, captive.Standing);
        Assert.Equal("eyesocket slavers", captive.Owner);
        Assert.Empty(captive.Bribable);
    }

    [Theory]
    [InlineData(-40, 0)]
    [InlineData(0, 20)]
    [InlineData(30, 50)]
    public void A_release_lifts_a_hostile_relation_to_0_else_by_20(float before, float after) =>
        Assert.Equal(after, CaptivityRules.RelationAfterRelease(before));

    #endregion

    #region Days

    [Theory]
    [InlineData(1999, 0)]
    [InlineData(2000, 1)]
    [InlineData(3499, 1)]
    [InlineData(3500, 2)]
    public void The_leash_warns_at_200_m_and_chases_at_350_m(float distance, int result) => Assert.Equal(result, CaptivityRules.Leash(distance));

    [Fact]
    public void The_chase_starts_inside_the_games_own_escape_distance() => Assert.True(CaptivityRules.LeashChase < 3540);

    [Fact]
    public void A_slave_on_its_way_to_a_far_dig_keeps_its_leash_while_its_guards_lag_behind()
    {
        var place = Vector3.Zero;
        var dig = new Vector3(20000, 0, 0);
        var halfway = new Vector3(10000, 0, 300);

        float off = CaptivityRules.LeashDistance(fromGuard: 8000, halfway, place, dig);

        Assert.Equal(300, off, 0.01f);
        Assert.Equal(0, CaptivityRules.Leash(off));
    }

    [Fact]
    public void A_slave_that_leaves_the_way_to_its_work_is_chased()
    {
        var aside = new Vector3(5000, 0, 4000);

        float off = CaptivityRules.LeashDistance(fromGuard: 6000, aside, Vector3.Zero, new Vector3(20000, 0, 0));

        Assert.Equal(2, CaptivityRules.Leash(off));
    }

    [Fact]
    public void Without_work_the_leash_is_the_nearest_guard()
    {
        Assert.Equal(4000, CaptivityRules.LeashDistance(4000, new Vector3(1, 0, 0), null, null));
        Assert.Equal(500, CaptivityRules.FromWay(Vector3.Zero, new Vector3(1000, 0, 0), new Vector3(1500, 0, 0)));
    }

    [Fact]
    public void A_squads_worth_of_the_nearest_guards_go_for_a_runaway_not_the_whole_town()
    {
        var spots = Enumerable.Range(0, 200).Select(i => new Vector3(i * 100, 0, 0)).Reverse().ToList();

        var nearest = CaptivityRules.NearestOf(spots, Vector3.Zero, CaptivityRules.Chasers);

        Assert.Equal(CaptivityRules.ReinforcementSize, nearest.Count);
        Assert.Equal([199, 198, 197, 196], nearest);
    }

    [Theory]
    [InlineData(2.5, 6, 5.9, false)]
    [InlineData(2.5, 6, 6, true)]
    [InlineData(7, 6, 29.9, false)]
    [InlineData(7, 6, 30, true)]
    public void A_stage_waits_for_the_first_hour_of_day_after_it_began(double since, double hour, double now, bool reached) =>
        Assert.Equal(reached, CaptivityRules.Reached(since, now, hour));

    [Fact]
    public void Breakfast_feeds_30_below_150_nutrition_only()
    {
        Assert.Equal(1.6f, CaptivityRules.Fed(1.3f), 3);
        Assert.Equal(2f, CaptivityRules.Fed(2f));
        Assert.Equal(3f, CaptivityRules.Fed(3f));
    }

    [Fact]
    public void Slaves_work_from_roll_call_to_nightfall()
    {
        Assert.False(CaptivityRules.WorkHours(5.9));
        Assert.True(CaptivityRules.WorkHours(6));
        Assert.True(CaptivityRules.WorkHours(19.9));
        Assert.False(CaptivityRules.WorkHours(20));
    }

    [Fact]
    public void Revolt_hours_are_the_next_midnight_small_hours_or_first_light()
    {
        Assert.Equal(48, Fellows.NextHour(30, 0));
        Assert.Equal(27, Fellows.NextHour(26, 3));
        Assert.Equal(53, Fellows.NextHour(29, 5));
    }

    #endregion

    #region Guards

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(5, 2)]
    [InlineData(7, 3)]
    [InlineData(12, 4)]
    public void A_third_of_the_guards_take_bribes_and_never_fewer_than_two(int guards, int bribable) =>
        Assert.Equal(bribable, CaptivityRules.Bribable(guards));

    [Fact]
    public void A_bribable_guard_never_defends_the_boss_or_mocks_the_slaves()
    {
        for (ulong guard = 1; guard <= 60; guard++)
        {
            for (int q = 0; q < 3; q++)
            {
                var (text, loyal) = CaptivityRules.Answer(true, q, guard);
                Assert.False(loyal);
                Assert.Contains(text, CaptivityLines.BribableAnswers[q]);
            }
        }
    }

    [Fact]
    public void Asking_a_loyal_guard_all_three_questions_always_gives_it_away()
    {
        for (ulong guard = 1; guard <= 60; guard++)
        {
            var answers = Enumerable.Range(0, 3).Select(q => CaptivityRules.Answer(false, q, guard)).ToList();
            Assert.False(answers[0].Loyal);
            Assert.Contains(answers, a => a.Loyal);
            Assert.True(answers.Count(a => CaptivityLines.Vague.Contains(a.Text)) <= 1);
        }
    }

    [Fact]
    public void Pay_alone_proves_nothing_every_guard_grumbles()
    {
        for (ulong guard = 1; guard <= 30; guard++)
        {
            Assert.False(CaptivityRules.Answer(true, 0, guard).Loyal);
            Assert.False(CaptivityRules.Answer(false, 0, guard).Loyal);
        }
    }

    [Fact]
    public void Each_question_is_answered_once_per_guard_per_day()
    {
        var captive = new PlayerCaptive();
        Assert.True(CaptivityBook.Ask(captive, 7, 1, 5));
        Assert.False(CaptivityBook.Ask(captive, 7, 1, 5));
        Assert.Equal([0, 2], CaptivityBook.Unasked(captive, 7, 5));
        Assert.True(CaptivityBook.Ask(captive, 8, 1, 5));
        Assert.True(CaptivityBook.Ask(captive, 7, 1, 6));
        Assert.Equal([0, 2], CaptivityBook.Unasked(captive, 7, 6));
    }

    [Fact]
    public void Two_bribes_on_two_bribable_guards_open_the_irons_and_the_cage()
    {
        var captive = new PlayerCaptive();
        captive.Bribable.UnionWith([1, 2]);

        Assert.Equal(BribeResult.Taken, CaptivityBook.Bribe(captive, 1, Unlock.Irons, 4));
        Assert.Equal(BribeResult.Already, CaptivityBook.Bribe(captive, 2, Unlock.Irons, 4));
        Assert.Equal(BribeResult.Both, CaptivityBook.Bribe(captive, 1, Unlock.Cage, 4));
        Assert.Equal(BribeResult.Taken, CaptivityBook.Bribe(captive, 2, Unlock.Cage, 4));
        Assert.Equal(2, captive.Unlocks.Count);
        Assert.Equal(0, captive.Standing);
    }

    [Fact]
    public void A_bribe_to_a_loyal_guard_is_refused_and_costs_10()
    {
        var captive = new PlayerCaptive { Standing = 50 };
        captive.Bribable.Add(1);

        Assert.Equal(BribeResult.Refused, CaptivityBook.Bribe(captive, 3, Unlock.Cage, 4));
        Assert.Equal(40, captive.Standing);
        Assert.Empty(captive.Unlocks);
    }

    [Fact]
    public void Yesterdays_unlocks_are_gone_by_the_next_day()
    {
        var captive = new PlayerCaptive();
        captive.Bribable.Add(1);
        CaptivityBook.Bribe(captive, 1, Unlock.Irons, 4);

        Assert.Equal(BribeResult.Taken, CaptivityBook.Bribe(captive, 1, Unlock.Irons, 5));
        Assert.Single(captive.Unlocks);
    }

    [Theory]
    [InlineData(4 * 24 + 21.9, false)]
    [InlineData(4 * 24 + 22, true)]
    [InlineData(5 * 24 + 5.9, true)]
    [InlineData(5 * 24 + 6, false)]
    public void Bought_unlocks_come_after_the_second_watch_and_last_until_roll_call(double now, bool due) =>
        Assert.Equal(due, CaptivityRules.UnlockDue(4, now));

    #endregion

    #region Scrounge

    [Fact]
    public void A_container_is_scrounged_once_per_day()
    {
        var captive = new PlayerCaptive();
        Assert.True(CaptivityBook.Scrounge(captive, "barrel", 2));
        Assert.False(CaptivityBook.Scrounge(captive, "barrel", 2));
        Assert.True(CaptivityBook.Scrounge(captive, "crate", 2));
        Assert.True(CaptivityBook.Scrounge(captive, "barrel", 3));
    }

    [Theory]
    [InlineData(0.0, Find.Bandage)]
    [InlineData(0.06, Find.Food)]
    [InlineData(0.09, Find.Knife)]
    [InlineData(0.096, Find.Hacksaw)]
    [InlineData(0.099, Find.Bribe)]
    [InlineData(0.1, Find.Nothing)]
    [InlineData(0.9, Find.Nothing)]
    public void One_search_in_ten_finds_something_from_common_bandages_to_rare_hacksaws_and_bribes(double draw, Find find) => Assert.Equal(find, CaptivityRules.Roll(draw));

    [Fact]
    public void A_search_takes_about_ten_seconds() => Assert.InRange(CaptivityRules.ScroungeHours * World.SecondsPerGameHour, 9.9, 10.1);

    #endregion

    #region Fellow slaves

    [Fact]
    public void A_talk_a_day_builds_trust_by_20_and_crosses_the_gifts_once()
    {
        var captive = new PlayerCaptive();
        var crossed = new List<double>();
        for (long day = 0; day < 6; day++)
        {
            if (CaptivityBook.Talk(captive, 4, day) is { } talk) crossed.AddRange(CaptivityRules.Crossed(talk.Before, talk.After));
            Assert.Null(CaptivityBook.Talk(captive, 4, day));
        }

        Assert.Equal(100, captive.Trust[4]);
        Assert.Equal([CaptivityRules.TipAt, CaptivityRules.LessonAt, CaptivityRules.BladeAt], crossed);
    }

    [Fact]
    public void A_slave_agrees_to_rise_at_its_trust_and_is_asked_once_a_day()
    {
        var captive = new PlayerCaptive();
        Assert.False(CaptivityBook.Whisper(captive, 1, 3, 0.6));
        Assert.Null(CaptivityBook.Whisper(captive, 1, 3, 0.1));

        captive.Trust[1] = 100;
        Assert.True(CaptivityBook.Whisper(captive, 1, 4, 0.99));
        Assert.True(CaptivityBook.Whisper(captive, 1, 4, 0.99));
        Assert.Contains(1ul, captive.Agreed);
    }

    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(50, 0.75)]
    [InlineData(100, 1)]
    public void The_chance_to_rise_runs_from_half_to_certain(double trust, double chance) => Assert.Equal(chance, CaptivityRules.JoinChance(trust));

    #endregion

    #region Sold on

    /// <summary>
    /// Towns in a line: a slaver camp, two towns between, Eyesocket and Rebirth beyond, and a slave market off to one side.
    /// </summary>
    static readonly List<(int Site, string Name, Vector2 At, bool Trades)> Towns =
    [
        (0, "Camp", new(0, 0), true),
        (1, "Midway", new(120000, 0), false),
        (2, "Further", new(240000, 0), false),
        (3, CaptivityRules.Eyesocket, new(360000, 0), true),
        (4, CaptivityRules.Rebirth, new(360000, 100000), false),
        (5, "Market", new(0, 100000), true),
    ];

    [Fact]
    public void The_holy_nation_walks_its_captives_to_rebirth_and_everyone_else_sells_at_eyesocket()
    {
        Assert.Equal(4, CaptivityRules.Destination(true, Vector2.Zero, Towns, 0));
        Assert.Equal(3, CaptivityRules.Destination(false, Vector2.Zero, Towns, 0));
    }

    [Fact]
    public void Without_eyesocket_the_nearest_slave_market_stands_in_and_at_the_last_there_is_no_road()
    {
        var noEyesocket = Towns.Where(t => t.Name != CaptivityRules.Eyesocket).ToList();
        Assert.Equal(5, CaptivityRules.Destination(false, Vector2.Zero, noEyesocket, 0));
        Assert.Equal(-1, CaptivityRules.Destination(false, new Vector2(360000, 0), Towns, 3));

        var lastMarket = noEyesocket.Where(t => t.Site is not 5).ToList();
        Assert.Equal(-1, CaptivityRules.Destination(false, Vector2.Zero, lastMarket, 0));
    }

    [Fact]
    public void The_road_goes_town_by_town_never_further_than_a_days_walk()
    {
        var towns = Towns.Select(t => (t.Site, t.At)).ToList();
        var at = Vector2.Zero;
        var stops = new List<int>();
        while (stops.LastOrDefault(-1) != 3)
        {
            int next = CaptivityRules.NextStop(at, 3, towns);
            Assert.True(Vector2.Distance(at, towns[next].At) <= CaptivityRules.LegReach);
            stops.Add(next);
            at = towns[next].At;
        }

        Assert.Equal([1, 2, 3], stops);
    }

    #endregion

    #region Freedom

    [Theory]
    [InlineData("Greenlander", true)]
    [InlineData("Scorchlander Female", true)]
    [InlineData("Shek", false)]
    [InlineData("Hive Prince", false)]
    [InlineData(null, false)]
    public void Only_greenlanders_and_scorchlanders_are_human_to_the_holy_nation(string? race, bool human) =>
        Assert.Equal(human, CaptivityRules.IsHuman(race));

    [Theory]
    [InlineData("The Holy Nation", FundamentalType.None, OwnerGroup.HolyNation)]
    [InlineData("Slave Traders", FundamentalType.Slaver, OwnerGroup.Slavers)]
    [InlineData("Traders Guild", FundamentalType.None, OwnerGroup.Other)]
    [InlineData("United Cities", FundamentalType.None, OwnerGroup.Nobles)]
    [InlineData("Dust Bandits", FundamentalType.Bandit, OwnerGroup.Bandits)]
    public void Each_owner_speaks_in_its_groups_voice(string name, FundamentalType type, OwnerGroup group) =>
        Assert.Equal(group, CaptivityRules.GroupOf(name, type, false, false));

    #endregion

    #region Replies

    /// <summary>
    /// Characters for the replies: the player, a guard, two slaves and the master.
    /// </summary>
    static readonly CharacterId Player = new(1, 1), Guard = new(2, 1), Slave = new(3, 1), Agreed = new(4, 1), Master = new(5, 1);

    /// <summary>
    /// A captive as the interface reads it.
    /// </summary>
    [Fact]
    public void Scrounge_is_offered_only_with_an_enslaved_character_selected()
    {
        var captives = new Dictionary<CharacterId, CaptiveView> { [Player] = View() };
        var free = new CharacterId(0, 1);

        Assert.Null(CaptivityUi.SlaveAmong([free, Guard], captives));
        Assert.Null(CaptivityUi.SlaveAmong([], captives));
        Assert.Equal(Player, CaptivityUi.SlaveAmong([Guard, Player], captives));
    }

    static CaptiveView View(double standing = 0, int bribes = 0, bool hourSet = false) => new()
    {
        Player = Player,
        Owner = 3,
        Standing = standing,
        Stage = Stage.Working,
        MayAsk = CaptivityRules.MayAsk(standing),
        Bribes = bribes,
        Guards = new HashSet<CharacterId> { Guard },
        Unasked = new Dictionary<CharacterId, int[]> { [Guard] = [0, 2] },
        Slaves = new HashSet<CharacterId> { Slave, Agreed },
        Talked = new HashSet<CharacterId> { Agreed },
        Whispered = new HashSet<CharacterId> { Agreed },
        Agreed = new HashSet<CharacterId> { Agreed },
        HourSet = hourSet,
    };

    [Fact]
    public void A_guard_hears_the_questions_not_asked_today()
    {
        var texts = CaptivityUi.For(View(), Guard, 1).Select(r => r.Text).ToList();
        Assert.Equal([CaptivityLines.Questions[0], CaptivityLines.Questions[2]], texts);
    }

    [Fact]
    public void At_full_standing_with_a_bribe_the_master_and_the_bribes_come_first()
    {
        var replies = CaptivityUi.For(View(100, 1), Guard, 1).ToList();
        Assert.Equal(CaptivityLines.AskForMaster, replies[0].Text);
        Assert.IsType<BribeCommand>(replies[1].Command);
        Assert.IsType<BribeCommand>(replies[2].Command);
        Assert.All(replies, r => Assert.Equal(1, r.Command.Tick));
    }

    [Fact]
    public void A_slave_not_talked_to_today_hears_the_talk_and_the_whisper()
    {
        var replies = CaptivityUi.For(View(), Slave, 1).ToList();
        Assert.IsType<TalkSlaveCommand>(replies[0].Command);
        Assert.IsType<WhisperCommand>(replies[1].Command);
    }

    [Fact]
    public void A_slave_who_agreed_hears_the_hours_until_one_is_set()
    {
        Assert.Equal(CaptivityLines.SetHour, CaptivityUi.For(View(), Agreed, 1).Select(r => r.Text));
        Assert.Empty(CaptivityUi.For(View(hourSet: true), Agreed, 1));
    }

    [Fact]
    public void The_master_is_thanked_in_the_owners_way()
    {
        var view = View(100) with { Master = Master, HolyNation = true };
        var reply = Assert.Single(CaptivityUi.For(view, Master, 1));
        Assert.Equal(CaptivityLines.ThanksHolyNation, reply.Text);
        Assert.IsType<ThankMasterCommand>(reply.Command);
    }

    [Fact]
    public void A_stranger_hears_nothing() => Assert.Empty(CaptivityUi.For(View(100, 2), new CharacterId(9, 1), 1));

    #endregion

    #region Records

    /// <summary>
    /// A game with prisoner shackles, a tool, a ring, a knife and a bandage.
    /// </summary>
    static GameDatabase Game()
    {
        var shackles = Rec("1-base", FcsRecordType.Armour, "Prisoner Shackles");
        shackles.Bools["is locked"] = true;
        var saw = Rec("2-base", FcsRecordType.Item, "Hacksaw");
        saw.Ints["item function"] = Finds.ToolFunction;
        saw.Ints["value"] = 40;
        var ring = Rec("3-base", FcsRecordType.Item, "Silver Ring");
        ring.Ints["value"] = 300;
        var bandage = Rec("4-base", FcsRecordType.Item, "Basic Bandage");
        bandage.Ints["value"] = 10;
        var knife = Rec("5-base", FcsRecordType.Weapon, "Kitchen Knife");
        var cleaver = Rec("6-base", FcsRecordType.Weapon, "Meat Cleaver");

        var file = new FcsFile();
        file.Records.AddRange([shackles, saw, ring, bandage, knife, cleaver]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// A record.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    [Fact]
    public void The_slavers_irons_slow_a_runner_to_a_quarter_and_the_bribe_copies_a_trinket()
    {
        var records = CaptivityRecords.Build(Game());

        var irons = Assert.Single(records, r => r.StringId == CaptivityRecords.Irons);
        Assert.Equal(CaptivityRecords.IronsAthletics, irons.Floats["athletics mult"]);
        Assert.True(irons.Bools["is locked"]);
        Assert.Equal(5020, irons.Id);

        var bribe = Assert.Single(records, r => r.StringId == CaptivityRecords.Bribe);
        Assert.Equal(CaptivityRecords.BribeValue, bribe.Ints["value"]);
        Assert.Equal("Small Bribe", bribe.Name);
    }

    [Fact]
    public void Without_anything_to_copy_no_records_are_added() => Assert.Empty(CaptivityRecords.Build(new GameDatabase()));

    [Fact]
    public void Finds_are_found_by_what_they_are()
    {
        var db = Game();
        var file = new FcsFile();
        file.Records.AddRange(CaptivityRecords.Build(db));
        db.Apply(file, PrisonerDialogue.FileName);

        var finds = Finds.Of(db);
        Assert.Equal("2-base", finds.Hacksaw);
        Assert.Equal("4-base", finds.Bandage);
        Assert.Equal("5-base", finds.Knife);
        Assert.Equal("6-base", finds.Blade);
        Assert.Equal(CaptivityRecords.Bribe, finds.Bribe);
        Assert.Null(finds.Of(Find.Food));
    }

    #endregion

    #region The start

    [Fact]
    public void A_slave_never_caged_is_a_start_for_its_first_two_hours_out_of_any_cage()
    {
        Assert.True(SlaveStart.IsStart(Stage.Captured, "", caged: false, carried: false, hours: 0));
        Assert.True(SlaveStart.IsStart(Stage.Captured, "", caged: false, carried: false, hours: SlaveStart.StartHours));
        Assert.False(SlaveStart.IsStart(Stage.Captured, "", caged: false, carried: false, hours: SlaveStart.StartHours + 0.1));
        Assert.False(SlaveStart.IsStart(Stage.Captured, "", caged: true, carried: false, hours: 0));
        Assert.False(SlaveStart.IsStart(Stage.Captured, "", caged: false, carried: true, hours: 0));
        Assert.False(SlaveStart.IsStart(Stage.Captured, "cell", caged: false, carried: false, hours: 0));
        Assert.False(SlaveStart.IsStart(Stage.Working, "", caged: false, carried: false, hours: 0));
    }

    [Fact]
    public void Nobody_starts_a_fight_with_a_start_slave_unless_the_player_orders_it()
    {
        CharacterId slave = new(1, 1), guard = new(2, 1);
        var guarded = new HashSet<CharacterId> { slave };

        Assert.False(SlaveStart.Allows(guarded, new EngageAsk(0, guard, slave, EngageKind.Start, Picked: false, Defensive: false)));
        Assert.False(SlaveStart.Allows(guarded, new EngageAsk(0, guard, slave, EngageKind.Choice, Picked: false, Defensive: true)));
        Assert.True(SlaveStart.Allows(guarded, new EngageAsk(0, guard, slave, EngageKind.Start, Picked: true, Defensive: false)));
        Assert.True(SlaveStart.Allows(guarded, new EngageAsk(0, slave, guard, EngageKind.Start, Picked: false, Defensive: false)));
    }

    #endregion

    #region Lines and saving

    [Fact]
    public void No_slave_line_has_a_dash_or_a_semicolon()
    {
        var texts = CaptivityLines.All().ToList();
        Assert.NotEmpty(texts);
        Assert.All(texts, t => Assert.DoesNotMatch("[-;–—]", t));
    }

    [Fact]
    public void The_guards_have_an_answer_of_each_kind_for_every_question()
    {
        Assert.Equal(CaptivityLines.Questions.Length, CaptivityLines.BribableAnswers.Length);
        Assert.Equal(CaptivityLines.Questions.Length, CaptivityLines.LoyalAnswers.Length);
        Assert.Equal(CaptivityLines.SetHour.Length, CaptivityLines.Hours.Length);
        Assert.All(Enum.GetValues<OwnerGroup>(), g => Assert.True(CaptivityLines.Freedom.ContainsKey(g)));
    }

    [Fact]
    public void The_book_reads_back_what_it_wrote()
    {
        var book = new CaptivityBook();
        var captive = book.Take(11, "slavers", 30);
        captive.Standing = 42;
        CaptivityBook.Enter(captive, Stage.Travelling, 31);
        captive.Place = new Vector3(1, 2, 3);
        captive.Cage = "cage";
        captive.Destination = 3;
        captive.NextStop = 2;
        captive.Chest = "chest";
        captive.Scrounged["barrel"] = 1;
        captive.Bribable.Add(5);
        CaptivityBook.Ask(captive, 5, 2, 1);
        CaptivityBook.Bribe(captive, 5, Unlock.Cage, 1);
        CaptivityBook.Talk(captive, 6, 1);
        CaptivityBook.Whisper(captive, 6, 1, 0);
        captive.RevoltAt = 48;
        captive.Rising.Add(7);
        captive.Master = 8;
        captive.Escaped = true;
        book.Runaways[7] = 11;

        var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new CaptivityBook();
        read.Read(stream);

        var back = read.Captives[11];
        Assert.Equal(("slavers", 42.0, Stage.Travelling, 31.0), (back.Owner, back.Standing, back.Stage, back.Since));
        Assert.Equal((new Vector3(1, 2, 3), "cage", 3, 2, "chest"), (back.Place, back.Cage, back.Destination, back.NextStop, back.Chest));
        Assert.Equal(1, back.Scrounged["barrel"]);
        Assert.Equal([5ul], back.Bribable);
        Assert.Equal((1L, 4), back.Asked[5]);
        Assert.Equal(5ul, back.Unlocks[Unlock.Cage]);
        Assert.Equal(20, back.Trust[6]);
        Assert.Equal([6ul], back.Agreed);
        Assert.Equal(1, back.Whispered[6]);
        Assert.Equal(48, back.RevoltAt);
        Assert.Equal([7ul], back.Rising);
        Assert.Equal((8ul, true), (back.Master, back.Escaped));
        Assert.Equal(11ul, read.Runaways[7]);
    }

    [Fact]
    public void A_book_of_another_version_reads_as_empty()
    {
        var stream = new MemoryStream(BitConverter.GetBytes(99));
        var book = new CaptivityBook();
        book.Take(1, "x", 0);
        book.Read(stream);
        Assert.Empty(book.Captives);
    }

    #endregion

    #region Obedience and rounds

    [Theory]
    [InlineData(1, false, false, true)]
    [InlineData(1, true, false, false)]
    [InlineData(1, false, true, false)]
    [InlineData(2, false, false, false)]
    public void An_obeying_slave_out_of_a_cage_gets_its_obedient_slave_job_back(byte state, bool hasJob, bool caged, bool gets) =>
        Assert.Equal(gets, Obedience.NeedsJob(state, hasJob, caged));

    [Fact]
    public void The_job_is_looked_at_every_half_game_hour_and_again_after_a_load_puts_the_clock_back()
    {
        Assert.False(Obedience.Due(10.5, 10.49));
        Assert.True(Obedience.Due(10.5, 10.5));
        Assert.True(Obedience.Due(10.5, 9.9));
        Assert.Equal(0.5, Obedience.CheckHours);
    }

    [Fact]
    public void An_escaping_slave_that_stays_among_its_owners_people_for_half_an_hour_falls_back_in_line()
    {
        Assert.True(Obedience.Stays(chased: false, rising: false, fighting: false, down: false, hiding: false, lockedUp: false, amongOwners: true));
        Assert.False(Obedience.FallsBack(3, 3.49));
        Assert.True(Obedience.FallsBack(3, 3.5));
    }

    [Theory]
    [InlineData(true, false, false, false, false, false, true)]
    [InlineData(false, true, false, false, false, false, true)]
    [InlineData(false, false, true, false, false, false, true)]
    [InlineData(false, false, false, true, false, false, true)]
    [InlineData(false, false, false, false, true, false, true)]
    [InlineData(false, false, false, false, false, true, true)]
    [InlineData(false, false, false, false, false, false, false)]
    public void A_slave_chased_rising_fighting_down_hiding_locked_up_or_away_from_its_owners_does_not_fall_back(bool chased, bool rising,
        bool fighting, bool down, bool hiding, bool lockedUp, bool amongOwners) =>
        Assert.False(Obedience.Stays(chased, rising, fighting, down, hiding, lockedUp, amongOwners));

    [Fact]
    public void Without_a_guard_squad_the_slave_obeys_the_nearest_squad_with_slave_goals_else_the_nearest()
    {
        Assert.Equal(7, Obedience.Pick([new(5, 100, false), new(7, 400, true), new(9, 900, true)]));
        Assert.Equal(5, Obedience.Pick([new(5, 100, false), new(6, 400, false)]));
        Assert.Equal(-1, Obedience.Pick([]));
    }

    [Fact]
    public void One_guard_at_a_time_walks_up_to_the_cell_about_every_minute_and_a_half()
    {
        Assert.Equal([0, 1, 2, 0], new[] { 0, 1, 2, 3 }.Select(t => CageRounds.Turn(t, 3)!.Value));
        Assert.Null(CageRounds.Turn(4, 0));
        Assert.InRange(CageRounds.RoundHours * World.SecondsPerGameHour, 60, 120);
        Assert.False(CageRounds.Due(5.8, 5.7));
        Assert.True(CageRounds.Due(5.8, 5.8));
    }

    [Fact]
    public void Only_a_guard_more_than_60_m_from_the_cells_is_walked_back()
    {
        Assert.False(CageRounds.Strayed(CaptivityRules.GuardReach));
        Assert.True(CageRounds.Strayed(CaptivityRules.GuardReach + 1));
    }

    [Theory]
    [InlineData(TaskType.PickLock, true)]
    [InlineData(TaskType.PickLockOnShackles, true)]
    [InlineData(TaskType.CutShackles, true)]
    [InlineData(TaskType.BruteForceShackles, true)]
    [InlineData(TaskType.MoveCusOrdered, false)]
    public void A_guard_stops_a_slave_working_its_cage_or_its_irons(TaskType row, bool stopped) => Assert.Equal(stopped, CageRounds.AtLock(row));

    [Theory]
    [InlineData(TaskType.PickLock, true)]
    [InlineData(TaskType.PickLockOnShackles, true)]
    [InlineData(TaskType.CutShackles, false)]
    [InlineData(TaskType.BruteForceShackles, false)]
    public void Only_a_slave_caught_picking_a_lock_learns_stealth_from_it(TaskType row, bool learns) =>
        Assert.Equal(learns, CageRounds.Picking(row));

    [Theory]
    [InlineData(10, 11)]
    [InlineData(99.5f, 100)]
    [InlineData(100, 100)]
    [InlineData(120, 120)]
    public void Being_caught_at_a_lock_teaches_a_full_level_of_stealth_up_to_100(float before, float after) =>
        Assert.Equal(after, PickingLesson.Raised(before));

    [Theory]
    [InlineData(Stage.Captured, true)]
    [InlineData(Stage.Caged, true)]
    [InlineData(Stage.Working, true)]
    [InlineData(Stage.Travelling, false)]
    public void A_slave_keeps_a_minder_everywhere_but_on_the_road(Stage stage, bool minded) => Assert.Equal(minded, Minder.Needed(stage));

    [Fact]
    public void A_minder_steps_away_every_3_to_5_minutes_for_about_45_seconds()
    {
        Assert.Equal(Minder.MinGap, Minder.Gap(0));
        Assert.InRange(Minder.Gap(0.999), Minder.MinGap, Minder.MaxGap);
        Assert.InRange(Minder.MinGap * World.SecondsPerGameHour / 60, 2.5, 3.5);
        Assert.InRange(Minder.MaxGap * World.SecondsPerGameHour / 60, 4.5, 6);
        Assert.InRange(Minder.BreakHours * World.SecondsPerGameHour, 40, 50);
    }

    [Fact]
    public void A_short_step_stays_inside_the_games_25_m_walk_away_test_from_the_minder()
    {
        Assert.True(Minder.Follow + Minder.Beside < 250);
        Assert.True(Minder.BreakAway < Minder.Reach);
    }

    [Theory]
    [InlineData(401, true, true, false, true)]
    [InlineData(401, true, true, true, false)]
    [InlineData(401, false, true, false, false)]
    [InlineData(401, true, false, false, false)]
    [InlineData(400, true, false, true, false)]
    public void A_slave_its_minder_finds_more_than_40_m_off_is_escaping_only_when_not_obeying(float apart, bool obeysState, bool hasJob,
        bool ordered, bool obeying)
    {
        Assert.Equal(obeying, Minder.Obeys(obeysState, hasJob, ordered));
        Assert.Equal(apart > Minder.Reach && !obeying, Minder.Escaping(apart, Minder.Obeys(obeysState, hasJob, ordered)));
    }

    [Fact]
    public void A_minder_counts_as_following_only_while_it_stays_close_to_its_own_slave()
    {
        CharacterId slave = new(7, 1), other = new(8, 1);
        RunningTask Run(TaskType row, CharacterId target) => new(CharacterTask.Follow, row, TaskSource.Order, -1, target, null, 0);

        Assert.True(Minder.Following(Run(TaskType.StayCloseToTarget, slave), slave));
        Assert.False(Minder.Following(Run(TaskType.StayCloseToTarget, other), slave));
        Assert.False(Minder.Following(Run(TaskType.MoveCusOrdered, slave), slave));
        Assert.False(Minder.Following(null, slave));
    }

    [Theory]
    [InlineData(Stage.Travelling, true, 1)]
    [InlineData(Stage.Travelling, false, 1)]
    [InlineData(Stage.Working, true, 3)]
    [InlineData(Stage.Working, false, 2)]
    [InlineData(Stage.Caged, true, 3)]
    [InlineData(Stage.Captured, true, -1)]
    [InlineData(Stage.Captured, false, 2)]
    public void With_owner_characters_the_master_squad_stays_the_place_guards_and_the_minder_is_owner_instead(Stage stage, bool owners, int master)
    {
        Assert.Equal(master, CaptivityRules.MasterOf(stage, escort: 1, minder: 2, place: 3, ownerCharacters: owners));
    }

    [Fact]
    public void Without_a_minder_the_master_squad_is_the_place_guards_on_any_game()
    {
        Assert.Equal(3, CaptivityRules.MasterOf(Stage.Working, escort: 1, minder: -1, place: 3, ownerCharacters: false));
        Assert.Equal(-1, CaptivityRules.MasterOf(Stage.Captured, escort: 1, minder: -1, place: 3, ownerCharacters: false));
    }


    [Fact]
    public void A_warned_slave_has_about_five_seconds_to_stop_and_a_load_ends_the_grace()
    {
        Assert.InRange(EscapeWarning.GraceHours * World.SecondsPerGameHour, 4, 7);
        Assert.False(EscapeWarning.Over(10.05, 10.04));
        Assert.True(EscapeWarning.Over(10.05, 10.05));
        Assert.True(EscapeWarning.Over(10.05, 9.9));
    }

    [Fact]
    public void Walking_off_again_soon_after_a_warning_is_an_escape_at_once()
    {
        Assert.True(EscapeWarning.Repeats(5, 5.1));
        Assert.False(EscapeWarning.Repeats(5, 5 + EscapeWarning.RepeatHours));
        Assert.False(EscapeWarning.Repeats(double.NegativeInfinity, 5));
        Assert.False(EscapeWarning.Repeats(5, 4.9));
        Assert.True(EscapeWarning.RepeatHours > EscapeWarning.GraceHours);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void The_warning_takes_back_a_slave_the_game_took_for_escaping_out_of_a_cell_and_out_of_a_revolt(bool caged, bool rising, bool takes) =>
        Assert.Equal(takes, EscapeWarning.Takes(caged, rising));

    [Theory]
    [InlineData(false, false, false, false, true)]
    [InlineData(true, false, false, false, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, false, false, true, false)]
    public void Only_a_captive_that_is_not_escaping_rising_or_caged_is_spared(bool chased, bool escaped, bool rising, bool caged, bool spared) =>
        Assert.Equal(spared, CaptivityCrew.Spared(chased, escaped, rising, caged));

    [Theory]
    [InlineData(false, false, true, true, true)]
    [InlineData(true, false, true, true, false)]
    [InlineData(false, true, true, true, false)]
    [InlineData(false, false, false, true, false)]
    [InlineData(false, false, true, false, false)]
    public void The_owners_people_start_no_fight_with_a_spared_captive_unless_ordered_or_defending(
        bool picked, bool defensive, bool spared, bool byOwner, bool refused) =>
        Assert.Equal(refused, CaptivityCrew.Refuses(picked, defensive, spared, byOwner));

    [Fact]
    public void A_minder_squad_with_nobody_standing_is_relieved_after_about_twenty_seconds()
    {
        Assert.InRange(Minder.MissingHours * World.SecondsPerGameHour, 15, 30);
        Assert.False(Minder.Relieved(2, 2 + Minder.MissingHours / 2));
        Assert.True(Minder.Relieved(2, 2 + Minder.MissingHours));
    }

    [Theory]
    // In a cell: no minder is sent; a squad of the old owner's, a beaten one or one unloaded too long only leaves.
    [InlineData(true, false, false, false, false, false, Minder.Call.Wait)]
    [InlineData(true, true, false, true, false, false, Minder.Call.Relieve)]
    [InlineData(true, true, true, true, false, false, Minder.Call.Relieve)]
    [InlineData(true, true, true, false, false, false, Minder.Call.Wait)]
    [InlineData(true, true, true, false, true, false, Minder.Call.Relieve)]
    // Out of a cell: the new owner's minder takes over from the old owner's at once.
    [InlineData(false, true, false, true, false, false, Minder.Call.Replace)]
    [InlineData(false, true, false, false, false, true, Minder.Call.Replace)]
    // Out of a cell: none yet is sent, one unloaded too long is replaced.
    [InlineData(false, false, false, false, false, false, Minder.Call.Spawn)]
    [InlineData(false, true, true, false, false, false, Minder.Call.Wait)]
    [InlineData(false, true, true, false, true, false, Minder.Call.Replace)]
    // Out of a cell: a knocked out or killed minder is not replaced, nor is one gone since, until the slave was in a cell again.
    [InlineData(false, true, true, true, false, true, Minder.Call.Wait)]
    [InlineData(false, true, true, false, true, true, Minder.Call.Wait)]
    [InlineData(false, false, false, false, false, true, Minder.Call.Wait)]
    public void A_minder_is_sent_out_of_a_cell_by_the_owner_and_not_after_it_was_beaten(
        bool caged, bool squad, bool owners, bool loaded, bool overdue, bool beaten, Minder.Call call) =>
        Assert.Equal(call, Minder.Decide(caged, squad, owners, loaded, overdue, beaten));


    [Fact]
    public void The_minder_wears_one_of_each_mercenary_plate_piece()
    {
        var armour = new[] { ("b", "Mercenary Plate"), ("a", "Mercenary Plate"), ("c", "Mercenary Plated Chausses"), ("d", "Samurai Armour") };
        Assert.Equal(["a", "c"], Minder.Plate(armour));
        Assert.Equal(80, Minder.PlateQuality);
    }

    [Fact]
    public void A_downed_runaway_is_carried_back_and_put_in_only_when_the_carry_runs_out()
    {
        Assert.False(CaptivityCrew.ReturnOver(4, 4 + CaptivityCrew.ReturnHours / 2, carried: false));
        Assert.True(CaptivityCrew.ReturnOver(4, 4 + CaptivityCrew.ReturnHours + 0.01, carried: false));
        Assert.False(CaptivityCrew.ReturnOver(4, 4 + CaptivityCrew.ReturnHours, carried: true));
        Assert.True(CaptivityCrew.ReturnOver(4, 4 + CaptivityCrew.ReturnHours * 2 + 0.01, carried: true));
        Assert.True(CaptivityCrew.ReturnOver(4, 3.9, carried: true));
    }

    [Theory]
    [InlineData(true, "Stoat", true)]
    [InlineData(false, "Rebirth", true)]
    [InlineData(false, "Stoat", false)]
    [InlineData(false, null, false)]
    public void The_holy_nation_keeps_its_own_and_everyone_held_at_rebirth(bool ownerHolyNation, string? town, bool keeps) =>
        Assert.Equal(keeps, CaptivityRules.HolyNationKeeps(ownerHolyNation, town));

    [Fact]
    public void The_walk_back_talk_says_the_slaves_stay_where_they_are_at_their_last_stop()
    {
        Assert.Same(CaptivityLines.WalkBackRebirth, CaptivityLines.WalkBackFor(stays: true, holyNation: true));
        Assert.Same(CaptivityLines.WalkBackBuyersHere, CaptivityLines.WalkBackFor(stays: true, holyNation: false));
        Assert.Same(CaptivityLines.WalkBackHolyNation, CaptivityLines.WalkBackFor(stays: false, holyNation: true));
        Assert.Same(CaptivityLines.WalkBack, CaptivityLines.WalkBackFor(stays: false, holyNation: false));
        Assert.DoesNotContain(CaptivityLines.WalkBackRebirth.Concat(CaptivityLines.WalkBackBuyersHere), l => l.Contains("Eyesocket"));
    }

    #endregion
}
