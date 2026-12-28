using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// Overseers watching for slaves sneaking off, and the player's characters for slaves at their locks (docs/open-arms.md "Runaways", "Overseers' spot
/// meters"): Open Arms' own spot meter for each watcher and slave, filled the way
/// the game fills an NPC's meter on a sneaking player (engine docs/game/perception.md "Spotting a sneaker"): the view cone, the light, the runaway's
/// stealth and posture, and the overseer's task. The game gives a player's character no cone and no stealth test, so its own meter would find any
/// sneaker in sight range within seconds; its senses still decide the line of sight. Not saved: after a load the meters start empty.
/// </summary>
public sealed class OverseerLookout
{
    #region State

    /// <summary>
    /// The seconds a full meter takes to empty once the overseer no longer sees the runaway (the game's 260).
    /// </summary>
    public const float EmptySeconds = 260;

    /// <summary>
    /// How full a meter must already be for its runaway to be seen.
    /// </summary>
    public const float Full = 1;

    /// <summary>
    /// The game's escaping slave state.
    /// </summary>
    const byte Escaping = 2;

    /// <summary>
    /// Each overseer's meter on each runaway.
    /// </summary>
    readonly Dictionary<(CharacterId Overseer, CharacterId Runaway), float> _meters = [];

    /// <summary>
    /// The runaways an overseer saw at the last look.
    /// </summary>
    readonly HashSet<CharacterId> _spotted = [];

    /// <summary>
    /// The slaves seen at their locks at the last look, each with the first character of the player's that saw it.
    /// </summary>
    readonly Dictionary<CharacterId, CharacterId> _atLocks = [];

    /// <summary>
    /// Whether an overseer saw the sneaking runaway at the last look.
    /// </summary>
    public bool Spotted(CharacterId runaway) => _spotted.Contains(runaway);

    /// <summary>
    /// The slaves seen working their cage's or their irons' lock at the last look, each with who saw it.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, CharacterId> AtLocks => _atLocks;

    /// <summary>
    /// Whether a watcher's meter on a slave is full: it sees the slave.
    /// </summary>
    public bool Sees(CharacterId watcher, CharacterId slave) => Meter(watcher, slave) > Full;

    /// <summary>
    /// The meter an overseer has on a runaway (0: none).
    /// </summary>
    public float Meter(CharacterId overseer, CharacterId runaway) => _meters.GetValueOrDefault((overseer, runaway));

    #endregion

    #region Looking

    /// <summary>
    /// One look, <paramref name="seconds"/> after the last: by every overseer at every sneaking runaway of a human's, and by every character of the
    /// owner's at every slave of its working a lock.
    /// </summary>
    public void Step(World world, IEnumerable<CharacterId> overseers, float seconds)
    {
        _spotted.Clear();
        _atLocks.Clear();
        var looked = new HashSet<(CharacterId, CharacterId)>();
        var runaways = Runaways(world).ToList();
        foreach (var overseer in overseers)
        {
            if (!world.Characters.TryResolveNext(overseer, out int slot) || world.Characters.Cold(slot) is not { } eyes || Down(eyes)) continue;

            foreach (var runaway in runaways)
            {
                if (Look(world, (overseer, slot, eyes), runaway, seconds, looked)) _spotted.Add(runaway.Id);
            }
        }

        foreach (var worker in AtTheirLocks(world)) LookAtLock(world, worker, seconds, looked);
        Fade(looked, seconds);
    }

    /// <summary>
    /// Every character of the slave's owner that can look (<see cref="Watches"/>) looks at a slave working a lock; the first whose meter was
    /// already full has seen it.
    /// </summary>
    void LookAtLock(World world, (CharacterId Id, int Slot) worker, float seconds, HashSet<(CharacterId, CharacterId)> looked)
    {
        if (world.Characters.Cold(worker.Slot) is not { } target) return;

        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { } eyes || !Watches(eyes, target.SlaveOwner)) continue;

            var watcher = table.IdOf(slot);
            if (Look(world, (watcher, slot, eyes), worker, seconds, looked)) _atLocks.TryAdd(worker.Id, watcher);
        }
    }

    /// <summary>
    /// One look at one slave of the watcher's own faction's: in view, its meter fills; true when the meter was already full, so the slave is seen.
    /// Out of view the meter empties (<see cref="Fade"/>). Another clan's slave in a shared game is not its to watch.
    /// </summary>
    bool Look(World world, (CharacterId Id, int Slot, CharacterCold Cold) overseer, (CharacterId Id, int Slot) runaway, float seconds,
        HashSet<(CharacterId, CharacterId)> looked)
    {
        if (world.Characters.Cold(runaway.Slot) is not { } target || target.SlaveOwner != overseer.Cold.Faction) return false;

        var key = (overseer.Id, runaway.Id);
        float stealth = Orders.Stealth(target);
        float v = View(world, overseer.Slot, overseer.Cold, runaway.Slot, target, stealth);
        if (v <= 0) return false;

        looked.Add(key);
        float before = _meters.GetValueOrDefault(key);
        _meters[key] = Filled(before, v, stealth, Orders.Alertness(overseer.Cold), seconds);
        return before > Full;
    }

    /// <summary>
    /// Every meter of a pair not in view empties; an empty one is dropped.
    /// </summary>
    void Fade(HashSet<(CharacterId, CharacterId)> looked, float seconds)
    {
        foreach (var key in _meters.Keys.Where(k => !looked.Contains(k)).ToList())
        {
            float left = Emptied(_meters[key], seconds);
            if (left <= 0) _meters.Remove(key);
            else _meters[key] = left;
        }
    }

    #endregion

    #region Rules

    /// <summary>
    /// The view factor of an overseer on a sneaking runaway, as an NPC sees a sneaking player (<see cref="AggroSystem.SneakVisibility"/>): its
    /// facing, the range with the light of both (<see cref="SightMap.Range"/>), the runaway's stealth and a crawler's posture; 0 when out of view, or
    /// when the game's senses find no line of sight to it. Without the game's sight the line is taken as clear.
    /// </summary>
    static float View(World world, int slot, CharacterCold overseer, int target, CharacterCold runaway, float stealth)
    {
        var eye = world.Characters.Next[slot];
        var at = world.Characters.Next[target].Position;
        float range = world.Sight.Range(slot, target, AggroSystem.RangeOf(overseer, AggroSystem.OutdoorSight));
        float posture = runaway.Medical is { Crawling: true } or { Prone: true } ? 0.5f : 1;
        float v = AggroSystem.SneakVisibility(eye.Position, eye.Yaw, at, range, stealth, posture);
        if (v <= 0) return 0;

        return InLine(world, slot, target) ? v : 0;
    }

    /// <summary>
    /// Whether the game's senses of the overseer see the runaway (in range, nothing in the way); true without the game's sight.
    /// </summary>
    static bool InLine(World world, int slot, int target)
    {
        if (world.SystemOf<AggroSystem>() is not { } sight) return true;

        return sight.SensesOf(slot) is { } senses && senses.Sees(world.Characters.IdOf(target));
    }

    /// <summary>
    /// A meter after <paramref name="seconds"/> in view at <paramref name="v"/>: it fills by the seconds over the game's spot time
    /// (<see cref="Orders.SpotSeconds"/>), with no cap.
    /// </summary>
    public static float Filled(float meter, float v, float stealth, float alertness, float seconds)
    {
        if (alertness <= 0) return meter;

        return meter + seconds / Orders.SpotSeconds(v, stealth, alertness);
    }

    /// <summary>
    /// A meter after <paramref name="seconds"/> out of view: it falls by the seconds over <see cref="EmptySeconds"/>.
    /// </summary>
    public static float Emptied(float meter, float seconds) => meter - seconds / EmptySeconds;

    /// <summary>
    /// The sneaking runaways of a human's: characters the game tags escaping, out of any cage, sneaking, owned by a faction a human plays.
    /// </summary>
    static IEnumerable<(CharacterId Id, int Slot)> Runaways(World world)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { SlaveState: Escaping, IsImprisoned: false } c) continue;
            if (!Sneaking.Sneaks(c) || !Played.Faction(world, c.SlaveOwner)) continue;

            yield return (table.IdOf(slot), slot);
        }
    }

    /// <summary>
    /// The slaves of a human's working a lock: characters the game tags escaping (a rebel at its locks) inside a cage or in locked irons, owned by a
    /// faction a human plays. One sneaking off out of a cage is a runaway (<see cref="Runaways"/>) instead.
    /// </summary>
    static IEnumerable<(CharacterId Id, int Slot)> AtTheirLocks(World world)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { SlaveState: Escaping } c || !Played.Faction(world, c.SlaveOwner)) continue;
            if (!AtLock(c.IsImprisoned, LockSystem.WornShackles(c) is not null, Sneaking.Sneaks(c))) continue;

            yield return (table.IdOf(slot), slot);
        }
    }

    /// <summary>
    /// Whether an escaping slave is at a lock: caged, or in locked irons and not sneaking off.
    /// </summary>
    public static bool AtLock(bool caged, bool ironed, bool sneaks) => caged || ironed && !sneaks;

    /// <summary>
    /// Whether a character watches the slaves of <paramref name="owner"/> at their locks: one of the owner's, free, not caged, not down.
    /// </summary>
    public static bool Watches(CharacterCold c, int owner) =>
        c.Faction == owner && c.SlaveState == 0 && !c.IsImprisoned && !Down(c);

    /// <summary>
    /// Whether an overseer is in no state to look: knocked out or worse.
    /// </summary>
    static bool Down(CharacterCold c) => c.Medical is { Incapacitated: true };

    #endregion
}
