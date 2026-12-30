using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The thank-you window opens once for each player, after the What's new windows (docs/open-arms.md "Thank you").
/// </summary>
public sealed class ThanksWindowTests
{
    /// <summary>
    /// A window over local state: whether it was seen, whether a world is ready, whether What's new waits, and the shared slot.
    /// </summary>
    sealed class Rig
    {
        public bool Seen, Ready = true, Waiting;
        public string? Slot;
        public ThanksWindow Window { get; }

        public Rig() => Window = new ThanksWindow(() => Seen, () => Seen = true, () => Ready, () => Waiting, (() => Slot, s => Slot = s));
    }

    [Fact]
    public void It_opens_once_a_world_is_ready_and_never_again_after_closing()
    {
        var rig = new Rig { Ready = false };

        rig.Window.Decide();
        Assert.False(rig.Window.IsOpen);

        rig.Ready = true;
        rig.Window.Decide();
        Assert.True(rig.Window.IsOpen);
        Assert.Equal(ThanksWindow.SlotName, rig.Slot);

        rig.Window.Close();
        rig.Window.Decide();
        Assert.True(rig.Seen);
        Assert.False(rig.Window.IsOpen);
        Assert.Null(rig.Slot);
    }

    [Fact]
    public void It_waits_for_the_whats_new_windows()
    {
        var rig = new Rig { Waiting = true };

        rig.Window.Decide();
        Assert.False(rig.Window.IsOpen);

        rig.Waiting = false;
        rig.Slot = "other.mod";
        rig.Window.Decide();
        Assert.False(rig.Window.IsOpen);

        rig.Slot = null;
        rig.Window.Decide();
        Assert.True(rig.Window.IsOpen);
    }

    [Fact]
    public void A_player_who_closed_it_before_never_sees_it()
    {
        var rig = new Rig { Seen = true };

        rig.Window.Decide();

        Assert.False(rig.Window.IsOpen);
        Assert.Null(rig.Slot);
    }

    [Fact]
    public void Its_text_has_no_dashes_or_semicolons()
    {
        string[] texts = [ThanksWindow.Title, .. ThanksWindow.Paragraphs, ThanksWindow.OpenText, ThanksWindow.CloseText];

        Assert.All(texts, text => Assert.DoesNotContain(text, c => c is '-' or ';' or '\u2013' or '\u2014'));
    }
}
