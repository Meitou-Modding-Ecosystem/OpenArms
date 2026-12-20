using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation.Player;
using OpenArms.Slavery;

namespace OpenArms.Captivity;

/// <summary>
/// The guards' rounds past the cells while the slaves are in (docs/open-arms.md "Reinforcements"): the place's guards keep within
/// <see cref="CaptivityRules.GuardReach"/> of it, and every <see cref="RoundHours"/> one of them in turn walks up to the cell. A guard near a slave
/// working a lock stops it, dark or not.
/// </summary>
public sealed class CageRounds
{
    #region State

    /// <summary>
    /// Game hours between rounds at a place: about a minute and a half.
    /// </summary>
    public const double RoundHours = 0.8;

    /// <summary>
    /// How far from the cell a guard on its round stands: 2 m.
    /// </summary>
    public const float AtCell = 20;

    /// <summary>
    /// How far from the place a guard that strayed is walked back to: 25 m.
    /// </summary>
    public const float PostRing = 250;

    /// <summary>
    /// The next round and whose turn it is, by place.
    /// </summary>
    readonly Dictionary<string, (double Next, int Turn)> _rounds = [];

    #endregion

    #region Rounds

    /// <summary>
    /// A captive's place while it is in: strayed guards walk back near it, and when a round is due the next guard walks up to the cell.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held)
    {
        var place = held.Captive.Place;
        string tag = Guards.Tag(place);
        var guards = Guards.Members(cw, tag);
        Gather(cw, guards, place);

        var (next, turn) = _rounds.GetValueOrDefault(tag, (double.NegativeInfinity, 0));
        if (!Due(next, cw.Now)) return;

        var awake = guards.Where(g => !CaptiveWorld.Down(g.Cold)).OrderBy(g => cw.Lasting(g.Id)).ToList();
        _rounds[tag] = (cw.Now + RoundHours, turn + 1);
        if (Turn(turn, awake.Count) is not { } i) return;

        cw.Walk(awake[i].Id, place + CaptivityCrew.Ring(turn, AtCell));
    }

    /// <summary>
    /// Whether a round set for <paramref name="next"/> is due at <paramref name="now"/>: it has come, or the clock went back (a load).
    /// </summary>
    public static bool Due(double next, double now) => now >= next || next - now > RoundHours;

    /// <summary>
    /// The guard whose round it is, the <paramref name="turn"/>th round among <paramref name="guards"/>; null with none.
    /// </summary>
    public static int? Turn(int turn, int guards) => guards == 0 ? null : (turn % guards + guards) % guards;

    /// <summary>
    /// The guards farther than <see cref="CaptivityRules.GuardReach"/> from the place walk back to a spot round it, so they stay its guards without
    /// crowding the cell.
    /// </summary>
    static void Gather(CaptiveWorld cw, List<Found> guards, Vector3 place)
    {
        for (int i = 0; i < guards.Count; i++)
        {
            var guard = guards[i];
            if (!Strayed(Vector3.Distance(guard.At, place)) || CaptiveWorld.Down(guard.Cold) || CaptivityCrew.Walking(guard)) continue;

            cw.Walk(guard.Id, place + CaptivityCrew.Ring(i, PostRing));
        }
    }

    /// <summary>
    /// Whether a guard <paramref name="distance"/> from its place strayed from it.
    /// </summary>
    public static bool Strayed(float distance) => distance > CaptivityRules.GuardReach;

    #endregion

    #region Catching

    /// <summary>
    /// Whether a slave is working a lock: its cage's, or its irons'.
    /// </summary>
    public static bool AtLock(TaskType? row) =>
        row is TaskType.PickLock or TaskType.PickLockOnShackles or TaskType.CutShackles or TaskType.BruteForceShackles;

    /// <summary>
    /// Whether a slave at a lock picks it, rather than cutting or forcing its shackles.
    /// </summary>
    public static bool Picking(TaskType? row) => row is TaskType.PickLock or TaskType.PickLockOnShackles;

    /// <summary>
    /// A guard catches a slave at a lock: one picking it learns stealth from it (<see cref="PickingLesson"/>), the slave stops and the guard says so.
    /// </summary>
    public static void Stop(CaptiveWorld cw, Held held, Found guard)
    {
        if (Picking(held.Who.Cold.Running?.Row)) PickingLesson.Learn(held.Who.Cold);
        PlayerOrders.Stop(cw.World, held.Who.Slot, held.Who.Cold);
        cw.Bark(guard.Id, CaptiveWorld.Pick(CaptivityLines.CaughtAtLock, (ulong)cw.World.Tick));
    }

    #endregion
}
