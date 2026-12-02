using System.Globalization;
using Meitou.Simulation;

namespace OpenArms.Reboot;

/// <summary>
/// The end of an attempt at a robot's panel, sent by the interface (<see cref="RebootPanel"/>). Taken while paused too, as a conversation may be
/// open over a paused game.
/// </summary>
public sealed record RebootEnded(CharacterId Robot, bool Woke) : SimCommand, IPausedCommand;

/// <summary>
/// Keeps each robot's reboot state as its character tag (saved with the character's lasting id): awake once its code was entered, or resting for
/// <see cref="RestHours"/> game hours after a wrong press. The dialogue conditions 5207 and 5208 read it.
/// </summary>
public sealed class RebootSystem(string modId) : IPausedCommandHandler
{
    /// <summary>
    /// Game hours a panel rests after a wrong press.
    /// </summary>
    public const double RestHours = 4;

    /// <summary>
    /// The tag of a robot that woke.
    /// </summary>
    public const string AwakeTag = "awake";

    /// <summary>
    /// The prefix of a resting robot's tag, followed by the game hour its rest ends.
    /// </summary>
    public const string RestingPrefix = "resting until ";

    /// <summary>
    /// Applies the attempts that ended.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is not RebootEnded ended) continue;
            if (IsAwake(world, modId, ended.Robot)) continue;

            world.CharacterTags.Set(ended.Robot, modId, ended.Woke ? AwakeTag : Resting(world.GameHours + RestHours));
        }
    }

    /// <summary>
    /// The robot's code was entered.
    /// </summary>
    public static bool IsAwake(World world, string modId, CharacterId robot) => world.CharacterTags.Get(robot, modId) == AwakeTag;

    /// <summary>
    /// The robot's panel is resting after a wrong press.
    /// </summary>
    public static bool IsResting(World world, string modId, CharacterId robot) => RestEnds(world.CharacterTags.Get(robot, modId)) > world.GameHours;

    /// <summary>
    /// The tag of a rest that ends at <paramref name="hours"/>.
    /// </summary>
    public static string Resting(double hours) => RestingPrefix + hours.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>
    /// The game hour a resting tag's rest ends; minus infinity for any other tag or none.
    /// </summary>
    public static double RestEnds(string? tag)
    {
        if (tag is null || !tag.StartsWith(RestingPrefix, StringComparison.Ordinal)) return double.NegativeInfinity;

        var hours = tag[RestingPrefix.Length..];
        return double.TryParse(hours, NumberStyles.Float, CultureInfo.InvariantCulture, out double end) ? end : double.NegativeInfinity;
    }
}
