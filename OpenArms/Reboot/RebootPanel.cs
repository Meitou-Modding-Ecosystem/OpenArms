using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Reboot;

/// <summary>
/// The robot's panel in the conversation window (docs/open-arms.md "Robot reboot"). While a robot says one of its panel lines, the player gets
/// four replies, one per symbol; each showing of the line is a new attempt with a new code (<see cref="RebootPuzzle"/>). The code shows on the
/// notice line. The end of an attempt goes to the world as <see cref="RebootEnded"/>, and the conversation closes.
/// </summary>
public sealed class RebootPanel(string modId, OpenArmsSettings settings) : IUiExtension
{
    #region Attempts

    /// <summary>
    /// The attempt at the panel open now, and the robot it belongs to.
    /// </summary>
    (CharacterId Robot, RebootPuzzle Puzzle)? _attempt;

    /// <summary>
    /// The attempt open now (null: none), for the tests.
    /// </summary>
    public RebootPuzzle? Attempt => _attempt?.Puzzle;

    /// <summary>
    /// Attempts made this session, mixed into each new code's seed.
    /// </summary>
    int _attempts;

    /// <summary>
    /// Notices waiting for the next frame.
    /// </summary>
    readonly Queue<string> _notices = new();

    public string Id => modId;

    public void Register(UiRegistration registration) => registration.AddDialogueReplies(Replies);

    /// <summary>
    /// The notices waiting for the next frame, oldest first.
    /// </summary>
    public IReadOnlyCollection<string> Notices => _notices;

    /// <summary>
    /// Shows the waiting notices; called once a frame (<see cref="ModContext.AddFrame"/>).
    /// </summary>
    public void Frame(ModFrame frame)
    {
        while (_notices.TryDequeue(out var notice)) frame.Notify(notice);
    }

    /// <summary>
    /// The four symbol replies while a robot says a panel line, starting a new attempt; none otherwise.
    /// </summary>
    public IEnumerable<UiDialogueReply> Replies(UiDialogueContext context)
    {
        if (!Lines.RebootPanel.Contains(context.Conversation.Text) || context.Conversation.Npc.IsNone) return [];

        var puzzle = new RebootPuzzle(HashCode.Combine(context.Conversation.Npc, _attempts++, Environment.TickCount64), settings.CodeLength);
        _attempt = (context.Conversation.Npc, puzzle);
        _notices.Enqueue(Flash(puzzle));
        return [.. RebootPuzzle.Symbols.Select((name, i) => new UiDialogueReply(Lines.PressSymbol(name), () => Press(context, i)))];
    }

    /// <summary>
    /// A symbol pressed: on through the round, the next round, or the end of the attempt.
    /// </summary>
    void Press(UiDialogueContext context, int symbol)
    {
        if (_attempt is not { } attempt || attempt.Robot != context.Conversation.Npc || attempt.Puzzle.Over) return;

        switch (attempt.Puzzle.Press(symbol))
        {
            case PressResult.RoundDone:
                _notices.Enqueue(Flash(attempt.Puzzle));
                break;
            case PressResult.Solved:
                End(context, attempt.Robot, woke: true);
                break;
            case PressResult.Wrong:
                End(context, attempt.Robot, woke: false);
                break;
        }
    }

    /// <summary>
    /// Ends the attempt: the world learns the outcome, the player reads it, and the conversation closes.
    /// </summary>
    void End(UiDialogueContext context, CharacterId robot, bool woke)
    {
        _attempt = null;
        context.Enqueue(new RebootEnded(robot, woke) { Tick = context.Tick });
        _notices.Enqueue(woke ? Lines.RebootSolved : Lines.RebootFailed);
        context.Leave();
    }

    /// <summary>
    /// The notice that shows a round's code.
    /// </summary>
    static string Flash(RebootPuzzle puzzle) => Lines.PanelFlashes(puzzle.Round.Select(i => RebootPuzzle.Symbols[i]));

    #endregion
}
