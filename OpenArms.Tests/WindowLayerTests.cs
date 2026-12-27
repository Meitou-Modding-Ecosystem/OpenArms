using Meitou.Game.Ui;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The mod's windows sit on the overlay's Popup layer (docs/open-arms.md "Overseer desk"), so a click on them goes to their own controls and not
/// to the HUD drawn under them.
/// </summary>
public sealed class WindowLayerTests
{
    [Fact]
    public void The_desk_and_prisoners_windows_are_drawn_on_the_popup_layer()
    {
        Assert.Equal(UiOverlayLayer.Popup, DeskWindow.WindowLayer);
        Assert.Equal(UiOverlayLayer.Popup, PrisonerWindow.WindowLayer);
    }
}
