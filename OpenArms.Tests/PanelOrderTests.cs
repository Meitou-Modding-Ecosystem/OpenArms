using Meitou.Game.Ui;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// <see cref="PanelOrder.At"/> (docs/open-arms.md "Panel order"): sets a button's priority where the engine has one, and leaves a button alone
/// where it has none.
/// </summary>
public sealed class PanelOrderTests
{
    /// <summary>
    /// A button type with the engine's priority property, as a Meitou that orders the panel has it.
    /// </summary>
    sealed record WithPriority(string Caption)
    {
        public int Priority { get; init; }
    }

    [Fact]
    public void Sets_the_priority_where_the_type_has_one()
    {
        var button = new WithPriority("Manage overseer desk").At(PanelOrder.Own);

        Assert.Equal(PanelOrder.Own, button.Priority);
    }

    [Fact]
    public void Returns_the_same_button_on_any_engine()
    {
        var button = new UiBuildingAction(DeskUi.AssignCaption, null, () => { });

        Assert.Same(button, button.At(PanelOrder.Own));
    }
}
