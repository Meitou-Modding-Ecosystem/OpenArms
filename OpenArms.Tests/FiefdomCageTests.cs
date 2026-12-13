using Meitou.Simulation;
using OpenArms.Overseeing;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Fiefdom leaves the cages and poles desks run alone (docs/open-arms.md "Overseer desk"): Open Arms gives its cage filter one function that reads
/// the desks live, and the cage picker shows a cage no desk runs as Fiefdom's.
/// </summary>
public sealed class FiefdomCageTests
{
    #region Filter

    [Fact]
    public void Fiefdom_may_use_a_cage_only_while_no_desk_runs_it()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "cage");
        StubApi.Fresh();

        Assert.True(FiefdomCages.Register(typeof(StubApi), () => board.Run()));

        Assert.Equal(FiefdomCages.Id, StubApi.Id);
        Assert.False(StubApi.Allows!(null!, "cage"));
        Assert.True(StubApi.Allows!(null!, "other"));

        board.RemovePen("north", "cage");
        Assert.True(StubApi.Allows!(null!, "cage"));

        board.AddPen("south", "other");
        Assert.False(StubApi.Allows!(null!, "other"));
    }

    [Fact]
    public void A_Fiefdom_without_the_cage_filter_is_left_alone()
    {
        Assert.False(FiefdomCages.Register(null, () => new HashSet<string>()));
        Assert.False(FiefdomCages.Register(typeof(OldApi), () => new HashSet<string>()));
    }

    [Fact]
    public void Every_cage_and_pole_on_any_desk_is_run()
    {
        var board = new OverseerBoard();
        board.AddPen("north", "a");
        board.AddPen("north", "pole");
        board.AddPen("south", "b");
        board.RemovePen("south", "b");

        Assert.Equal(["a", "pole"], board.Run().Order());
    }

    /// <summary>
    /// Fiefdom's API as its next release has it: the filter it was handed.
    /// </summary>
    static class StubApi
    {
        public static string? Id;

        public static Func<World, string, bool>? Allows;

        public static void Fresh()
        {
            Id = null;
            Allows = null;
        }

        public static void RegisterCageFilter(string id, Func<World, string, bool> allows)
        {
            Id = id;
            Allows = allows;
        }
    }

    /// <summary>
    /// Fiefdom's API before the cage filter.
    /// </summary>
    static class OldApi
    {
        public static bool RegisterJobKind(object kind) => kind is not null;
    }

    #endregion

    #region Picker

    [Fact]
    public void With_Fiefdom_loaded_a_cage_no_desk_runs_is_controlled_by_Fiefdom()
    {
        Assert.Equal("[ ] Cage, empty, controlled by Fiefdom", DeskWindow.CageCaption(new("c", "Cage", "", "", false), fiefdom: true));
        Assert.Equal("[ ] Cage, empty, on South desk", DeskWindow.CageCaption(new("c", "Cage", "", "South desk", false), fiefdom: true));
        Assert.Equal("[x] Cage, empty, on this desk", DeskWindow.CageCaption(new("c", "Cage", "", "Desk", true), fiefdom: true));
        Assert.Contains("from Fiefdom's guards", DeskWindow.CageTip(new("c", "Cage", "", "", false), fiefdom: true));
        Assert.Contains("Fiefdom's guards may use it", DeskWindow.CageTip(new("c", "Cage", "", "Desk", true), fiefdom: true));
    }

    #endregion
}
