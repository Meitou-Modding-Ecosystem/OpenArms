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

    [Fact]
    public void An_offer_gets_one_answer_per_six_hours_and_follows_resistance()
    {
        var stubborn = new CaptiveRecord { Resistance = 100 };
        var willing = new CaptiveRecord { Resistance = 0 };

        Assert.False(CaptiveChecks.Accepts(5, stubborn, 3));
        Assert.True(CaptiveChecks.Accepts(5, willing, 3));

        var half = new CaptiveRecord { Resistance = 50 };
        Assert.Equal(CaptiveChecks.Accepts(5, half, 1), CaptiveChecks.Accepts(5, half, 5));
        int yes = Enumerable.Range(0, 2000).Count(w => CaptiveChecks.Accepts((ulong)w, half, 1));
        Assert.InRange(yes, 850, 1150);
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
