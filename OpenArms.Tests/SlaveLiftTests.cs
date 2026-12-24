using System.Reflection;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Player;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// Picking up the player's slaves (docs/open-arms.md "Picking up slaves"): the Harmony postfixes find their targets in the engine this mod builds
/// against, bind to them, and the rules they apply.
/// </summary>
public sealed class SlaveLiftTests
{
    /// <summary>
    /// The host's faction and another human's clan.
    /// </summary>
    const int Host = 2, Clan = 5;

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

    [Fact]
    public void A_player_lifts_only_its_own_factions_standing_slave()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        var add = typeof(PlayerRoster).GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        add.Invoke(world.Players, [Clan]);
        var carrier = world.Characters.Spawn(new CharacterHot { Health = 100 },
            new CharacterCold { Name = "Carrier", Faction = Host, IsPlayer = true, Medical = new MedicalState([]) }, 0);
        var slave = world.Characters.Spawn(new CharacterHot { Health = 100 },
            new CharacterCold { Name = "Slave", Faction = 0, SlaveState = 1, SlaveOwner = Clan, Medical = new MedicalState([]) }, 0);
        Assert.True(world.Characters.TryResolveNext(carrier, out int c));
        Assert.True(world.Characters.TryResolveNext(slave, out int s));

        Assert.False(SlaveLifts.Allows(world, c, s, liftable: false));

        world.Characters.Cold(s)!.SlaveOwner = Host;
        Assert.True(SlaveLifts.Allows(world, c, s, liftable: false));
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
