using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// An overseer going after a desk's slave who runs (docs/open-arms.md "Overseer desk"): a slave of a pen tagged escaping (the game's state 2)
/// within <see cref="Reach"/> of the desk, and found if it sneaks, is attacked by the desk's overseer until it is down, then made the player's slave again; when it wakes, its
/// duty walks it back to its cage.
/// </summary>
public sealed class OverseerChase
{
    /// <summary>
    /// How far from the desk an overseer chases: 150 m.
    /// </summary>
    public const float Reach = 1500;

    /// <summary>
    /// The game's escaping slave state.
    /// </summary>
    const byte Escaping = 2;

    /// <summary>
    /// The slaves each overseer is after, so it calls out once per chase.
    /// </summary>
    readonly Dictionary<CharacterId, CharacterId> _after = [];

    /// <summary>
    /// The overseers on a chase now.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, CharacterId> After => _after;

    /// <summary>
    /// Brings down or takes back every desk's runaways; one sneaking off only once <paramref name="lookout"/> spotted it. An overseer
    /// <paramref name="asleep"/> (KenZzz's Auto-Sleep has it in bed or on its way) is left be.
    /// </summary>
    public void Step(World world, OverseerBoard board, OverseerLookout? lookout = null, Func<CharacterId, bool>? asleep = null)
    {
        foreach (var who in _after.Keys.Where(o => !world.Characters.IsAlive(o)).ToList()) _after.Remove(who);

        foreach (var desk in board.Desks.Values)
        {
            if (world.Buildings.Find(desk.Site) is not { Destroyed: false } site) continue;
            if (OverseerJob.HoldersAt(world, desk.Site) is not [var overseer, ..]) continue;
            if (asleep?.Invoke(world.Characters.IdOf(overseer)) == true) continue;

            int faction = Missions.FactionOf(world, desk);
            foreach (var pen in desk.Pens) Runaway(world, (site.Position, faction), overseer, pen, lookout);
        }
    }

    /// <summary>
    /// What happens to one pen's slave if it ran: taken back once down, else chased while near the desk. Only a slave of the desk's own faction: in a
    /// shared game another clan's slave held in its cage is not the overseer's to take.
    /// </summary>
    void Runaway(World world, (Vector3 At, int Faction) desk, int overseer, Pen pen, OverseerLookout? lookout)
    {
        var table = world.Characters;
        var slave = pen.Slave == 0 ? CharacterId.None : world.LastingIds.Find(new LastingId(pen.Slave));
        if (slave.IsNone || !table.TryResolveNext(slave, out int slot) || !table.Next[slot].Alive) return;
        if (table.Cold(slot) is not { SlaveState: Escaping, IsImprisoned: false } c || c.SlaveOwner != desk.Faction) return;

        var who = table.IdOf(overseer);
        if (c.Medical is { Unconscious: true } or { Crawling: true }) TakeBack(world, overseer, who, c);
        else if (Vector3.Distance(table.Next[slot].Position, desk.At) <= Reach && Noticed(world, slot, c, lookout)) Chase(world, who, slave);
    }

    /// <summary>
    /// Whether the overseer knows the runaway ran: one sneaking off only once it fights or an overseer spotted it (<see cref="Sneaking.Found"/>).
    /// </summary>
    static bool Noticed(World world, int slot, CharacterCold runaway, OverseerLookout? lookout) =>
        !Sneaking.Sneaks(runaway) || Sneaking.Found(world, slot, lookout is null ? null : lookout.Spotted);

    /// <summary>
    /// Attacks the runaway unprovoked (the player's attack on someone not hostile, as a runaway of its own side is), calling out when the chase
    /// starts.
    /// </summary>
    void Chase(World world, CharacterId overseer, CharacterId slave)
    {
        bool attacking = world.Characters.TryResolveNext(overseer, out int slot)
            && world.Characters.Cold(slot)?.Running is { Row: TaskType.UnprovokedFocusedMeleeAttack } run && run.Target == slave;
        if (attacking) return;

        if (_after.GetValueOrDefault(overseer) != slave) world.Bark(overseer, ModText.Get(Pick(Lines.OverseerChase, world.Tick)));
        _after[overseer] = slave;
        world.GiveOrder(overseer, TaskType.UnprovokedFocusedMeleeAttack, slave);
    }

    /// <summary>
    /// A runaway that is down is the player's slave again, obeying the overseer's squad.
    /// </summary>
    void TakeBack(World world, int slot, CharacterId overseer, CharacterCold slave)
    {
        FixtureRegistry.Enslave(world, slave, Played.Of(world, overseer));
        SlaveMasters.Hold(world, slave, world.Characters.Cold(slot)?.SquadId ?? -1);
        if (_after.Remove(overseer)) world.Bark(overseer, ModText.Get(Pick(Lines.OverseerCaught, world.Tick)));
    }

    /// <summary>
    /// One of a few lines, picked by the tick.
    /// </summary>
    static string Pick(string[] lines, long tick) => lines[(int)((ulong)tick % (ulong)lines.Length)];
}
