using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Carrying;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The guard on the player's captives against NPC looting with the Execution mod (docs/open-arms.md "Execution"): which captives it guards,
/// which desires it looks at and how near a looter must be.
/// </summary>
public sealed class CaptiveLootGuardTests
{
    [Theory]
    [InlineData(true, true, true, true, true)]
    [InlineData(false, true, true, true, false)]
    [InlineData(true, false, true, true, false)]
    [InlineData(true, true, false, true, false)]
    [InlineData(true, true, true, false, false)]
    public void Only_a_downed_captive_in_a_played_factions_cage_with_a_death_item_is_guarded(bool imprisoned, bool down, bool playedOwner,
        bool deathItem, bool guarded)
    {
        Assert.Equal(guarded, CaptiveLootGuard.Guards(imprisoned, down, playedOwner, deathItem));
    }

    [Theory]
    [InlineData(TaskType.LootTheDead, GoalDesireKind.Goal, 1f, true)]
    [InlineData(TaskType.LootTheDead, GoalDesireKind.HeldScore, 0.5f, true)]
    [InlineData(TaskType.LootTheDead, GoalDesireKind.Goal, 0f, false)]
    [InlineData(TaskType.LootTheDead, GoalDesireKind.PlanStep, 1f, false)]
    [InlineData(TaskType.NotBeUnarmed, GoalDesireKind.Goal, 2f, false)]
    [InlineData(TaskType.Pickup, GoalDesireKind.PlanStep, 1f, false)]
    public void Only_the_looting_goal_is_filtered_and_only_while_it_is_wanted(TaskType type, GoalDesireKind kind, float desire, bool asked)
    {
        Assert.Equal(asked, CaptiveLootGuard.Asked(type, kind, desire));
    }

    [Fact]
    public void A_looter_is_kept_off_within_the_finders_range_in_3D_bound_included()
    {
        var captive = new Vector3(100, 50, 100);
        float range = CarrySystem.ScavengeRange;

        Assert.True(CaptiveLootGuard.Blocks(captive + new Vector3(range, 0, 0), captive));
        Assert.True(CaptiveLootGuard.Blocks(captive + new Vector3(0, 30, 60), captive));
        Assert.False(CaptiveLootGuard.Blocks(captive + new Vector3(range, 1, 0), captive));
        Assert.False(CaptiveLootGuard.Blocks(captive + new Vector3(80, 0, 80), captive));
    }
}
