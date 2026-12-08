using System.Reflection;
using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Slavery;

/// <summary>
/// The player's characters can pick up the player's slaves, awake or not (docs/open-arms.md "Picking up slaves"): the game lets a player's
/// character lift only a body that is down or a standing friend. Registered through the engine's lift filter where the running game has it.
/// </summary>
public static class SlaveLifts
{
    /// <summary>
    /// The lift filter hook (<c>ModContext.AddLiftFilter</c>), newer than the engine this mod builds against.
    /// </summary>
    const string Hook = "AddLiftFilter";

    /// <summary>
    /// Registers <see cref="Allows"/> where the running game has the lift filter (found by reflection); false without it.
    /// </summary>
    public static bool Register(ModContext context)
    {
        var hook = typeof(ModContext).GetMethod(Hook, BindingFlags.Public | BindingFlags.Instance);
        if (hook?.GetParameters() is not [{ ParameterType: var type }] || !typeof(Delegate).IsAssignableFrom(type)) return false;

        var filter = Delegate.CreateDelegate(type, typeof(SlaveLifts).GetMethod(nameof(Allows))!);
        hook.Invoke(context, [filter]);
        return true;
    }

    /// <summary>
    /// The filter: a lift the game allows stays allowed; besides, one of the player's characters may lift a slave of the player's.
    /// </summary>
    public static bool Allows(World world, int carrier, int body, bool liftable) => liftable || Lifts(world, carrier, body);

    /// <summary>
    /// Whether the character in <paramref name="carrier"/> is one of the player's and the one in <paramref name="body"/> a slave of the player's
    /// that is free to lift: not caged, not carried and carrying no one.
    /// </summary>
    static bool Lifts(World world, int carrier, int body)
    {
        var table = world.Characters;
        if (table.Cold(carrier) is not { IsPlayer: true } || table.Cold(body) is not { } slave) return false;

        return Free(slave) && CaptiveSystem.BondOf(world, slave) == Bond.OwnedByPlayer;
    }

    /// <summary>
    /// Whether a character is free to lift: not caged, not carried and carrying no one.
    /// </summary>
    public static bool Free(CharacterCold c) => !c.IsImprisoned && c.CarriedBy.IsNone && c.Carrying.IsNone;
}
