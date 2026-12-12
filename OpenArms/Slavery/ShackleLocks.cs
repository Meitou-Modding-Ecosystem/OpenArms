using Meitou.Data;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;

namespace OpenArms.Slavery;

/// <summary>
/// Gives worn shackles that lost their lock a fresh one (docs/open-arms.md "Enslaving and gear"). The engine's item copy (<c>ItemInstance.Copied</c>,
/// behind <c>WithQuantity</c> and <c>Copy</c>) keeps <c>IsLocked</c> but drops <c>Lock</c>, so shackles bought from a trader or taken from a bench
/// come out with no lock: worn, they never count as locked irons, and a save writes no lock keys for them, so they load lockless again. A picked,
/// cut or broken lock is a lock that is open, never a missing one, so only that bug leaves a lockable piece without one.
/// </summary>
public sealed class ShackleLocks(GameDatabase data) : ITickSystem
{
    /// <summary>
    /// Ticks between the looks over everyone's worn shackles.
    /// </summary>
    public const int EveryTicks = 60;

    /// <summary>
    /// Looks over every character's worn shackles now and then.
    /// </summary>
    public void SlowWorld(World world)
    {
        if (world.Tick % EveryTicks != 0) return;

        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot)?.Inventory is not { } inventory) continue;

            foreach (var item in inventory.Items.Where(Lost)) item.Lock = Fresh(data.Find(item.Record));
        }
    }

    /// <summary>
    /// Whether a worn piece is lockable shackles with no lock (the boots or body slot the game reads shackles from).
    /// </summary>
    public static bool Lost(ItemInstance item) => item.IsLocked && item.Lock is null && LockSystem.CuffSection(item.Section);

    /// <summary>
    /// A locked lock as a new piece of <paramref name="record"/> gets one (the engine's <c>ItemFactory</c>: <c>lock level</c> 0 to 100 and
    /// <c>hardness</c>).
    /// </summary>
    public static LockState Fresh(GameRecord? record) => new()
    {
        Level = Math.Clamp(record?.Ints.GetValueOrDefault("lock level") ?? 0, 0, 100),
        Hardness = record?.Floats.GetValueOrDefault("hardness") ?? 0,
        Locked = true,
    };
}
