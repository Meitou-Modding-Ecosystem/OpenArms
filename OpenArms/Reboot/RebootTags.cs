using System.Globalization;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Ai;

namespace OpenArms.Reboot;

/// <summary>
/// Each robot's reboot state as its character tag (saved with the character's lasting id): awake once its code was entered, or resting for
/// <see cref="RestHours"/> game hours after a wrong press, when it also drops into a recovery coma of <see cref="ComaSeconds"/>. The dialogue
/// conditions 5207 and 5208 read it.
/// </summary>
public static class RebootTags
{
    /// <summary>
    /// Game hours a panel rests after a wrong press.
    /// </summary>
    public const double RestHours = 4;

    /// <summary>
    /// Seconds of character time a robot lies knocked out after a wrong press.
    /// </summary>
    public const float ComaSeconds = 30;

    /// <summary>
    /// The tag of a robot that woke.
    /// </summary>
    public const string AwakeTag = "awake";

    /// <summary>
    /// The prefix of a resting robot's tag, followed by the game hour its rest ends.
    /// </summary>
    public const string RestingPrefix = "resting until ";

    /// <summary>
    /// The end of an attempt: the robot wakes, or its panel rests and it drops into its coma. Nothing for a robot already awake.
    /// </summary>
    public static void End(World world, string modId, CharacterId robot, bool woke)
    {
        if (IsAwake(world, modId, robot)) return;

        world.CharacterTags.Set(robot, modId, woke ? AwakeTag : Resting(world.GameHours + RestHours));
        if (!woke) Coma(world, robot);
    }

    /// <summary>
    /// Knocks the robot out for <see cref="ComaSeconds"/> (a longer running KO is kept); one that goes down stands still.
    /// </summary>
    public static void Coma(World world, CharacterId robot)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(robot, out int slot) || table.Cold(slot)?.Medical is not { } medical) return;

        bool wasDown = medical.Unconscious;
        medical.KnockOut(ComaSeconds);
        if (wasDown || !medical.Unconscious) return;

        TaskStart.Stand(table, slot);
        table.Next[slot].Velocity = Vector3.Zero;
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
