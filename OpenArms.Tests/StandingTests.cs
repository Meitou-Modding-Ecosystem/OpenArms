using OpenArms.Captivity;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Standing's changes as the player sees them (docs/open-arms.md "Standing"), and the tags the warning takes for nobody's fault.
/// </summary>
public sealed class StandingTests
{
    #region Changes

    [Fact]
    public void Every_change_of_standing_is_noted_with_its_reason()
    {
        var captive = new PlayerCaptive { Standing = 50 };
        CaptivityBook.Caught(captive, StandingWhy.Scrounging);
        CaptivityBook.Disgraced(captive);
        CaptivityBook.Disgraced(captive);
        CaptivityBook.Sold(captive, "slavers");

        Assert.Equal(
            [
                (StandingWhy.Scrounging, 50.0, 30.0), (StandingWhy.CaughtRunning, 30.0, 0.0), (StandingWhy.CaughtRunning, 0.0, 0.0),
                (StandingWhy.Sold, 0.0, 0.0),
            ],
            captive.Unposted.Select(c => (c.Why, c.Before, c.After)));
        Assert.All(captive.Unposted, c => Assert.True(double.IsNaN(c.Hour)));
    }

    [Fact]
    public void A_quiet_day_and_work_are_noted_but_nothing_when_standing_does_not_move()
    {
        var captive = new PlayerCaptive { Standing = 100 };
        CaptivityBook.Worked(captive, 2);
        Assert.Empty(captive.Unposted);

        captive.Standing = 10;
        CaptivityBook.Worked(captive, 1);
        CaptivityBook.CountDay(captive, 1);
        CaptivityBook.CountDay(captive, 2);
        Assert.Equal([StandingWhy.Worked, StandingWhy.QuietDay], captive.Unposted.Select(c => c.Why));
    }

    [Fact]
    public void A_days_work_is_one_entry_and_the_log_keeps_the_last_few()
    {
        var captive = new PlayerCaptive();
        CaptivityBook.Log(captive, new StandingChange(StandingWhy.Worked, 0, 2, 10));
        CaptivityBook.Log(captive, new StandingChange(StandingWhy.Worked, 2, 4, 11));
        Assert.Equal((0.0, 4.0, 11.0), (captive.Changes[0].Before, captive.Changes[0].After, captive.Changes[0].Hour));

        CaptivityBook.Log(captive, new StandingChange(StandingWhy.Worked, 4, 6, 30));
        Assert.Equal(2, captive.Changes.Count);

        for (int i = 0; i < 10; i++) CaptivityBook.Log(captive, new StandingChange(StandingWhy.Seen, 6, 6, 40 + i));
        Assert.Equal(CaptivityBook.ChangesKept, captive.Changes.Count);
        Assert.Equal(49, captive.Changes[^1].Hour);
    }

    [Theory]
    [InlineData(StandingWhy.CaughtRunning, 0, 0, 0.5, true)]
    [InlineData(StandingWhy.CaughtRunning, 0, 0, 1.5, false)]
    [InlineData(StandingWhy.CalledBack, 40, 40, 0.2, true)]
    [InlineData(StandingWhy.StruckGuard, 0, 0, 0.1, true)]
    [InlineData(StandingWhy.Seen, 20, 0, 0.1, false)]
    public void A_burst_of_one_kind_within_the_hour_is_one_incident(StandingWhy why, double lastAfter, double after, double later, bool same) =>
        Assert.Equal(same, StandingNotes.SameIncident(new StandingChange(why, 50, lastAfter, 10), new StandingChange(why, lastAfter, after, 10 + later)));

    [Fact]
    public void Another_kind_of_change_is_never_the_same_incident() =>
        Assert.False(StandingNotes.SameIncident(new StandingChange(StandingWhy.CalledBack, 0, 0, 10), new StandingChange(StandingWhy.CaughtRunning, 0, 0, 10)));

    [Theory]
    [InlineData(20, 30, 25.0)]
    [InlineData(20, 60, 50.0)]
    [InlineData(96, 100, 100.0)]
    [InlineData(30, 40, null)]
    [InlineData(60, 20, null)]
    public void Standing_rising_past_a_quarter_mark_gets_a_message(double before, double after, double? reached) =>
        Assert.Equal(reached, StandingNotes.Reached(before, after));

    [Fact]
    public void Full_trust_says_the_master_may_be_asked_for()
    {
        Assert.Equal(CaptivityLines.TrustedNotice, StandingNotes.Milestone(100));
        Assert.Equal(CaptivityLines.MilestoneNotice, StandingNotes.Milestone(50));
    }

    [Fact]
    public void Every_reason_has_its_own_text() =>
        Assert.Equal(Enum.GetValues<StandingWhy>().Length, Enum.GetValues<StandingWhy>().Select(StandingNotes.Reason).Distinct().Count());

    [Theory]
    [InlineData(4, "+4")]
    [InlineData(-20, "-20")]
    [InlineData(0, "0")]
    public void A_change_shows_its_points_signed(double delta, string shown) => Assert.Equal(shown, CaptivityUi.Points(delta));

    [Fact]
    public void The_log_is_saved_and_an_older_save_reads_without_it()
    {
        var book = new CaptivityBook();
        var captive = book.Take(3, "slavers", 0);
        captive.Changes.Add(new StandingChange(StandingWhy.Seen, 40, 20, 12.5));
        var stream = new MemoryStream();
        book.Write(stream);

        stream.Position = 0;
        var read = new CaptivityBook();
        read.Read(stream);
        Assert.Equal([new StandingChange(StandingWhy.Seen, 40, 20, 12.5)], read.Captives[3].Changes);

        var older = new MemoryStream(stream.ToArray()[..^(1 + 4 + 1 + 24)]);
        var old = new CaptivityBook();
        old.Read(older);
        Assert.Empty(old.Captives[3].Changes);
    }

    #endregion

    #region Nobody's fault

    [Theory]
    [InlineData(true, 10, true)]
    [InlineData(false, 3000, true)]
    [InlineData(false, 40, false)]
    [InlineData(false, float.NaN, false)]
    public void A_tag_with_the_escort_down_or_the_owner_far_off_is_nobodys_fault(bool ownerDown, float apart, bool noFault) =>
        Assert.Equal(noFault, EscapeWarning.NoFault(ownerDown, apart));

    [Theory]
    [InlineData(40, 42, false)]
    [InlineData(40, 100, true)]
    [InlineData(float.NaN, 42, true)]
    [InlineData(40, float.NaN, true)]
    public void A_tag_again_soon_after_a_warning_is_escaping_only_if_the_slave_went_on_away(float warnedApart, float apart, bool wentOn) =>
        Assert.Equal(wentOn, EscapeWarning.WentOn(warnedApart, apart));

    #endregion
}
