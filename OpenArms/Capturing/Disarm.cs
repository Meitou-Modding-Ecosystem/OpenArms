using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace OpenArms.Capturing;

/// <summary>
/// A capturer takes the captive's weapons (docs/open-arms.md "Capturing"): what it wears in its hip and back slots goes into the capturer's
/// inventory where there is room, else onto the ground at the capturer's feet.
/// </summary>
public static class Disarm
{
    #region Taking

    /// <summary>
    /// The weapons a captive wears: everything in its hip and back slots, any locked on aside.
    /// </summary>
    public static List<ItemInstance> Weapons(Inventory inventory) =>
        [.. inventory.Items.Where(i => i.Section is "hip" or "back" && !i.LockedOn)];

    /// <summary>
    /// Moves the captive's weapons into the capturer's inventory (its grid, then its bag); returns those that found no room, out of both.
    /// </summary>
    public static List<ItemInstance> Take(Inventory captive, Inventory? capturer)
    {
        var left = new List<ItemInstance>();
        foreach (var weapon in Weapons(captive))
        {
            captive.Items.Remove(weapon);
            weapon.Section = "main";
            if (capturer?.Add(weapon) != true) left.Add(weapon);
        }

        return left;
    }

    /// <summary>
    /// Disarms a captive: its weapons go to the capturer, what does not fit lies at <paramref name="at"/>; returns how many it lost.
    /// </summary>
    public static int From(World world, PopulationData data, CharacterCold capturer, CharacterCold captive, Vector3 at)
    {
        if (captive.Fighter is { IsAnimal: true } || captive.Inventory is not { } inventory) return 0;

        int count = Weapons(inventory).Count;
        if (count == 0) return 0;

        foreach (var weapon in Take(inventory, capturer.Inventory)) world.GroundItems.Drop(weapon, at, 0);
        CharacterRefresh.Refresh(data, captive, CharacterRefreshKind.Equipment);
        return count;
    }

    #endregion
}
