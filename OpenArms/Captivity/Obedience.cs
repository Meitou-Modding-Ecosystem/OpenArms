using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;

namespace OpenArms.Captivity;

/// <summary>
/// Keeps an enslaved player character obeying (docs/open-arms.md "Obedience"). The game's escape test takes a slave with no living master for escaped
/// once it stands outside its owner's town, and an escape drops the Obedient Slave job for good. So a captive always has a master squad, its Obedient
/// Slave job comes back every half game hour, and an escaping captive that stayed among its owner's people for half a game hour falls back in line.
/// </summary>
public sealed class Obedience
{
    #region State

    /// <summary>
    /// Game hours between looks at a captive's job, and how long an escaping captive stays among its owner's people before it falls back in line.
    /// </summary>
    public const double CheckHours = 0.5;

    /// <summary>
    /// The game hour each captive's job is looked at next.
    /// </summary>
    readonly Dictionary<ulong, double> _next = [];

    /// <summary>
    /// The game hour since which each escaping captive has stayed among its owner's people.
    /// </summary>
    readonly Dictionary<ulong, double> _stayed = [];

    #endregion

    #region Master

    /// <summary>
    /// The squad a captive obeys: <paramref name="stageSquad"/> (its escort or its place's guards) when there is one, else the master it has while
    /// that squad's leader lives, else the owner's nearest squad with a living leader, one with slave goals first; -1 for none.
    /// </summary>
    public static int Master(CaptiveWorld cw, Held held, int stageSquad)
    {
        if (stageSquad >= 0) return stageSquad;

        int current = held.Who.Cold.SlaveMaster;
        if (Leads(cw, current)) return current;

        var squads = cw.Guards(held.Owner, held.Who.At, float.MaxValue)
            .Where(g => g.Cold.SquadId >= 0 && Leads(cw, g.Cold.SquadId))
            .Select(g => new Candidate(g.Cold.SquadId, Vector3.DistanceSquared(g.At, held.Who.At), HasSlaveGoals(cw, g.Cold.SquadId)));
        return Pick(squads);
    }

    /// <summary>
    /// A squad that is there and whose leader is alive.
    /// </summary>
    static bool Leads(CaptiveWorld cw, int squad) => squad >= 0 && cw.Resolve(cw.LeaderOf(squad)) is not null;

    /// <summary>
    /// Whether a squad's AI gives its slaves goals (its Slave AI Goals), which the Obedient Slave job works through.
    /// </summary>
    static bool HasSlaveGoals(CaptiveWorld cw, int squad) =>
        cw.World.Squads.Find(squad)?.Ai is { } board && board.Roles.Length > (int)AiRole.Slave && board.Roles[(int)AiRole.Slave].Count > 0;

    /// <summary>
    /// One squad a captive could obey: its id, the squared distance of its nearest member, and whether it has slave goals.
    /// </summary>
    public readonly record struct Candidate(int Squad, float Distance, bool SlaveGoals);

    /// <summary>
    /// The nearest squad with slave goals, else the nearest squad; -1 for none.
    /// </summary>
    public static int Pick(IEnumerable<Candidate> candidates) => candidates
        .OrderByDescending(c => c.SlaveGoals)
        .ThenBy(c => c.Distance)
        .Select(c => c.Squad)
        .DefaultIfEmpty(-1)
        .First();

    #endregion

    #region Steps

    /// <summary>
    /// A captive's look every <see cref="CheckHours"/>: obeying, it gets the Obedient Slave job back if it lost it; escaping, it falls back in line
    /// once it has stayed among its owner's people for as long.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held, int master, bool chased)
    {
        var c = held.Who.Cold;
        if (c.SlaveState == CaptiveWorld.Escaping)
        {
            Loose(cw, held, master, chased);
            return;
        }

        _stayed.Remove(held.Id);
        if (_next.TryGetValue(held.Id, out double next) && !Due(next, cw.Now)) return;

        _next[held.Id] = cw.Now + CheckHours;
        if (NeedsJob(c.SlaveState, ObedientSlave.HasJob(c), c.IsImprisoned)) GiveJob(cw, c, master);
    }

    /// <summary>
    /// Whether a look set for <paramref name="next"/> is due at <paramref name="now"/>: it has come, or the clock went back (a load).
    /// </summary>
    public static bool Due(double next, double now) => now >= next || next - now > CheckHours;

    /// <summary>
    /// A captive out of the book.
    /// </summary>
    public void Forget(ulong id)
    {
        _next.Remove(id);
        _stayed.Remove(id);
    }

    /// <summary>
    /// Whether a captive in slave state <paramref name="state"/> gets the Obedient Slave job back: an obeying slave without it, out of a cage
    /// (a caged slave's job plans nothing until it is let out, and letting it out gives the job back anyway).
    /// </summary>
    public static bool NeedsJob(byte state, bool hasJob, bool caged) => state == CaptiveWorld.SlaveState && !hasJob && !caged;

    /// <summary>
    /// Adds the Obedient Slave job toward the master squad's leader, as the game adds it when a character is enslaved, which turns the jobs on.
    /// </summary>
    static void GiveJob(CaptiveWorld cw, CharacterCold c, int master)
    {
        var leader = cw.LeaderOf(master);
        var job = leader.IsNone ? PermaJob.Untargeted(TaskType.SlaveObedience) : PermaJob.OfCharacter(TaskType.SlaveObedience, leader);
        PermaJobs.Add(c, TaskType.SlaveObedience, job);
    }

    /// <summary>
    /// An escaping captive: once it has stayed among its owner's people for <see cref="CheckHours"/> without running, hiding or fighting, it is its
    /// owner's obedient slave again, and the guards remember the trouble.
    /// </summary>
    void Loose(CaptiveWorld cw, Held held, int master, bool chased)
    {
        if (!Stays(cw, held, chased))
        {
            _stayed.Remove(held.Id);
            return;
        }

        if (!_stayed.TryGetValue(held.Id, out double since)) _stayed[held.Id] = since = cw.Now;
        if (!FallsBack(since, cw.Now) || master < 0) return;

        _stayed.Remove(held.Id);
        FixtureRegistry.Enslave(cw.World, held.Who.Cold, held.Owner, master);
        held.Who.Cold.RecentlyWanted = 0;
        held.Captive.Escaped = false;
        held.Captive.Lost = false;
        CaptivityBook.Caught(held.Captive, StandingWhy.CameBack);
    }

    /// <summary>
    /// Whether an escaping captive stays put among its owner's people: not chased by its guards, not in a revolt, fighting, down, sneaking or
    /// locked up, and one of its owner's people within <see cref="CaptivityRules.GuardReach"/>.
    /// </summary>
    static bool Stays(CaptiveWorld cw, Held held, bool chased)
    {
        var c = held.Who.Cold;
        bool hiding = (c.Orders & CharacterOrders.Sneak) != 0;
        bool amongOwners = cw.Guards(held.Owner, held.Who.At).Count > 0;
        return Stays(chased, held.Captive.Rising.Count > 0, c.InCombat, CaptiveWorld.Down(c), hiding, c.IsImprisoned, amongOwners);
    }

    /// <summary>
    /// Whether an escaping captive stays put, from what it is doing.
    /// </summary>
    public static bool Stays(bool chased, bool rising, bool fighting, bool down, bool hiding, bool lockedUp, bool amongOwners) =>
        !chased && !rising && !fighting && !down && !hiding && !lockedUp && amongOwners;

    /// <summary>
    /// Whether an escaping captive that has stayed put since <paramref name="since"/> falls back in line at <paramref name="now"/>.
    /// </summary>
    public static bool FallsBack(double since, double now) => now - since >= CheckHours;

    #endregion
}
