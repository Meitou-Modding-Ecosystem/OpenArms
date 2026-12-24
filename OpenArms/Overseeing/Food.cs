using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Items;

namespace OpenArms.Overseeing;

/// <summary>
/// The food an overseer feeds slaves with (docs/open-arms.md "Overseer desk"): what it carries, or what it fetches from the player's storages
/// within the desk's reach. Food is any ITEM of <c>item function</c> 3; a slave eats what it carries by itself (engine <c>FeedSystem</c>).
/// </summary>
public static class Food
{
    /// <summary>
    /// How many units an overseer takes from a storage at a time.
    /// </summary>
    public const int Carry = 5;

    /// <summary>
    /// Whether a character carries food.
    /// </summary>
    public static bool Carries(CharacterCold c) => c.Inventory?.Searched(false).Any(Edible) == true;

    /// <summary>
    /// The nearest storage of <paramref name="faction"/> (-1: of any faction a human plays) within <paramref name="reach"/> of <paramref name="at"/>
    /// holding food, and where it stands; null for none.
    /// </summary>
    public static (string Site, Vector3 At)? Store(World world, Vector3 at, float reach, int faction = -1) =>
        Nearest(world, at, reach, grid => grid.Items.Any(Edible), faction);

    /// <summary>
    /// The nearest finished storage of <paramref name="faction"/> (-1: of any played faction) within <paramref name="reach"/> of
    /// <paramref name="at"/> whose inventory passes <paramref name="holds"/>, and where it stands; null for none.
    /// </summary>
    public static (string Site, Vector3 At)? Nearest(World world, Vector3 at, float reach, Func<Inventory, bool> holds, int faction = -1)
    {
        var stores = world.Buildings.All
            .Where(b => b is { Complete: true, Destroyed: false } && (faction >= 0 ? b.Owner == faction : Played.Faction(world, b.Owner)))
            .Where(b => Vector3.Distance(b.Position, at) <= reach && Grid(world, b.Id) is { } grid && holds(grid))
            .OrderBy(b => Vector3.DistanceSquared(b.Position, at))
            .ThenBy(b => b.Id, StringComparer.Ordinal);
        return stores.FirstOrDefault() is { } store ? (store.Id, store.Position) : null;
    }

    /// <summary>
    /// Takes up to <see cref="Carry"/> units of food from a storage into a carrier's inventory; returns the units taken.
    /// </summary>
    public static int Take(World world, string site, Inventory carrier)
    {
        if (Grid(world, site) is not { } grid) return 0;

        int taken = 0;
        foreach (var item in grid.Items.Where(Edible).ToList())
        {
            int got = InventoryCommands.MoveUnits(grid, item, Math.Min(Carry - taken, item.Quantity), carrier);
            taken += got;
            if (taken >= Carry || got == 0) break;
        }

        if (taken > 0) world.Machines.Touch();
        return taken;
    }

    /// <summary>
    /// Moves one unit of food from a carrier (its own items or its backpack's) into another inventory; whether one moved.
    /// </summary>
    public static bool GiveOne(Inventory carrier, Inventory into)
    {
        foreach (var owner in (Inventory?[])[carrier, carrier.Backpack?.Contents])
        {
            if (owner?.Items.FirstOrDefault(Edible) is { } item) return InventoryCommands.MoveUnits(owner, item, 1, into) == 1;
        }

        return false;
    }

    /// <summary>
    /// A storage's grid, if the site is one.
    /// </summary>
    static Inventory? Grid(World world, string site) => world.Machines.Find(site) is { Data.IsStorage: true, Storage: { } grid } ? grid : null;

    /// <summary>
    /// Whether an item is food, not a bag.
    /// </summary>
    static bool Edible(ItemInstance item) => item.IsFood && item.Contents is null;
}
