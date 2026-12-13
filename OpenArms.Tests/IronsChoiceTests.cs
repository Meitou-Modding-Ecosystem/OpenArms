using Meitou.Simulation.Items;
using OpenArms.Capturing;

namespace OpenArms.Tests;

/// <summary>
/// Which pair an overseer or a capturer puts on (docs/open-arms.md "Overseer desk"): leg irons on a race with shoes when there are any, else hive
/// irons, which fit anyone; only hive irons on a race without shoes.
/// </summary>
public sealed class IronsChoiceTests
{
    [Fact]
    public void A_race_with_shoes_gets_leg_irons_before_hive_irons()
    {
        var hive = Pair("hive", "armour");
        var legs = Pair("legs", "boots");

        Assert.Same(legs, CaptureScan.Best([hive, legs], noShoes: false));
    }

    [Fact]
    public void A_race_with_shoes_gets_hive_irons_when_they_are_all_there_is()
    {
        var hive = Pair("hive", "armour");

        Assert.Same(hive, CaptureScan.Best([hive], noShoes: false));
    }

    [Fact]
    public void A_race_without_shoes_gets_only_hive_irons()
    {
        var hive = Pair("hive", "armour");
        var legs = Pair("legs", "boots");

        Assert.Same(hive, CaptureScan.Best([legs, hive], noShoes: true));
        Assert.Null(CaptureScan.Best([legs], noShoes: true));
    }

    /// <summary>
    /// An unworn pair of irons worn in <paramref name="section"/>.
    /// </summary>
    static ItemInstance Pair(string record, string section) => new() { Record = record, EquipmentSection = section, IsLocked = true };
}
