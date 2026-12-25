using System.Reflection;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// An overseer fetching food for the pens (docs/open-arms.md "Overseer desk"): what it takes from a storage.
/// </summary>
public sealed class FoodTests
{
    [Fact]
    public void Food_too_big_for_the_carrier_does_not_keep_it_from_food_that_fits()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var grid = new Inventory(10, 10);
        Assert.True(grid.Add(new ItemInstance { Record = "big", IsFood = true, Width = 3, Height = 3 }));
        Assert.True(grid.Add(new ItemInstance { Record = "small", IsFood = true, Width = 1, Height = 1 }));
        Store(world, "store", grid);
        var carrier = new Inventory(2, 2);

        Assert.Equal(1, Food.Take(world, "store", carrier));
        Assert.Equal(["small"], carrier.Items.Select(i => i.Record));
    }

    /// <summary>
    /// Adds a general storage at <paramref name="site"/> holding <paramref name="grid"/> to the world's machines.
    /// </summary>
    static void Store(World world, string site, Inventory grid)
    {
        var machine = new Machine { Site = site, Data = new MachineData { Id = "storage", Name = "Storage", Function = MachineData.GeneralStorageFunction, HasInventory = true }, Storage = grid };
        var add = typeof(MachineRegistry).GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(Machine)])
            ?? throw new InvalidOperationException("MachineRegistry.Add(Machine) is gone: update the test's storage setup.");
        add.Invoke(world.Machines, [machine]);
    }
}
