using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Player;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// Overseers watching for slaves sneaking off (docs/open-arms.md "Runaways"): Open Arms' own spot meter for each overseer and runaway, filled the way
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
    /// Whether an overseer saw the sneaking runaway at the last look.
    /// </summary>
    public bool Spotted(CharacterId runaway) => _spotted.Contains(runaway);

    /// <summary>
    /// The meter an overseer has on a runaway (0: none).
    /// </summary>
    public float Meter(CharacterId overseer, CharacterId runaway) => _meters.GetValueOrDefault((overseer, runaway));

    #endregion

    #region Looking

    /// <summary>
    /// One look by every overseer at every sneaking runaway of a human's, <paramref name="seconds"/> after the last.
    /// </summary>
    public void Step(World world, IEnumerable<CharacterId> overseers, float seconds)
    {
        _spotted.Clear();
        var runaways = Runaways(world).ToList();
        var looked = new HashSet<(CharacterId, CharacterId)>();
        foreach (var overseer in overseers)
        {
            if (!world.Characters.TryResolveNext(overseer, out int slot) || world.Characters.Cold(slot) is not { } eyes || Down(eyes)) continue;

            foreach (var (runaway, at) in runaways) Look(world, (overseer, slot, eyes), (runaway, at), seconds, looked);
        }

        Fade(looked, seconds);
    }

    /// <summary>
    /// One overseer's look at one runaway of its own faction's: in view, its meter fills and the runaway is seen if the meter was already full; else
    /// the meter empties. Another clan's runaway in a shared game is not its to watch.
    /// </summary>
    void Look(World world, (CharacterId Id, int Slot, CharacterCold Cold) overseer, (CharacterId Id, int Slot) runaway, float seconds,
        HashSet<(CharacterId, CharacterId)> looked)
    {
        if (world.Characters.Cold(runaway.Slot) is not { } target || target.SlaveOwner != overseer.Cold.Faction) return;

        var key = (overseer.Id, runaway.Id);
        float stealth = Orders.Stealth(target);
        float v = View(world, overseer.Slot, overseer.Cold, runaway.Slot, target, stealth);
        if (v <= 0) return;

        looked.Add(key);
        float before = _meters.GetValueOrDefault(key);
        _meters[key] = Filled(before, v, stealth, Orders.Alertness(overseer.Cold), seconds);
        if (before > Full) _spotted.Add(runaway.Id);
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
    /// Whether an overseer is in no state to look: knocked out or worse.
    /// </summary>
    static bool Down(CharacterCold c) => c.Medical is { Incapacitated: true };

    #endregion
}
