using GutenStructure.Localisation;

namespace OpenArms.Reboot;

/// <summary>
/// One attempt at a robot's panel (docs/open-arms.md "Robot reboot"): a random code of four symbols, shown a few at a time. Each round the
/// panel shows the code so far and the player repeats it; a round adds one symbol, until the whole code is entered. One wrong press ends it.
/// </summary>
public sealed class RebootPuzzle
{
    #region Puzzle

    /// <summary>
    /// The four symbols, as the replies and the panel name them.
    /// </summary>
    public static readonly string[] Symbols = [ModText.Mark("triangle"), ModText.Mark("circle"), ModText.Mark("square"), ModText.Mark("diamond")];

    /// <summary>
    /// The symbols shown in the first round.
    /// </summary>
    public const int FirstRound = 3;

    /// <summary>
    /// The whole code, as symbol indexes.
    /// </summary>
    readonly int[] _code;

    /// <summary>
    /// A new attempt with a code of <paramref name="length"/> symbols (at least <see cref="FirstRound"/>) drawn from <paramref name="seed"/>.
    /// </summary>
    public RebootPuzzle(int seed, int length)
    {
        var random = new Random(seed);
        _code = [.. Enumerable.Range(0, Math.Max(length, FirstRound)).Select(_ => random.Next(Symbols.Length))];
        Shown = FirstRound;
    }

    /// <summary>
    /// How many symbols the current round shows and asks for.
    /// </summary>
    public int Shown { get; private set; }

    /// <summary>
    /// How many of this round's symbols are entered.
    /// </summary>
    public int Entered { get; private set; }

    /// <summary>
    /// The code's length.
    /// </summary>
    public int Length => _code.Length;

    /// <summary>
    /// The attempt is over, solved or failed.
    /// </summary>
    public bool Over { get; private set; }

    /// <summary>
    /// What this round shows, as symbol indexes.
    /// </summary>
    public IReadOnlyList<int> Round => _code[..Shown];

    /// <summary>
    /// The player presses a symbol.
    /// </summary>
    public PressResult Press(int symbol)
    {
        if (Over) return PressResult.Wrong;

        if (symbol != _code[Entered])
        {
            Over = true;
            return PressResult.Wrong;
        }

        Entered++;
        if (Entered < Shown) return PressResult.Next;
        if (Shown == _code.Length)
        {
            Over = true;
            return PressResult.Solved;
        }

        Shown++;
        Entered = 0;
        return PressResult.RoundDone;
    }

    #endregion
}

/// <summary>
/// What a press did.
/// </summary>
public enum PressResult
{
    /// <summary>
    /// Right; the round goes on.
    /// </summary>
    Next,

    /// <summary>
    /// Right, and the round is done: the next shows one symbol more.
    /// </summary>
    RoundDone,

    /// <summary>
    /// Right, and the whole code is in: the robot wakes.
    /// </summary>
    Solved,

    /// <summary>
    /// Wrong: the panel restarts and rests.
    /// </summary>
    Wrong,
}
