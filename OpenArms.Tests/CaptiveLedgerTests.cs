using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The captive ledger (docs/open-arms.md "Volatility and resistance"): who it tracks, what each rule moves, the talk's rests, the offer's roll and
/// saving.
/// </summary>
public sealed class CaptiveLedgerTests
{
    /// <summary>
    /// A player character enslaved, a slave the player owns, and a prisoner in the player's cage.
    /// </summary>
    static readonly CaptiveSeen Player = new(1, Bond.PlayerIsSlave), Slave = new(2, Bond.OwnedByPlayer), Prisoner = new(3, Bond.HeldByPlayer);

    /// <summary>
    /// A ledger that has seen <paramref name="seen"/> once, at hour 1 (just after a check and a day began).
    /// </summary>
    static CaptiveLedger Ledger(params CaptiveSeen[] seen)
    {
        var ledger = new CaptiveLedger();
        ledger.Step(1, seen);
        return ledger;
    }

    #region Tracking

    [Fact]
    public void A_new_captive_starts_with_the_starting_numbers_and_is_announced()
    {
        var ledger = new CaptiveLedger();
        var taken = new List<ulong>();
        ledger.Taken += (id, _) => taken.Add(id);

        ledger.Step(10, [Player, Slave, Prisoner]);

        Assert.Equal([1UL, 2UL, 3UL], taken);
        var record = ledger.Find(2)!;
        Assert.Equal((Bond.OwnedByPlayer, 10.0, 0.0), (record.Bond, record.Since, record.Hours));
        Assert.Equal((CaptiveRules.StartVolatility, CaptiveRules.StartResistance), (record.Volatility, record.Resistance));
    }

    [Fact]
    public void A_captive_no_longer_seen_is_released_and_dropped()
    {
        var ledger = Ledger(Slave, Prisoner);
        var released = new List<ulong>();
        ledger.Released += (id, _) => released.Add(id);

        ledger.Step(2, [Slave]);

        Assert.Equal([3UL], released);
        Assert.Null(ledger.Find(3));
    }

    [Fact]
    public void A_captive_out_of_the_world_keeps_its_record_and_only_one_found_gone_is_released()
    {
        var ledger = Ledger(Slave, Prisoner);
        ledger.Find(3)!.Resistance = 61;
        var released = new List<ulong>();
        ledger.Released += (id, _) => released.Add(id);

        ledger.Step(2, [], _ => false);

        Assert.Empty(released);
        Assert.Equal(61, ledger.Find(3)!.Resistance);

        ledger.Step(3, [Slave], id => id == 3);

        Assert.Equal([3UL], released);
        Assert.NotNull(ledger.Find(Slave.Id));
    }

    [Fact]
    public void Each_run_is_counted_once()
    {
        var ledger = Ledger(Slave);
        int runs = 0;
        ledger.Escaped += (_, _) => runs++;

        ledger.Step(2, [Slave with { Escaping = true }]);
        ledger.Step(3, [Slave with { Escaping = true }]);
        ledger.Step(4, [Slave]);
        ledger.Step(5, [Slave with { Escaping = true }]);

        Assert.Equal((2, 2), (runs, ledger.Find(2)!.Escapes));
    }

    [Fact]
    public void Only_a_slave_has_volatility_and_only_a_slave_or_prisoner_resistance()
    {
        var ledger = Ledger(Player, Slave, Prisoner);

        ledger.Damaged(1, 1000);
        ledger.Damaged(2, 1000);
        ledger.Damaged(3, 1000);

        Assert.Equal((CaptiveRules.StartVolatility, CaptiveRules.StartResistance), (ledger.Find(1)!.Volatility, ledger.Find(1)!.Resistance));
        Assert.Equal((0.0, 90.0), (ledger.Find(2)!.Volatility, ledger.Find(2)!.Resistance));
        Assert.Equal((CaptiveRules.StartVolatility, 90.0), (ledger.Find(3)!.Volatility, ledger.Find(3)!.Resistance));
    }

    #endregion

    #region Rules

    [Fact]
    public void Resistance_falls_five_a_day()
    {
        var ledger = Ledger(Prisoner);

        ledger.Step(25, [Prisoner]);

        Assert.Equal(95, ledger.Find(3)!.Resistance, 6);
    }

    [Fact]
    public void Each_six_hourly_check_adds_health_hunger_and_being_down()
    {
        var ledger = Ledger(Slave);

        ledger.Step(7, [Slave with { Healthy = true }]);
        Assert.Equal(CaptiveRules.StartVolatility + 2, ledger.Find(2)!.Volatility);

        ledger.Step(13, [Slave with { Fed = Fed.Starving, Down = true }]);
        Assert.Equal(CaptiveRules.StartVolatility + 2 - 4 - 8, ledger.Find(2)!.Volatility);
    }

    [Fact]
    public void Two_checks_crossed_in_one_step_both_count()
    {
        var ledger = Ledger(Slave);

        ledger.Step(13, [Slave with { Healthy = true }]);

        Assert.Equal(CaptiveRules.StartVolatility + 4, ledger.Find(2)!.Volatility);
    }

    [Fact]
    public void A_fighter_grows_more_volatile_each_day()
    {
        var ledger = Ledger(Slave);

        ledger.Step(23, [Slave with { CombatStat = 50 }]);
        Assert.Equal(CaptiveRules.StartVolatility, ledger.Find(2)!.Volatility);

        ledger.Step(25, [Slave with { CombatStat = 50 }]);
        Assert.Equal(CaptiveRules.StartVolatility + 5, ledger.Find(2)!.Volatility);
    }

    [Fact]
    public void Meeting_another_slave_counts_once_a_day_and_never_for_a_prisoner()
    {
        var other = new CaptiveSeen(4, Bond.OwnedByPlayer);
        var ledger = Ledger(Slave, other, Prisoner);

        ledger.Step(2, [Slave with { Near = [4, 3] }, other, Prisoner]);
        ledger.Step(3, [Slave with { Near = [4] }, other, Prisoner]);
        Assert.Equal(CaptiveRules.StartVolatility + CaptiveRules.MeetingSlave, ledger.Find(2)!.Volatility);

        ledger.Step(26, [Slave with { Near = [4] }, other, Prisoner]);
        Assert.Equal(CaptiveRules.StartVolatility + 2 * CaptiveRules.MeetingSlave, ledger.Find(2)!.Volatility, 6);
    }

    [Fact]
    public void Happenings_move_the_numbers_by_their_rates()
    {
        var ledger = Ledger(Slave);

        ledger.Damaged(2, 100);
        ledger.KnockedOut(2);
        ledger.Ate(2, 40);
        ledger.Worked(2, 4);

        var record = ledger.Find(2)!;
        Assert.Equal(CaptiveRules.StartVolatility - 2 + 4, record.Volatility);
        Assert.Equal(CaptiveRules.StartResistance - 1 - 5 - 2 - 2, record.Resistance);
    }

    [Fact]
    public void Numbers_stay_within_bounds()
    {
        var ledger = Ledger(Slave);

        ledger.Worked(2, 1000);

        Assert.Equal((100.0, 0.0), (ledger.Find(2)!.Volatility, ledger.Find(2)!.Resistance));
    }

    #endregion

    #region Talks and offers

    [Fact]
    public void A_talk_rests_six_hours_and_sways_resistance_once_a_day()
    {
        var ledger = Ledger(Slave);

        Assert.Equal(TalkResult.Swayed, ledger.Talk(2, 1));
        Assert.Equal(TalkResult.TooSoon, ledger.Talk(2, 6));
        Assert.Equal(TalkResult.Calmed, ledger.Talk(2, 7));
        Assert.Equal(TalkResult.Swayed, ledger.Talk(2, 25));

        var record = ledger.Find(2)!;
        Assert.Equal(0, record.Volatility);
        Assert.Equal(CaptiveRules.StartResistance - 20, record.Resistance);
    }

    [Fact]
    public void A_player_enslaved_or_an_unknown_character_cannot_be_talked_with()
    {
        var ledger = Ledger(Player);

        Assert.False(ledger.CanTalk(1, 1));
        Assert.Equal(TalkResult.TooSoon, ledger.Talk(99, 1));
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(40, 60)]
    [InlineData(0, 100)]
    public void The_acceptance_chance_is_100_minus_resistance(double resistance, double chance)
    {
        Assert.Equal(chance, CaptiveRules.AcceptChance(resistance));
    }

    [Theory]
    [InlineData(25, 0)]
    [InlineData(40, 15)]
    [InlineData(100, 75)]
    public void The_rebellion_chance_ramps_from_the_threshold(double volatility, double chance)
    {
        Assert.Equal(chance, CaptiveRules.RebellionChance(volatility));
    }

    [Theory]
    [InlineData(0, 70, 0, 100)]
    [InlineData(0, 10, 100, 90)]
    [InlineData(0, 35, 100, 65)]
    [InlineData(0, 70, 100, 30)]
    [InlineData(0, 35, 200, 30)]
    [InlineData(0, 70, 200, 0)]
    [InlineData(40, 30, 100, 30)]
    [InlineData(90, 30, 300, 0)]
    public void Combat_skill_lowers_the_offers_chance_by_the_setting(double resistance, double combat, int scale, double chance)
    {
        Assert.Equal(chance, CaptiveRules.AcceptChance(resistance, combat, scale));
    }

    [Fact]
    public void A_skilled_fighter_refuses_where_the_setting_makes_its_chance_nothing()
    {
        var willing = new CaptiveRecord { Resistance = 0 };

        int unscaled = Enumerable.Range(0, 500).Count(w => CaptiveChecks.Accepts((ulong)w, willing, 1, combatStat: 70));
        int scaled = Enumerable.Range(0, 500).Count(w => CaptiveChecks.Accepts((ulong)w, willing, 1, combatStat: 70, combatScale: 100));
        int never = Enumerable.Range(0, 500).Count(w => CaptiveChecks.Accepts((ulong)w, willing, 1, combatStat: 70, combatScale: 200));

        Assert.Equal(500, unscaled);
        Assert.InRange(scaled, 100, 200);
        Assert.Equal(0, never);
    }

    [Fact]
    public void An_offer_gets_one_answer_per_day_and_follows_resistance()
    {
        var stubborn = new CaptiveRecord { Resistance = 100 };
        var willing = new CaptiveRecord { Resistance = 0 };

        Assert.False(CaptiveChecks.Accepts(5, stubborn, 3));
        Assert.True(CaptiveChecks.Accepts(5, willing, 3));

        var half = new CaptiveRecord { Resistance = 50 };
        for (ulong w = 0; w < 50; w++) Assert.Equal(CaptiveChecks.Accepts(w, half, 1), CaptiveChecks.Accepts(w, half, 23.9));
        Assert.Contains(Enumerable.Range(0, 50), w => CaptiveChecks.Accepts((ulong)w, half, 1) != CaptiveChecks.Accepts((ulong)w, half, 25));
        int yes = Enumerable.Range(0, 2000).Count(w => CaptiveChecks.Accepts((ulong)w, half, 1));
        Assert.InRange(yes, 850, 1150);
    }

    [Fact]
    public void An_overseer_nearby_calms_a_slave_at_each_check()
    {
        var ledger = Ledger(Slave);

        ledger.Step(7, [Slave with { Overseen = true }]);

        Assert.Equal(CaptiveRules.StartVolatility + CaptiveRules.Overseen, ledger.Find(2)!.Volatility);
    }

    #endregion

    #region History

    [Fact]
    public void Each_day_closes_into_yesterday_and_the_average_keeps_three_days()
    {
        var ledger = Ledger(Slave);
        Assert.Null(ledger.Find(2)!.Yesterday);

        ledger.Step(24, [Slave with { Healthy = true }]);
        var first = (4 * CaptiveRules.Healthy, CaptiveRules.ResistancePerDay * 23 / 24);
        AssertPair(first, ledger.Find(2)!.Yesterday!.Value);

        ledger.Step(48, [Slave]);
        var record = ledger.Find(2)!;
        AssertPair((0, CaptiveRules.ResistancePerDay), record.Yesterday!.Value);
        AssertPair((first.Item1 / 2, (first.Item2 + CaptiveRules.ResistancePerDay) / 2), record.DailyAverage!.Value);

        ledger.Step(72, [Slave]);
        ledger.Step(96, [Slave]);
        Assert.Equal(CaptiveRules.HistoryDays, ledger.Find(2)!.Days.Count);
        AssertPair((0, CaptiveRules.ResistancePerDay), ledger.Find(2)!.DailyAverage!.Value);
    }

    /// <summary>
    /// Two changes are equal to six places.
    /// </summary>
    static void AssertPair((double Volatility, double Resistance) expected, (double Volatility, double Resistance) actual)
    {
        Assert.Equal(expected.Volatility, actual.Volatility, 6);
        Assert.Equal(expected.Resistance, actual.Resistance, 6);
    }

    #endregion

    #region Practice

    [Fact]
    public void A_restless_slave_practises_once_a_game_day()
    {
        var ledger = Ledger(Slave, Prisoner);
        ledger.Find(2)!.Volatility = CaptiveRules.RebellionThreshold + 1;

        Assert.Equal([2UL], ledger.Practise(2));
        Assert.Empty(ledger.Practise(10));
        Assert.Equal([2UL], ledger.Practise(25));
    }

    [Fact]
    public void A_slave_at_the_threshold_or_a_prisoner_never_practises()
    {
        var ledger = Ledger(Slave, Prisoner);
        ledger.Find(2)!.Volatility = CaptiveRules.RebellionThreshold;
        ledger.Find(3)!.Volatility = 90;

        Assert.Empty(ledger.Practise(2));
    }

    [Fact]
    public void A_slave_restless_late_in_the_day_still_practises_that_day()
    {
        var ledger = Ledger(Slave);
        Assert.Empty(ledger.Practise(2));

        ledger.Find(2)!.Volatility = 40;
        Assert.Equal([2UL], ledger.Practise(23));
        ledger.Find(2)!.Volatility = 10;
        Assert.Empty(ledger.Practise(23.5));
    }

    #endregion

    #region Saving

    [Fact]
    public void Saving_and_loading_keeps_every_record()
    {
        var ledger = Ledger(Slave with { Near = [] }, Prisoner, new CaptiveSeen(4, Bond.OwnedByPlayer));
        ledger.Step(2, [Slave with { Near = [4] }, Prisoner, new CaptiveSeen(4, Bond.OwnedByPlayer)]);
        ledger.Talk(2, 2);

        using var stream = new MemoryStream();
        ledger.Write(stream);
        stream.Position = 0;
        var loaded = new CaptiveLedger();
        loaded.Read(stream);

        var a = ledger.Find(2)!;
        var b = loaded.Find(2)!;
        Assert.Equal(ledger.Records.Keys, loaded.Records.Keys);
        Assert.Equal((a.Bond, a.Hours, a.Volatility, a.Resistance, a.LastTalk, a.LastSwayDay), (b.Bond, b.Hours, b.Volatility, b.Resistance,
            b.LastTalk, b.LastSwayDay));
        Assert.Equal(a.MetToday, b.MetToday);
        Assert.Equal(TalkResult.TooSoon, loaded.Talk(2, 3));
    }

    [Fact]
    public void Saving_keeps_the_daily_history()
    {
        var ledger = Ledger(Slave);
        ledger.Step(24, [Slave with { Healthy = true }]);
        ledger.Step(30, [Slave]);

        using var stream = new MemoryStream();
        ledger.Write(stream);
        stream.Position = 0;
        var loaded = new CaptiveLedger();
        loaded.Read(stream);

        Assert.Equal(ledger.Find(2)!.Days, loaded.Find(2)!.Days);
        Assert.Equal(ledger.Find(2)!.DayStart, loaded.Find(2)!.DayStart);
    }

    [Fact]
    public void Saving_keeps_the_day_of_practice()
    {
        var ledger = Ledger(Slave);
        ledger.Find(2)!.Volatility = 40;
        ledger.Practise(30);

        using var stream = new MemoryStream();
        ledger.Write(stream);
        stream.Position = 0;
        var loaded = new CaptiveLedger();
        loaded.Read(stream);

        Assert.Equal(1, loaded.Find(2)!.LastPracticeDay);
        Assert.Empty(loaded.Practise(31));
    }

    [Fact]
    public void A_ledger_saved_before_the_history_still_loads()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(2);
            w.Write(5.0);
            w.Write(1);
            w.Write(2UL);
            w.Write((byte)Bond.OwnedByPlayer);
            foreach (double value in (double[])[1, 4, 30, 60]) w.Write(value);
            w.Write(0);
            w.Write(false);
            w.Write(double.NegativeInfinity);
            w.Write(-1L);
            w.Write(0);
        }

        stream.Position = 0;
        var loaded = new CaptiveLedger();
        loaded.Read(stream);

        var record = loaded.Find(2)!;
        Assert.Equal((30.0, 60.0), (record.Volatility, record.Resistance));
        Assert.Equal((30.0, 60.0), record.DayStart);
        Assert.Null(record.Yesterday);
    }

    [Fact]
    public void A_ledger_saved_before_the_day_of_practice_still_loads()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(3);
            w.Write(5.0);
            w.Write(1);
            w.Write(2UL);
            w.Write((byte)Bond.OwnedByPlayer);
            foreach (double value in (double[])[1, 4, 30, 60]) w.Write(value);
            w.Write(0);
            w.Write(false);
            w.Write(double.NegativeInfinity);
            w.Write(-1L);
            w.Write(0);
            w.Write(28.0);
            w.Write(70.0);
            w.Write(0);
        }

        stream.Position = 0;
        var loaded = new CaptiveLedger();
        loaded.Read(stream);

        var record = loaded.Find(2)!;
        Assert.Equal((30.0, 60.0, (28.0, 70.0)), (record.Volatility, record.Resistance, record.DayStart));
        Assert.Equal(-1, record.LastPracticeDay);
    }

    [Fact]
    public void An_older_layout_loads_as_an_empty_ledger()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) w.Write(1);
        stream.Position = 0;

        var loaded = Ledger(Slave);
        loaded.Read(stream);

        Assert.Empty(loaded.Records);
    }

    #endregion
}
