using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Carrying;
using Meitou.Simulation.Locks;

namespace OpenArms.Slavery;

/// <summary>
/// Keeps NPC looters away from the player's downed captives that carry a death item (docs/open-arms.md "Execution"): the Execution mod gives
/// characters a death item, and the game kills a downed body whose death item is taken, so a guard scavenging a comatose prisoner in the player's
/// cage killed it. The game's looting goal (177) has no imprisoned test, so this filter drops its desire for any NPC within its finder's range of
/// such a captive. Only the player decides what is taken from its captives.
/// </summary>
public sealed class CaptiveLootGuard : ITickSystem, IChooserOwner, IGoalDesireFilter
{
    #region Guarded captives

    /// <summary>
    /// The player's guarded captives and where each lies, gathered each slow world (serial) for the parallel think to read.
    /// </summary>
    readonly List<(CharacterId Id, Vector3 At)> _guarded = [];

    /// <summary>
    /// The guarded captives as of the last slow world.
    /// </summary>
    public IReadOnlyList<(CharacterId Id, Vector3 At)> Guarded => _guarded;

    /// <summary>
    /// Whether a captive is guarded: held in a cage or on a pole (<paramref name="imprisoned"/>) that the player's faction owns, down (so the game
    /// lets it be looted) and carrying a death item, which a looter's take would kill it with.
    /// </summary>
    public static bool Guards(bool imprisoned, bool down, int holderOwner, int playerFaction, bool deathItem) =>
        imprisoned && down && deathItem && playerFaction >= 0 && holderOwner == playerFaction;

    /// <summary>
    /// Gathers the guarded captives from the player's cages and poles.
    /// </summary>
    public void SlowWorld(World world)
    {
        _guarded.Clear();
        int player = world.Player.Faction;
        if (player < 0) return;

        foreach (var holder in world.Fixtures.All)
        {
            if (holder.Owner != player) continue;

            foreach (var id in holder.Occupants) Gather(world, holder, id, player);
        }
    }

    /// <summary>
    /// Adds one occupant of the player's holder when it is guarded.
    /// </summary>
    void Gather(World world, Fixture holder, CharacterId id, int player)
    {
        var table = world.Characters;
        if (!table.IsAlive(id) || table.Cold(id.Slot) is not { Medical: { Dead: false } medical, Inventory: { } inventory } captive) return;

        bool deathItem = inventory.All().Any(item => item.Death);
        if (!Guards(captive.IsImprisoned, medical.Incapacitated, holder.Owner, player, deathItem)) return;

        _guarded.Add((id, table.Next[id.Slot].Position));
    }

    #endregion

    #region Desire filter

    /// <summary>
    /// Registers the desire filter.
    /// </summary>
    public void Register(ChooserRegistry chooser) => chooser.DesireFilter(this);

    /// <summary>
    /// Goal 177 "Looting the dead" drops to 0, as a goal to pick and as the goal it holds, for an NPC within the finder's range of a guarded captive
    /// (<see cref="Blocks"/>); every other desire passes unchanged. Parallel: reads the last slow world's list and the last tick's places.
    /// </summary>
    public float Desire(World world, in GoalDesireAsk ask)
    {
        if (_guarded.Count == 0 || !Asked(ask.Type, ask.Kind, ask.Desire)) return ask.Desire;

        var table = world.Characters;
        if (!table.IsAlive(ask.Character)) return ask.Desire;

        var at = table.Previous[ask.Character.Slot].Position;
        foreach (var (id, where) in _guarded)
        {
            if (id != ask.Character && Blocks(at, where)) return 0;
        }

        return ask.Desire;
    }

    /// <summary>
    /// Whether the filter looks at an ask: goal 177 as the scorer weighs it or holds it, with a desire above 0.
    /// </summary>
    public static bool Asked(TaskType type, GoalDesireKind kind, float desire) =>
        type == TaskType.LootTheDead && kind is GoalDesireKind.Goal or GoalDesireKind.HeldScore && desire > 0;

    /// <summary>
    /// Whether a looter at <paramref name="looter"/> could pick a captive at <paramref name="captive"/>: within the finder's range, in 3D, bound
    /// included (<see cref="CarrySystem.ScavengeRange"/>).
    /// </summary>
    public static bool Blocks(Vector3 looter, Vector3 captive) =>
        Vector3.DistanceSquared(looter, captive) <= CarrySystem.ScavengeRange * CarrySystem.ScavengeRange;

    #endregion
}
