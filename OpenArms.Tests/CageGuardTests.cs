using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// A pen's cage kept for its slave while it is out (docs/open-arms.md "Overseer desk"): the game's own caging, the cage finder and the Put in order's
/// named cage leave it to that slave, whoever does the caging (the player, another mod's town guard, an arrest).
/// </summary>
public sealed class CageGuardTests
{
    [Fact]
    public void The_engine_has_the_caging_the_finder_and_the_named_cage_the_patches_target()
    {
        Assert.NotNull(CageGuard.CagingTarget());
        Assert.NotNull(CageGuard.FinderTarget());
        Assert.NotNull(CageGuard.ChosenTarget());
    }

    [Fact]
    public void The_finder_patch_lands_on_the_finder_body_whose_sixth_argument_is_the_skip_filter()
    {
        var target = CageGuard.FinderTarget()!;
        var parameters = target.GetParameters();

        Assert.Equal(CageGuard.FinderAmong, target.Name);
        Assert.Equal(typeof(Func<Fixture, bool>), parameters[5].ParameterType);
    }

    [Fact]
    public void The_caging_hands_the_prefix_the_prisoner_and_the_cage_in_either_shape()
    {
        var parameters = CageGuard.CagingTarget()!.GetParameters();

        Assert.Equal(typeof(CharacterId), parameters[1].ParameterType);
        Assert.Equal(typeof(Fixture), parameters[2].ParameterType);
        Assert.InRange(parameters.Length, 6, 7);
        Assert.All(parameters[5..], p => Assert.Equal(typeof(bool), p.ParameterType));
    }

    [Fact]
    public void Every_target_is_too_large_to_be_inlined()
    {
        // RyuJIT never inlines a method of more than 100 bytes of IL (without AggressiveInlining), so its callers always reach the patch.
        foreach (var target in new[] { CageGuard.CagingTarget()!, CageGuard.FinderTarget()!, CageGuard.ChosenTarget()! })
        {
            int size = target.GetMethodBody()!.GetILAsByteArray()!.Length;
            Assert.True(size > 100, $"{target.Name} is {size} bytes of IL");
        }
    }

    [Fact]
    public void Every_patch_binds_to_its_target()
    {
        var harmony = new Harmony("open.arms.tests.cage-guard");
        try
        {
            harmony.Patch(CageGuard.CagingTarget()!, prefix: new HarmonyMethod(typeof(CageGuard), "CagingPrefix"));
            harmony.Patch(CageGuard.FinderTarget()!, prefix: CageGuard.FinderPatch());
            harmony.Patch(CageGuard.ChosenTarget()!, postfix: new HarmonyMethod(typeof(CageGuard), "ChosenPostfix"));

            Assert.Contains(Harmony.GetPatchInfo(CageGuard.CagingTarget()!)!.Prefixes, p => p.owner == harmony.Id);
            Assert.Contains(Harmony.GetPatchInfo(CageGuard.FinderTarget()!)!.Prefixes, p => p.owner == harmony.Id);
            Assert.Contains(Harmony.GetPatchInfo(CageGuard.ChosenTarget()!)!.Postfixes, p => p.owner == harmony.Id);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void The_game_cages_nobody_but_its_slave_in_a_cage_kept_for_it_and_anyone_in_another()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var slave = Spawn(world, "slave");
        var stranger = Spawn(world, "stranger");
        var kept = Cage("kept");
        var other = Cage("other");
        var harmony = new Harmony("open.arms.tests.cage-guard.caging");
        try
        {
            CageGuard.Keep(() => new Dictionary<string, CharacterId> { [kept.Id] = slave });
            harmony.Patch(CageGuard.CagingTarget()!, prefix: new HarmonyMethod(typeof(CageGuard), "CagingPrefix"));

            Assert.False(world.Fixtures.Imprison(world, stranger, kept));
            Assert.True(kept.Occupant.IsNone);
            Assert.True(world.Fixtures.Imprison(world, slave, kept));
            Assert.True(world.Fixtures.Imprison(world, stranger, other));
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            CageGuard.Keep(() => new Dictionary<string, CharacterId>());
        }
    }

    [Theory]
    [InlineData("a", 1, 2, true)]
    [InlineData("a", 1, 1, false)]
    [InlineData("b", 1, 2, false)]
    public void A_kept_cage_refuses_anyone_but_its_slave(string cage, int keptFor, int who, bool refuses)
    {
        var kept = new Dictionary<string, CharacterId> { ["a"] = Id(keptFor) };

        Assert.Equal(refuses, Reservations.Refuses(kept, cage, Id(who)));
    }

    [Fact]
    public void The_finder_leaves_out_the_cages_kept_for_others_and_keeps_its_own_skips()
    {
        var kept = new Dictionary<string, CharacterId> { ["a"] = Id(1) };
        Func<Fixture, bool> own = f => f.Id == "c";

        var skip = CageGuard.Skip(own, Id(2), kept)!;

        Assert.True(skip(Cage("a")));
        Assert.False(skip(Cage("b")));
        Assert.True(skip(Cage("c")));
        Assert.False(CageGuard.Skip(own, Id(1), kept)!(Cage("a")));
    }

    [Fact]
    public void With_no_cage_kept_the_finder_keeps_its_own_skip()
    {
        Func<Fixture, bool> own = _ => false;

        Assert.Same(own, CageGuard.Skip(own, Id(1), new Dictionary<string, CharacterId>()));
        Assert.Null(CageGuard.Skip(null, Id(1), new Dictionary<string, CharacterId>()));
    }

    /// <summary>
    /// A cage of its own building.
    /// </summary>
    static Fixture Cage(string id) => new() { Id = id, Building = id, Kind = FixtureKind.Cage };

    /// <summary>
    /// A made-up character id.
    /// </summary>
    static CharacterId Id(int slot) => new(slot, 1);

    /// <summary>
    /// A character standing in the world.
    /// </summary>
    static CharacterId Spawn(World world, string name) => world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = name }, 0);
}
