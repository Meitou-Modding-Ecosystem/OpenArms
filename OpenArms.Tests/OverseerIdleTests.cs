using Meitou.Simulation.Ai;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// An overseer with nothing to oversee does its other jobs until a pen needs it (docs/open-arms.md "Overseer desk", Rounds).
/// </summary>
public sealed class OverseerIdleTests
{
    [Fact]
    public void With_nothing_to_oversee_the_job_steps_aside_for_a_job_below_it()
    {
        var check = OverseerJob.Decide(runs: true, needed: false, otherJob: true);

        Assert.False(check.Can);
        Assert.Equal(OverseerJob.NothingToDo, check.Why);
    }

    [Fact]
    public void A_pen_that_needs_the_overseer_takes_it_back_from_its_other_job()
    {
        Assert.Equal(DecisionCheck.Run, OverseerJob.Decide(runs: false, needed: true, otherJob: true));
        Assert.Equal(DecisionCheck.Runs, OverseerJob.Decide(runs: true, needed: true, otherJob: true));
    }

    [Fact]
    public void An_overseer_with_no_other_job_keeps_watch_at_the_desk()
    {
        Assert.Equal(DecisionCheck.Runs, OverseerJob.Decide(runs: true, needed: false, otherJob: false));
        Assert.Equal(DecisionCheck.Run, OverseerJob.Decide(runs: false, needed: false, otherJob: false));
    }
}
