using Meitou.Simulation;
using Meitou.Simulation.Player;

namespace OpenArms.Slavery;

/// <summary>
/// A slave sneaking away (docs/open-arms.md "Rebellion"): the game's sneak order, and whether it has been found.
/// </summary>
public static class Sneaking
{
    /// <summary>
    /// Whether a character sneaks.
    /// </summary>
    public static bool Sneaks(CharacterCold c) => (c.Orders & CharacterOrders.Sneak) != 0;

    /// <summary>
    /// Sets or clears a character's sneak order.
    /// </summary>
    public static void Hide(CharacterCold c, bool hidden)
    {
        if (hidden) c.Orders |= CharacterOrders.Sneak;
        else c.Orders &= ~CharacterOrders.Sneak;
    }

    /// <summary>
    /// Whether the sneaker in <paramref name="slot"/> has been found: it fights, or an overseer spotted it (<paramref name="spotted"/>, the overseers'
    /// own spot meters, <see cref="Overseeing.OverseerLookout"/>).
    /// </summary>
    public static bool Found(World world, int slot, Func<CharacterId, bool>? spotted)
    {
        var table = world.Characters;
        if (table.Cold(slot) is not { } sneaker || sneaker.InCombat) return true;

        return spotted?.Invoke(table.IdOf(slot)) == true;
    }
}
