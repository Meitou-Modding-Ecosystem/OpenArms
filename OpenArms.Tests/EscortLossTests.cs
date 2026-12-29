using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation.Ai;
using OpenArms.Captivity;

namespace OpenArms.Tests;

/// <summary>
/// A captive whose escort fell on the road, or who was hit in a fight beside it, keeps its standing (docs/open-arms.md "Escort lost").
/// </summary>
public sealed class EscortLossTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Taken_back_after_the_escort_fell_costs_no_standing(bool lost, bool disgraced) =>
        Assert.Equal(disgraced, CaptivitySystem.Disgraces(lost));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void A_captive_already_in_a_cell_when_its_escort_is_gone_is_caged_not_loose(bool imprisoned, bool recaged) =>
        Assert.Equal(recaged, CaptivitySystem.Recaged(imprisoned));

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void Only_an_aimed_hit_on_the_owners_people_counts_as_striking_them(bool intended, bool ownersPerson, bool strikes) =>
        Assert.Equal(strikes, CaptivitySystem.Strikes(intended, ownersPerson));

    [Theory]
    [InlineData(500, true)]
    [InlineData(1000, true)]
    [InlineData(56000, false)]
    public void A_captive_no_guard_can_carry_is_put_straight_in_only_near_its_cage(float apart, bool straightIn) =>
        Assert.Equal(straightIn, CaptivityCrew.PutsStraightIn(apart));

    [Theory]
    [InlineData(TaskType.FindCageAndPutIn, GoalDesireKind.Goal, 5, true)]
    [InlineData(TaskType.FindCageAndPutIn, GoalDesireKind.HeldScore, 5, true)]
    [InlineData(TaskType.FindCageAndPutIn, GoalDesireKind.Goal, 0, false)]
    [InlineData(TaskType.LootTheDead, GoalDesireKind.Goal, 5, false)]
    public void An_escort_on_the_road_is_kept_off_the_games_cage_finder(TaskType type, GoalDesireKind kind, float desire, bool asked) =>
        Assert.Equal(asked, CaptivitySystem.CageAsk(type, kind, desire));

    [Fact]
    public void Being_loose_by_the_escorts_fall_is_saved_and_an_older_save_reads_without_it()
    {
        var book = new CaptivityBook();
        book.Take(3, "slavers", 0).Lost = true;
        var stream = new MemoryStream();
        book.Write(stream);

        stream.Position = 0;
        var read = new CaptivityBook();
        read.Read(stream);
        Assert.True(read.Captives[3].Lost);

        var old = new CaptivityBook();
        old.Read(new MemoryStream(stream.ToArray()[..^1]));
        Assert.False(old.Captives[3].Lost);
    }

    [Fact]
    public void A_real_disgrace_clears_being_lost()
    {
        var captive = new CaptivityBook().Take(4, "slavers", 0);
        captive.Lost = true;
        CaptivityBook.Disgraced(captive);
        Assert.False(captive.Lost);
    }
}
