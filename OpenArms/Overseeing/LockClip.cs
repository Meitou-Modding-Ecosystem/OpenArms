using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// The work clip an overseer plays while it works a lock (docs/open-arms.md "Locking"): the crafting bench's, through the engine's combat move
/// hook (<c>ModContext.AddCombatMove</c>), run once over the lock's two seconds.
/// </summary>
public static class LockClip
{
    /// <summary>
    /// The clip the base game's crafting bench plays.
    /// </summary>
    public const string Animation = "generic use";

    /// <summary>
    /// The move for <paramref name="id"/>: the clip at the share of its lock's work done, or null when it works no lock now. Reads only the
    /// overseer job's last published locks, so it is safe from the animation's parallel step.
    /// </summary>
    public static CombatMove? Move(IReadOnlyDictionary<CharacterId, (double From, double Until)>? locking, World world, CharacterId id)
    {
        if (locking is null || !locking.TryGetValue(id, out var work)) return null;

        double now = world.GameHours;
        if (now < work.From || now >= work.Until || work.Until <= work.From) return null;

        return CombatMove.Clip(Animation, (float)((now - work.From) / (work.Until - work.From)));
    }
}
