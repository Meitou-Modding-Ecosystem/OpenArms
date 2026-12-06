using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace OpenArms.Captivity;

/// <summary>
/// The scripted first day (docs/open-arms.md "The first day"): the 6 am roll call in front of the cell, breakfast, the dig at the nearest deposit (or
/// the rubbish round when there is none within 2 km), and the walk back to the cells while two guards talk of the buyers coming.
/// </summary>
/// <param name="crew">What the steps share.</param>
public sealed class FirstDay(CaptivityCrew crew)
{
    #region Steps

    /// <summary>
    /// How many other slaves held there line up with the player.
    /// </summary>
    public const int Others = 2;

    /// <summary>
    /// Game hours between repeated orders.
    /// </summary>
    public const double OrderHours = 0.25;

    /// <summary>
    /// Starts the day at roll call.
    /// </summary>
    public void Start(CaptiveWorld cw, Held held)
    {
        CaptivityBook.Enter(held.Captive, Stage.FirstDay, cw.Now);
        held.Captive.Step = DayStep.RollCall;
        crew.OutingOf(held.Id).Begin(cw.Now);
    }

    /// <summary>
    /// One step of the day.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held)
    {
        var outing = crew.OutingOf(held.Id);
        if (double.IsNaN(outing.Began)) outing.Begin(cw.Now);

        switch (held.Captive.Step)
        {
            case DayStep.RollCall: RollCall(cw, held, outing); break;
            case DayStep.Breakfast: Breakfast(cw, held, outing); break;
            case DayStep.Dig: Dig(cw, held, outing); break;
            case DayStep.WalkBack: WalkBack(cw, held, outing); break;
        }
    }

    /// <summary>
    /// Whether the player is out of its cell under guard now.
    /// </summary>
    public static bool Out(Held held) => held.Captive.Step is DayStep.Dig or DayStep.WalkBack;

    #endregion

    #region Roll call and breakfast

    /// <summary>
    /// The cell opens, the slaves line up in front of it, a guard searches them and gives the rundown; the day goes on once it is said.
    /// </summary>
    void RollCall(CaptiveWorld cw, Held held, Outing outing)
    {
        if (!outing.Opened)
        {
            LineUp(cw, held, outing);
            Gear.Confiscate(held.Who);
            crew.Say(cw, held, CaptivityLines.RollCall);
            outing.Opened = true;
            return;
        }

        if (crew.SpeechOf(held.Id).Busy) return;

        held.Captive.Step = DayStep.Breakfast;
        outing.Begin(cw.Now);
    }

    /// <summary>
    /// Lets the player and up to two other slaves held there out and walks them in front of the player's cell, the guards round them.
    /// </summary>
    static void LineUp(CaptiveWorld cw, Held held, Outing outing)
    {
        var spot = LineSpot(cw, held.Captive);
        cw.LetOut(held.Who.Id);
        cw.Walk(held.Who.Id, spot);

        var caged = cw.Slaves(held.Owner, held.Captive.Place, CaptivityRules.GuardReach).Where(s => s.Cold.IsImprisoned).Take(Others);
        int i = 1;
        foreach (var slave in caged)
        {
            cw.LetOut(slave.Id);
            cw.Walk(slave.Id, spot + CaptivityCrew.Ring(i++, 20));
            outing.Slaves.Add(slave.Id);
        }

        CaptivityCrew.Surround(cw, CaptivityCrew.GuardsOf(cw, held), spot, 80);
    }

    /// <summary>
    /// Where the slaves line up: in front of the player's cell.
    /// </summary>
    public static Vector3 LineSpot(CaptiveWorld cw, PlayerCaptive captive) =>
        cw.World.Fixtures.Find(captive.Cage) is { } cage ? FixtureRegistry.ExitSpot(cage) ?? captive.Place : captive.Place;

    /// <summary>
    /// The hungry are fed, then the guards march them out.
    /// </summary>
    void Breakfast(CaptiveWorld cw, Held held, Outing outing)
    {
        CaptivityCrew.Breakfast(cw, held.Who, outing.Slaves);
        held.Captive.Step = DayStep.Dig;
        outing.Begin(cw.Now);
    }

    #endregion

    #region Dig

    /// <summary>
    /// The dig at the nearest deposit until the player has dug 2 units, which a guard takes; the rubbish round when there is none.
    /// </summary>
    void Dig(CaptiveWorld cw, Held held, Outing outing)
    {
        if (!outing.Opened)
        {
            outing.Site = CaptiveWork.Deposit(cw, held.Captive.Place, held.Owner);
            crew.Say(cw, held, outing.Site is null ? CaptivityLines.Rubbish : CaptivityLines.ToTheDig);
            outing.Opened = true;
        }

        bool done = outing.Site is { } site ? Mine(cw, held, outing, site) : Rubbish(cw, held, outing);
        if (!done) return;

        held.Captive.Step = DayStep.WalkBack;
        outing.Begin(cw.Now);
    }

    /// <summary>
    /// The slaves work the deposit, the guards round it; true once the player dug enough or the time is up, and a guard has the ore.
    /// </summary>
    bool Mine(CaptiveWorld cw, Held held, Outing outing, string site)
    {
        if (cw.World.Machines.Find(site) is not { } machine) return true;

        int carried = CaptiveWork.Carried(cw, held.Who.Cold, site);
        if (outing.Baseline < 0) outing.Baseline = carried;
        bool enough = carried - outing.Baseline >= CaptivityRules.DigUnits || cw.Now - outing.Began >= CaptivityRules.DigHours;
        if (enough)
        {
            var guard = CaptiveWorld.Nearest(CaptivityCrew.GuardsOf(cw, held), held.Who.At);
            if (guard is { } g) CaptiveWork.HandOver(cw, held.Who.Cold, g.Cold, site);
            return true;
        }

        if (cw.Now < outing.Next) return false;

        outing.Next = cw.Now + OrderHours;
        CaptiveWork.SetTo(cw, held.Who, site);
        foreach (var slave in Slaves(cw, outing)) CaptiveWork.SetTo(cw, slave, site);
        CaptivityCrew.Surround(cw, CaptivityCrew.GuardsOf(cw, held), machine.Position, Guards.Post);
        return false;
    }

    /// <summary>
    /// The rubbish round: the slaves follow a guard along the walls, stopping to clear a patch at each stop; true after two game hours.
    /// </summary>
    bool Rubbish(CaptiveWorld cw, Held held, Outing outing)
    {
        if (cw.Now - outing.Began >= CaptivityRules.RubbishHours) return true;
        if (cw.Now < outing.Next) return false;

        outing.Next = cw.Now + CaptivityRules.RubbishStop;
        var stop = held.Captive.Place + CaptivityCrew.Ring(outing.Stop++, CaptivityRules.RubbishRadius);
        Lead(cw, held, outing, stop);
        return false;
    }

    /// <summary>
    /// Walks a guard, the player and the slaves with it to a point.
    /// </summary>
    void Lead(CaptiveWorld cw, Held held, Outing outing, Vector3 to)
    {
        var guards = CaptivityCrew.GuardsOf(cw, held);
        if (CaptiveWorld.Nearest(guards, held.Who.At) is { } leader) cw.Walk(leader.Id, to);
        cw.Walk(held.Who.Id, to + CaptivityCrew.Ring(1, 30));

        int i = 2;
        foreach (var slave in Slaves(cw, outing)) cw.Walk(slave.Id, to + CaptivityCrew.Ring(i++, 30));
        CaptivityCrew.Surround(cw, guards, to, Guards.Post);
    }

    /// <summary>
    /// The slaves taken along who still live.
    /// </summary>
    static IEnumerable<Found> Slaves(CaptiveWorld cw, Outing outing) => outing.Slaves.Select(cw.Resolve).OfType<Found>();

    #endregion

    #region Walk back

    /// <summary>
    /// What the guards say on the walk back: where the captive goes tomorrow, or that it stays where it is (at Rebirth, or the last slave market).
    /// </summary>
    static string[] WalkBackLines(CaptiveWorld cw, Held held)
    {
        bool stays = Escort.Destination(cw, held.Captive, held.Owner) < 0;
        bool holyNation = Escort.HolyNationKeeps(cw, held.Captive, held.Owner);
        return CaptivityLines.WalkBackFor(stays, holyNation);
    }

    /// <summary>
    /// The guards march them back to the cells, two of them talking, and lock them in: the player then waits for the road.
    /// </summary>
    void WalkBack(CaptiveWorld cw, Held held, Outing outing)
    {
        if (!outing.Opened)
        {
            crew.Say(cw, held, WalkBackLines(cw, held), speakers: 2);
            outing.Opened = true;
        }

        var spot = LineSpot(cw, held.Captive);
        if (Vector3.Distance(held.Who.At, spot) > CaptiveWorld.UseReach * 3)
        {
            if (cw.Now < outing.Next) return;

            outing.Next = cw.Now + OrderHours;
            Lead(cw, held, outing, spot);
            return;
        }

        LockUp(cw, held, outing);
        CaptivityBook.Enter(held.Captive, Stage.Waiting, cw.Now);
        crew.EndOuting(held.Id);
    }

    /// <summary>
    /// Locks the player in its cell and the other slaves in free cells near it.
    /// </summary>
    public static void LockUp(CaptiveWorld cw, Held held, Outing outing)
    {
        CagePlayer(cw, held);
        foreach (var slave in Slaves(cw, outing))
        {
            if (cw.FreeCage(held.Captive.Place, CaptivityRules.GuardReach, slave.Id) is { } free) cw.Cage(slave.Id, free);
        }
    }

    /// <summary>
    /// Locks the player in its cell, else a free one near it, which becomes its cell.
    /// </summary>
    public static bool CagePlayer(CaptiveWorld cw, Held held)
    {
        if (cw.World.Fixtures.Find(held.Captive.Cage) is { } cage && cw.Cage(held.Who.Id, cage)) return true;
        if (cw.FreeCage(held.Captive.Place, CaptivityRules.GuardReach, held.Who.Id) is not { } free || !cw.Cage(held.Who.Id, free)) return false;

        held.Captive.Cage = free.Id;
        return true;
    }

    #endregion
}
