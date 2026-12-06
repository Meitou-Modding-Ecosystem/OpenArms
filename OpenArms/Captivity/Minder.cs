using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Population;

namespace OpenArms.Captivity;

/// <summary>
/// A captive's minder (docs/open-arms.md "The minder"): one of the owner's guards who keeps by the slave whenever it is out of a cell and is its
/// master squad, so the game measures a walk away from it and not from a squad leader across the camp. Now and then it steps away for a moment,
/// the slave's chance to slip off; a slave it finds far off and not obeying is escaping, and its guards go for it.
/// </summary>
public sealed class Minder
{
    #region State

    /// <summary>
    /// How far from the slave the minder lets it get before walking back to it: 6 m.
    /// </summary>
    public const float Follow = 60;

    /// <summary>
    /// How close the minder comes: 3 m.
    /// </summary>
    public const float Beside = 30;

    /// <summary>
    /// How far from its minder, outside a break, a slave that is not obeying is escaping: 40 m.
    /// </summary>
    public const float Reach = 400;

    /// <summary>
    /// How far the minder walks off on a break: 25 m.
    /// </summary>
    public const float BreakAway = 250;

    /// <summary>
    /// How long a break lasts in game hours: about 45 seconds.
    /// </summary>
    public const double BreakHours = 0.4;

    /// <summary>
    /// The game hours between breaks: from 1.5 to 3 (about 3 to 5 minutes).
    /// </summary>
    public const double MinGap = 1.5, MaxGap = 3;

    /// <summary>
    /// How far from the slave the minder is spawned: 20 to 40 m.
    /// </summary>
    public const float SpawnNear = 200, SpawnFar = 400;

    /// <summary>
    /// Each captive's minder: its next break, the end of the break it is on, and whether it has reached the slave since it came or last walked off.
    /// </summary>
    readonly Dictionary<ulong, Watch> _watches = [];

    /// <summary>
    /// One minder's state.
    /// </summary>
    sealed class Watch
    {
        /// <summary>
        /// The game hour of the next break; NaN until set.
        /// </summary>
        public double NextBreak { get; set; } = double.NaN;

        /// <summary>
        /// The game hour the break ends; NaN off a break.
        /// </summary>
        public double BreakEnds { get; set; } = double.NaN;

        /// <summary>
        /// Whether the minder has reached the slave since it came or came back from a break.
        /// </summary>
        public bool Arrived { get; set; }
    }

    /// <summary>
    /// The tag of a captive's minder.
    /// </summary>
    public static string Tag(ulong captive) => "minder " + captive;

    #endregion

    #region Steps

    /// <summary>
    /// Whether a captive in <paramref name="stage"/> keeps a minder: everywhere but on the road, whose escort minds it.
    /// </summary>
    public static bool Needed(Stage stage) => stage != Stage.Travelling;

    /// <summary>
    /// The minder's squad, once loaded; -1 while it is still to come or the slave is in a cell (its place's guards keep it then).
    /// </summary>
    public static int SquadOf(CaptiveWorld cw, Held held) =>
        held.Who.Cold.IsImprisoned || !Needed(held.Captive.Stage) ? -1 : Guards.SquadOf(cw, Tag(held.Id));

    /// <summary>
    /// A step of an obeying captive's minder: sent for when there is none, and while the slave is out of a cell it keeps by it, takes its breaks and
    /// raises the alarm when the slave got away.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held, CaptivityCrew crew)
    {
        if (!Needed(held.Captive.Stage)) return;
        if (Guards.Members(cw, Tag(held.Id)).FirstOrDefault(m => !CaptiveWorld.Down(m.Cold)) is not { Id.IsNone: false } minder)
        {
            if (cw.World.Platoons.FindByTag(cw.ModId, Tag(held.Id)) is null) Spawn(cw, held);
            return;
        }

        var watch = WatchOf(held.Id);
        if (held.Who.Cold.IsImprisoned)
        {
            watch.Arrived = false;
            return;
        }

        if (OnBreak(cw, held, minder, watch)) return;

        float apart = Vector3.Distance(minder.At, held.Who.At);
        if (watch.Arrived && Escaping(apart, Obeying(held.Who.Cold)))
        {
            crew.Raise(cw, held, minder, CaptivityLines.MinderAlarm);
            return;
        }

        Keep(cw, held, minder, watch, apart);
    }

    /// <summary>
    /// A captive out of the book.
    /// </summary>
    public void Forget(ulong id) => _watches.Remove(id);

    /// <summary>
    /// The minder state of a captive.
    /// </summary>
    Watch WatchOf(ulong id)
    {
        if (!_watches.TryGetValue(id, out var watch)) _watches[id] = watch = new Watch();
        return watch;
    }

    /// <summary>
    /// Spawns a minder of the owner's: one guard of the squad nearest the slave, homed at the town it is in.
    /// </summary>
    static void Spawn(CaptiveWorld cw, Held held)
    {
        if (Guards.Population(cw.World) is not { } population || Guards.Template(cw, held.Who.At, held.Owner) is not { } template) return;

        int home = cw.NearestTown(held.Who.At);
        if (home < 0) return;

        var around = new Vector2(held.Who.At.X, held.Who.At.Z);
        int id = population.SpawnPlatoon(cw.World, held.Owner, template, home, around, SpawnNear, SpawnFar, 0, 1);
        if (cw.World.Platoons.Find(id) is not { } platoon) return;

        platoon.ModTags[cw.ModId] = Tag(held.Id);
        PopulationSystem.HoldPlatoon(cw.World, id, cw.ModId, true);
    }

    /// <summary>
    /// The minder walks back to the slave when it is more than <see cref="Follow"/> away.
    /// </summary>
    static void Keep(CaptiveWorld cw, Held held, Found minder, Watch watch, float apart)
    {
        if (apart <= Follow)
        {
            watch.Arrived = true;
            return;
        }

        if (!CaptivityCrew.Walking(minder) || apart > Reach / 2) cw.Walk(minder.Id, held.Who.At + CaptivityCrew.Ring((int)(held.Id % 8), Beside));
    }

    /// <summary>
    /// The break: when one is due the minder says so and walks off; true while it is away. Back, it walks over to find the slave.
    /// </summary>
    bool OnBreak(CaptiveWorld cw, Held held, Found minder, Watch watch)
    {
        if (double.IsNaN(watch.NextBreak) || watch.NextBreak - cw.Now > MaxGap) watch.NextBreak = cw.Now + Gap(cw.Draw(held.Id));
        if (!double.IsNaN(watch.BreakEnds))
        {
            if (cw.Now < watch.BreakEnds) return true;

            watch.BreakEnds = double.NaN;
            watch.NextBreak = cw.Now + Gap(cw.Draw(held.Id));
            return false;
        }

        if (cw.Now < watch.NextBreak || !watch.Arrived) return false;

        watch.BreakEnds = cw.Now + BreakHours;
        cw.Bark(minder.Id, CaptiveWorld.Pick(CaptivityLines.MinderBreak, (ulong)cw.World.Tick));
        cw.Walk(minder.Id, minder.At + CaptivityCrew.Ring((int)(cw.World.Tick % 8), BreakAway));
        return true;
    }

    /// <summary>
    /// The game hours to the next break for a draw in [0, 1).
    /// </summary>
    public static double Gap(double draw) => MinGap + draw * (MaxGap - MinGap);

    /// <summary>
    /// Whether a slave is obeying: in slave state 1, not sneaking, holding its Obedient Slave job and not walking a player's order.
    /// </summary>
    static bool Obeying(CharacterCold c) =>
        Obeys(ObedientSlave.Obeys(c), ObedientSlave.HasJob(c), c.Running is { Source: TaskSource.Order });

    /// <summary>
    /// Whether a slave is obeying, from its state and job and whether it walks a player's order.
    /// </summary>
    public static bool Obeys(bool obeysState, bool hasJob, bool ordered) => obeysState && hasJob && !ordered;

    /// <summary>
    /// Whether a slave <paramref name="apart"/> from its minder off a break is escaping: farther than <see cref="Reach"/> and not obeying. An obeying
    /// slave walked off by its job is only caught up with.
    /// </summary>
    public static bool Escaping(float apart, bool obeying) => apart > Reach && !obeying;

    #endregion
}
