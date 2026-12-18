using System.Collections.Concurrent;
using GutenStructure.Localisation;
using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Reboot;

/// <summary>
/// The attempts at robots' panels, run by the robot panel's dialogue lines (docs/open-arms.md "Robot reboot"): the player's reply that opens the
/// panel draws a new code, each symbol reply presses one, and the robot's next line is picked by what that press did. The robot says the code
/// itself through <see cref="CodeToken"/>. Attempts live only while the game runs; a robot's outcome is its tag (<see cref="RebootTags"/>).
/// </summary>
public sealed class RebootAttempts(string modId, Func<int> codeLength)
{
    #region Attempts

    /// <summary>
    /// The dialogue codes, inside the mod's block 5200-5299: the effects that open a panel, press a symbol (the value) and end an attempt (value 1:
    /// the robot woke, 0: a wrong press), and the condition that compares the last press's <see cref="PressResult"/> with the value.
    /// </summary>
    public const int Open = 5234, Press = 5235, Pressed = 5236, End = 5237;

    /// <summary>
    /// The token a robot's line shows the code to enter with: the symbols of the round, in capitals.
    /// </summary>
    public const string CodeToken = "OPENARMS_CODE";

    /// <summary>
    /// The attempt open at each robot's panel, and what its last press did.
    /// </summary>
    readonly Dictionary<CharacterId, (RebootPuzzle Puzzle, PressResult Last)> _open = [];

    /// <summary>
    /// The code each robot shows now, by lasting id, for <see cref="Token"/> (asked on any thread).
    /// </summary>
    readonly ConcurrentDictionary<ulong, string> _shown = new();

    /// <summary>
    /// Attempts opened this session, mixed into each new code's seed.
    /// </summary>
    int _attempts;

    /// <summary>
    /// Registers the dialogue codes.
    /// </summary>
    public void Register(ModContext context)
    {
        foreach (var (code, effect) in Effects()) context.AddDialogueEffect(code, effect);
        foreach (var (code, condition) in Conditions()) context.AddDialogueCondition(code, condition);
    }

    /// <summary>
    /// The dialogue effects by code.
    /// </summary>
    public IEnumerable<(int Code, DialogueEffectHandler Effect)> Effects() =>
    [
        (Open, act => Begin(act.World, act.Speaker)),
        (Press, act => Enter(act.World, act.Speaker, act.Effect.Value)),
        (End, act => Finish(act.World, act.Speaker, act.Effect.Value > 0)),
    ];

    /// <summary>
    /// The dialogue conditions by code.
    /// </summary>
    public IEnumerable<(int Code, DialogueConditionHandler Condition)> Conditions() =>
        [(Pressed, check => check.Compare((int)LastOf(check.Subject)))];

    /// <summary>
    /// The robot's panel opens with a new code; it shows the first round.
    /// </summary>
    public void Begin(World world, CharacterId robot)
    {
        int seed = unchecked((int)world.Tick * 397 ^ robot.Slot * 31 ^ robot.Generation ^ _attempts++ * 7919);
        var puzzle = new RebootPuzzle(seed, codeLength());
        _open[robot] = (puzzle, PressResult.Next);
        Show(world, robot, puzzle);
    }

    /// <summary>
    /// A symbol pressed on the robot's panel: on through the round, the next round (shown), the whole code, or a wrong press. A press with no
    /// attempt open is wrong.
    /// </summary>
    public void Enter(World world, CharacterId robot, int symbol)
    {
        if (!_open.TryGetValue(robot, out var attempt))
        {
            _open[robot] = (new RebootPuzzle(0, RebootPuzzle.FirstRound), PressResult.Wrong);
            return;
        }

        var result = attempt.Puzzle.Press(symbol);
        _open[robot] = (attempt.Puzzle, result);
        if (result == PressResult.RoundDone) Show(world, robot, attempt.Puzzle);
    }

    /// <summary>
    /// What the last press on the robot's panel did; <see cref="PressResult.Wrong"/> with no attempt open.
    /// </summary>
    public PressResult LastOf(CharacterId robot) => _open.TryGetValue(robot, out var attempt) ? attempt.Last : PressResult.Wrong;

    /// <summary>
    /// The attempt ends, said by the robot's last line: it wakes, or its panel rests and it drops into its coma (<see cref="RebootTags.End"/>).
    /// </summary>
    public void Finish(World world, CharacterId robot, bool woke)
    {
        _open.Remove(robot);
        if (LastingOf(world, robot) is { } lasting) _shown.TryRemove(lasting, out _);
        RebootTags.End(world, modId, robot, woke);
    }

    /// <summary>
    /// The text of <see cref="CodeToken"/> for the robot <paramref name="speaker"/> (its lasting id); null for any other token.
    /// </summary>
    public string? Token(string token, ulong speaker)
    {
        if (token != CodeToken) return null;

        return _shown.TryGetValue(speaker, out var code) ? code : "";
    }

    /// <summary>
    /// The symbols of a round as the robot says them.
    /// </summary>
    public static string Spoken(IEnumerable<int> round) => string.Join(", ", round.Select(i => ModText.Get(RebootPuzzle.Symbols[i]).ToUpperInvariant()));

    /// <summary>
    /// Publishes the round the robot shows now.
    /// </summary>
    void Show(World world, CharacterId robot, RebootPuzzle puzzle)
    {
        if (!world.Characters.TryResolveNext(robot, out _)) return;

        _shown[world.LastingIds.GetOrGive(robot).Value] = Spoken(puzzle.Round);
    }

    /// <summary>
    /// The robot's lasting id; null for none.
    /// </summary>
    static ulong? LastingOf(World world, CharacterId robot) =>
        world.Characters.TryResolveNext(robot, out int slot) && world.Characters.Cold(slot) is { LastingId.IsNone: false } cold
            ? cold.LastingId.Value
            : null;

    #endregion
}
