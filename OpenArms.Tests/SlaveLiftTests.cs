using Meitou.Simulation;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// Picking up the player's slaves (docs/open-arms.md "Picking up slaves"): the filter binds to the engine's lift filter delegate by reflection.
/// </summary>
public sealed class SlaveLiftTests
{
    /// <summary>
    /// The engine's lift filter delegate, as <c>Meitou.Simulation.Carrying.LiftFilter</c> declares it.
    /// </summary>
    delegate bool LiftFilter(World world, int carrier, int body, bool liftable);

    [Fact]
    public void The_filter_binds_to_the_engines_lift_filter_delegate()
    {
        var method = typeof(SlaveLifts).GetMethod(nameof(SlaveLifts.Allows))!;

        var filter = Delegate.CreateDelegate(typeof(LiftFilter), method);

        Assert.IsType<LiftFilter>(filter);
    }

    [Fact]
    public void A_lift_the_game_allows_stays_allowed()
    {
        Assert.True(SlaveLifts.Allows(null!, 0, 1, liftable: true));
    }
}
