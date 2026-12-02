using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using OpenArms.Rebellion;

namespace OpenArms.Captivity;

/// <summary>
/// The revolt the player leads (docs/open-arms.md "Revolt"): at the hour set every slave who agreed calls out, becomes an escaping slave and rises its
/// own way, with the rebellion ways of 0.4a aimed at the owner: a caged or ironed rebel works its locks, the rest sneak out, arm themselves or go for
/// the nearest guard. A guard knocked out near a rebel wins it: the fighters flee. A rebel 600 m from every guard is free, and makes its way to the Hub
/// to find the player again.
/// </summary>
public sealed class Revolt
{
    #region Fields

    /// <summary>
    /// Game hours between a rebel's tries at a lock and between its orders.
    /// </summary>
    public const double TryHours = 0.25, OrderHours = 0.05;

    /// <summary>
    /// How near a guard a fighting rebel goes for it: 100 m.
    /// </summary>
    public const float AttackReach = 1000;

    /// <summary>
    /// Each rebel's next order and tries at its locks (not saved: after a load it starts its tries again).
    /// </summary>
    readonly Dictionary<ulong, (double Next, int Tries)> _rebels = [];

    /// <summary>
    /// Guards knocked out since the last step.
    /// </summary>
    readonly List<CharacterId> _downed = [];

    #endregion

    #region Rising

    /// <summary>
    /// Notes a guard knocked out, for the next step.
    /// </summary>
    public void Downed(CharacterId who) => _downed.Add(who);

    /// <summary>
    /// The revolt of one captive: its hour comes, its rebels act, the win and the free.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held, IDictionary<ulong, ulong> runaways)
    {
        var captive = held.Captive;
        if (!double.IsNaN(captive.RevoltAt) && cw.Now >= captive.RevoltAt) Rise(cw, held);
        if (captive.Rising.Count == 0) return;

        Won(cw, held);
        foreach (ulong id in captive.Rising.ToList()) Act(cw, held, id, runaways);
        if (captive.Rising.Count == 0) captive.RevoltWon = false;
    }

    /// <summary>
    /// Clears the knocked out guards after every captive's step.
    /// </summary>
    public void EndStep() => _downed.Clear();

    /// <summary>
    /// The hour comes: each slave who agreed calls out and is an escaping slave.
    /// </summary>
    void Rise(CaptiveWorld cw, Held held)
    {
        var captive = held.Captive;
        captive.RevoltAt = double.NaN;
        foreach (ulong id in captive.Agreed)
        {
            if (cw.ByLasting(id) is not { Cold.SlaveState: CaptiveWorld.SlaveState } slave) continue;

            captive.Rising.Add(id);
            FixtureRegistry.TagEscaped(cw.World, slave.Cold);
            cw.Bark(slave.Id, CaptiveWorld.Pick(CaptivityLines.Rise, id));
        }

        captive.Agreed.Clear();
    }

    /// <summary>
    /// A guard down near a rebel wins the revolt.
    /// </summary>
    void Won(CaptiveWorld cw, Held held)
    {
        if (held.Captive.RevoltWon) return;

        var rebels = held.Captive.Rising.Select(cw.ByLasting).OfType<Found>().ToList();
        foreach (var guard in _downed.Select(cw.Resolve).OfType<Found>().Where(g => g.Cold.Faction == held.Owner))
        {
            if (rebels.Any(r => Vector3.Distance(r.At, guard.At) <= CaptivityRules.RiseReach)) held.Captive.RevoltWon = true;
        }
    }

    #endregion

    #region Rebels

    /// <summary>
    /// One rebel's step: free once clear of every guard; else its way.
    /// </summary>
    void Act(CaptiveWorld cw, Held held, ulong id, IDictionary<ulong, ulong> runaways)
    {
        if (cw.ByLasting(id) is not { Cold.SlaveState: CaptiveWorld.Escaping } rebel)
        {
            Drop(held, id);
            return;
        }

        if (cw.Guards(held.Owner, rebel.At, CaptivityRules.FreeDistance).Count == 0)
        {
            FixtureRegistry.FreeSlave(cw.World, rebel.Slot, rebel.Cold);
            runaways[id] = held.Id;
            Drop(held, id);
            return;
        }

        var (next, tries) = _rebels.GetValueOrDefault(id);
        if (cw.Now < next) return;

        _rebels[id] = (cw.Now + OrderHours, tries);
        var way = RebellionRules.WayOf(id, (long)cw.Today, rebel.Cold.IsImprisoned);
        if (rebel.Cold.IsImprisoned || LockSystem.WornShackles(rebel.Cold) is not null) TryLocks(cw, id, rebel, tries);
        else if (held.Captive.RevoltWon || way is Way.PickLocks or Way.SneakOut or Way.Rescue) Flee(cw, held, rebel);
        else Fight(cw, held, rebel, way);
    }

    /// <summary>
    /// A rebel leaves the revolt.
    /// </summary>
    void Drop(Held held, ulong id)
    {
        held.Captive.Rising.Remove(id);
        _rebels.Remove(id);
    }

    /// <summary>
    /// One try at the rebel's locks: its irons first, then its cage, which it leaves once open.
    /// </summary>
    void TryLocks(CaptiveWorld cw, ulong id, Found rebel, int tries)
    {
        _rebels[id] = (cw.Now + TryHours, tries + 1);
        double skill = rebel.Cold.Stats is { } stats ? stats[StatsEnumerated.Lockpicking] : 0;
        var cage = cw.CageOf(rebel.Cold);
        var held = LockSystem.WornShackles(rebel.Cold)?.Lock ?? (cage?.Lock is { Locked: true, Broken: false } l ? l : null);
        if (held is not null && !RebellionRules.Picks(id, cw.Today * 1000 + tries, skill, held.Level)) return;

        if (held is not null && cage?.Lock != held) held.Locked = false;
        else if (cage is not null) cw.World.Fixtures.SetLocked(cage, false);
        if (rebel.Cold.IsImprisoned && cage?.Lock is not { Locked: true }) cw.World.Fixtures.Release(cw.World, rebel.Id, rebel.Cold.Faction);
    }

    /// <summary>
    /// Sneaks away from the nearest guard.
    /// </summary>
    static void Flee(CaptiveWorld cw, Held held, Found rebel)
    {
        rebel.Cold.Orders |= Meitou.Simulation.Player.CharacterOrders.Sneak;
        if (rebel.Cold.Running?.Row == TaskType.MoveCusOrdered) return;

        var from = CaptiveWorld.Nearest(cw.Guards(held.Owner, rebel.At, float.MaxValue), rebel.At)?.At ?? rebel.At - Vector3.UnitX;
        var away = new Vector3(rebel.At.X - from.X, 0, rebel.At.Z - from.Z);
        away = away.LengthSquared() < 1 ? Vector3.UnitX : Vector3.Normalize(away);
        cw.Walk(rebel.Id, rebel.At + away * CaptivityRules.FreeDistance * 1.3f);
    }

    /// <summary>
    /// Arms itself first when it rose to, then goes for the nearest guard; with none in reach it flees.
    /// </summary>
    static void Fight(CaptiveWorld cw, Held held, Found rebel, Way way)
    {
        if (way == Way.Arm && !Armed(rebel.Cold))
        {
            if (rebel.Cold.Running?.Row != TaskType.FindWeapon) cw.World.GiveOrder(rebel.Id, TaskType.FindWeapon);
            return;
        }

        if (CaptiveWorld.Nearest(cw.Guards(held.Owner, rebel.At, AttackReach), rebel.At) is not { } guard)
        {
            Flee(cw, held, rebel);
            return;
        }

        if (rebel.Cold.Running is { Row: TaskType.UnprovokedFocusedMeleeAttack or TaskType.FocusedMeleeAttack }) return;

        cw.Attack(rebel.Id, guard.Id);
    }

    /// <summary>
    /// Whether a character holds a weapon.
    /// </summary>
    static bool Armed(CharacterCold c) => c.Inventory?.Items.Any(i => i.Section is "weapon" or "weapon1" or "weapon2" or "sword") == true;

    #endregion
}
