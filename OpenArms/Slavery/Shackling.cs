using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace OpenArms.Slavery;

/// <summary>
/// Putting shackles on a captive by hand, as the Capture jobs and the overseer do (docs/open-arms.md "Capturing", "Overseer desk").
/// </summary>
public static class Shackling
{
    /// <summary>
    /// The pair goes from the worker's inventory onto the captive, locked; what the captive wore in that slot goes into its own inventory first.
    /// False, with the pair back in the worker's inventory, when it could not go on.
    /// </summary>
    public static bool Put(PopulationData data, CharacterCold worker, CharacterCold captive, ItemInstance pair)
    {
        if (worker.Inventory is not { } pack || captive.Inventory is not { } inventory || !pack.Remove(pair)) return false;

        pair.Lock!.Locked = true;
        Unwear(inventory, pair.EquipmentSection);
        if (!InventoryCommands.TryEquip(inventory, pair, captive))
        {
            pair.Section = "main";
            pack.Add(pair);
            return false;
        }

        CharacterRefresh.Refresh(data, captive, CharacterRefreshKind.Equipment);
        return true;
    }

    /// <summary>
    /// The worn slots an auto-shackled prisoner loses: boots, body armour and helmet.
    /// </summary>
    public static readonly string[] StrippedSections = ["boots", "armour", "head"];

    /// <summary>
    /// What a prisoner loses before its irons go on: what it wears in <see cref="StrippedSections"/> and its weapons (hip and back slots), anything
    /// locked on aside.
    /// </summary>
    public static List<ItemInstance> Gear(Inventory inventory) =>
        [.. inventory.Items.Where(i => !i.LockedOn && (StrippedSections.Contains(i.Section) || i.Section is "hip" or "back"))];

    /// <summary>
    /// Drops the prisoner's <see cref="Gear"/> on the ground at <paramref name="at"/>; returns how many items it lost.
    /// </summary>
    public static int Strip(World world, PopulationData? data, CharacterCold captive, Vector3 at)
    {
        if (captive.Inventory is not { } inventory) return 0;

        var gear = Gear(inventory);
        foreach (var item in gear)
        {
            inventory.Items.Remove(item);
            item.Section = "main";
            world.GroundItems.Drop(item, at, 0);
        }

        if (gear.Count > 0 && data is not null) CharacterRefresh.Refresh(data, captive, CharacterRefreshKind.Equipment);
        return gear.Count;
    }

    /// <summary>
    /// Locks a worn pair whose lock is open (picked or unlocked) again; false when there is no such pair or its lock is broken.
    /// </summary>
    public static bool Relock(CharacterCold captive)
    {
        if (Meitou.Simulation.Locks.LockSystem.ShackleSlot(captive) is not { Lock: { Broken: false, Locked: false } state }) return false;

        state.Locked = true;
        return true;
    }

    /// <summary>
    /// Unlocks the captive's irons and moves them into the worker's pack; when the pack has no room they stay on, unlocked. False when it wears
    /// none.
    /// </summary>
    public static bool TakeOff(PopulationData? data, CharacterCold worker, CharacterCold captive)
    {
        if (Meitou.Simulation.Locks.LockSystem.ShackleSlot(captive) is not { } pair || captive.Inventory is not { } inventory) return false;

        if (pair.Lock is { } state) state.Locked = false;
        if (worker.Inventory is not { } pack) return true;

        string section = pair.Section;
        inventory.Items.Remove(pair);
        pair.Section = "main";
        if (!pack.Add(pair))
        {
            pair.Section = section;
            inventory.Items.Add(pair);
            return true;
        }

        if (data is not null) CharacterRefresh.Refresh(data, captive, CharacterRefreshKind.Equipment);
        return true;
    }

    /// <summary>
    /// Moves what is worn in <paramref name="section"/> into the inventory's grid, when it is not locked on and there is room.
    /// </summary>
    static void Unwear(Inventory inventory, string section)
    {
        if (inventory.Items.FirstOrDefault(i => i.Section == section) is not { LockedOn: false } worn) return;

        var (place, x, y) = (worn.Section, worn.X, worn.Y);
        inventory.Items.Remove(worn);
        worn.Section = "main";
        if (inventory.Add(worn)) return;

        (worn.Section, worn.X, worn.Y) = (place, x, y);
        inventory.Items.Add(worn);
    }
}
