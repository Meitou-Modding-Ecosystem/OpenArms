using System.Numerics;
using Meitou.Simulation;

namespace OpenArms.Captivity;

/// <summary>
/// Daily work at the end of the road (docs/open-arms.md "Daily work"): each morning at roll call the guards search and feed the slaves and pick one
/// job the town has, march them there and set them all to it, keep round them all day and cage them at night; with no job they walk the rubbish
/// round. The leash holds while they are out.
/// </summary>
/// <param name="crew">What the steps share.</param>
public sealed class DailyWork(CaptivityCrew crew)
{
    /// <summary>
    /// How many of the owner's other slaves work with the player at most.
    /// </summary>
    public const int Gang = 6;

    /// <summary>
    /// One step of the day.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held)
    {
        var outing = crew.OutingOf(held.Id);
        bool day = CaptivityRules.WorkHours(cw.HourOfDay);
        if (day && (!outing.Opened || CaptivityRules.Day(outing.Began) != cw.Today)) Morning(cw, held, outing);
        else if (day) Work(cw, held, outing);
        else if (outing.Opened) Evening(cw, held, outing);
        else if (!held.Who.Cold.IsImprisoned && !crew.SpeechOf(held.Id).Busy) FirstDay.CagePlayer(cw, held);
    }

    /// <summary>
    /// Whether the player is out under guard now.
    /// </summary>
    public bool Out(Held held) => crew.OutingOf(held.Id).Opened;

    /// <summary>
    /// Roll call: out of the cells, searched, fed and told the day's job.
    /// </summary>
    void Morning(CaptiveWorld cw, Held held, Outing outing)
    {
        outing.Begin(cw.Now);
        outing.Opened = true;
        outing.Returning = false;
        outing.Slaves.Clear();
        outing.Site = CaptiveWork.Job(cw, held.Captive.Place, held.Owner, cw.Today);
        held.Captive.Work = outing.Site ?? "";

        if (held.Who.Cold.IsImprisoned) cw.LetOut(held.Who.Id);
        foreach (var slave in cw.Slaves(held.Owner, held.Captive.Place, CaptivityRules.WorkReach).Take(Gang))
        {
            if (slave.Cold.IsImprisoned) cw.LetOut(slave.Id);
            outing.Slaves.Add(slave.Id);
        }

        Gear.Confiscate(held.Who);
        CaptivityCrew.Breakfast(cw, held.Who, outing.Slaves);
        crew.Say(cw, held, outing.Site is null ? CaptivityLines.Rubbish : CaptivityLines.ToWork);
    }

    /// <summary>
    /// The day's work, the guards round it.
    /// </summary>
    void Work(CaptiveWorld cw, Held held, Outing outing)
    {
        if (cw.Now < outing.Next) return;

        outing.Next = cw.Now + (outing.Site is null ? CaptivityRules.RubbishStop : FirstDay.OrderHours);
        if (outing.Site is not { } site || cw.World.Machines.Find(site) is not { } machine)
        {
            Round(cw, held, outing);
            return;
        }

        CaptiveWork.SetTo(cw, held.Who, site);
        foreach (var slave in outing.Slaves.Select(cw.Resolve).OfType<Found>()) CaptiveWork.SetTo(cw, slave, site);
        CaptivityCrew.Surround(cw, CaptivityCrew.GuardsOf(cw, held), machine.Position, Guards.Post);
    }

    /// <summary>
    /// The rubbish round: the next stop along the walls.
    /// </summary>
    void Round(CaptiveWorld cw, Held held, Outing outing)
    {
        var stop = held.Captive.Place + CaptivityCrew.Ring(outing.Stop++, CaptivityRules.RubbishRadius);
        March(cw, held, outing, stop);
    }

    /// <summary>
    /// Night: the guards march the slaves back and lock them in.
    /// </summary>
    void Evening(CaptiveWorld cw, Held held, Outing outing)
    {
        if (!outing.Returning)
        {
            outing.Returning = true;
            outing.Next = cw.Now;
            crew.Say(cw, held, CaptivityLines.Night);
        }

        var spot = FirstDay.LineSpot(cw, held.Captive);
        if (Vector3.Distance(held.Who.At, spot) <= CaptiveWorld.UseReach * 3)
        {
            FirstDay.LockUp(cw, held, outing);
            crew.EndOuting(held.Id);
            return;
        }

        if (cw.Now < outing.Next) return;

        outing.Next = cw.Now + FirstDay.OrderHours;
        March(cw, held, outing, spot);
    }

    /// <summary>
    /// Walks a guard, the player and the slaves to a point, the guards round them.
    /// </summary>
    static void March(CaptiveWorld cw, Held held, Outing outing, Vector3 to)
    {
        var guards = CaptivityCrew.GuardsOf(cw, held);
        if (CaptiveWorld.Nearest(guards, held.Who.At) is { } leader) cw.Walk(leader.Id, to);
        cw.Walk(held.Who.Id, to + CaptivityCrew.Ring(1, 30));

        int i = 2;
        foreach (var slave in outing.Slaves.Select(cw.Resolve).OfType<Found>()) cw.Walk(slave.Id, to + CaptivityCrew.Ring(i++, 30));
        CaptivityCrew.Surround(cw, guards, to, Guards.Post);
    }
}
