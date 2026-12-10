using HarmonyLib;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// Picking up the player's slaves (docs/open-arms.md "Picking up slaves"): the Harmony postfixes find their targets in the engine this mod builds
/// against, bind to them, and the rules they apply.
/// </summary>
public sealed class SlaveLiftTests
{
    [Fact]
    public void The_engine_has_the_lift_check_and_the_menu_the_patches_target()
    {
        Assert.NotNull(SlaveLifts.FriendTarget());
        Assert.NotNull(SlaveLifts.MenuTarget());
    }

    [Fact]
    public void The_lift_check_is_too_large_to_be_inlined()
    {
        // RyuJIT never inlines a method of more than 100 bytes of IL (without AggressiveInlining), so its callers always reach the postfix.
        var body = SlaveLifts.FriendTarget()!.GetMethodBody()!.GetILAsByteArray()!;

        Assert.True(body.Length > 100, $"{SlaveLifts.FriendCheck} is {body.Length} bytes of IL");
    }

    [Fact]
    public void Both_postfixes_bind_to_their_targets()
    {
        var harmony = new Harmony("open.arms.tests.lifts");
        try
        {
            foreach (var (target, postfix) in new[] { (SlaveLifts.FriendTarget()!, "FriendPostfix"), (SlaveLifts.MenuTarget()!, "MenuPostfix") })
            {
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(SlaveLifts), postfix));

                Assert.Contains(Harmony.GetPatchInfo(target)!.Postfixes, p => p.owner == harmony.Id);
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void A_lift_the_game_allows_stays_allowed()
    {
        Assert.True(SlaveLifts.Allows(null!, 0, 1, liftable: true));
    }

    [Theory]
    [InlineData(true, true, true, true, false, true)]
    [InlineData(false, true, true, true, false, false)]
    [InlineData(true, false, true, true, false, false)]
    [InlineData(true, true, false, true, false, false)]
    [InlineData(true, true, true, false, false, false)]
    [InlineData(true, true, true, true, true, false)]
    public void The_menu_offers_Pick_Up_on_a_free_standing_slave_once(bool slave, bool uncaged, bool notCarried, bool carriesNobody, bool has, bool offers) =>
        Assert.Equal(offers, SlaveLifts.Offers(slave, uncaged, notCarried, carriesNobody, has));
}
