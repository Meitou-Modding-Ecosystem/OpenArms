using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Player;

namespace OpenArms.Slavery;

/// <summary>
/// A slave sneaking away (docs/open-arms.md "Rebellion"): the game's sneak order, and whether the players' people have found it through the game's
/// spot meters (docs/game/perception.md "Spotting a sneaker" in the engine).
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
    /// Whether the sneaker in <paramref name="slot"/> has been found: it fights, or a character of a faction a human plays has spotted it (its spot
    /// meter on it is full). Without the game's sight a sneaker counts as found.
    /// </summary>
    public static bool Found(World world, int slot)
    {
        var table = world.Characters;
        if (table.Cold(slot) is not { } sneaker || sneaker.InCombat) return true;
        if (world.SystemOf<AggroSystem>() is not { } sight) return true;

        var who = table.IdOf(slot);
        for (int looker = 0; looker < table.HighWater; looker++)
        {
            if (looker == slot || !table.Next[looker].Alive || table.Cold(looker) is not { } c || !Played.Faction(world, c.Faction)) continue;
            if (sight.Spotted(looker, who)) return true;
        }

        return false;
    }
}
