using System.Reflection;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Carrying;

namespace OpenArms.Slavery;

/// <summary>
/// The player's characters can pick up the player's slaves, awake or not (docs/open-arms.md "Picking up slaves"): the game lets a player's
/// character lift only a body that is down or a standing friend. Two Harmony postfixes: one on the game's standing-friend check, which every lift by
/// a player's character asks (the Pick Up order and the lift's approach each tick), and one adding Pick Up to the context menu of a standing slave.
/// </summary>
public static class SlaveLifts
{
    #region Patches

    /// <summary>
    /// The carry system's private check of a standing stranger the player's carrier may lift (<c>CarrySystem.AwakeFriend(World, int, int)</c>).
    /// Over 100 bytes of IL, so the JIT never inlines it into its callers and the postfix always runs.
    /// </summary>
    public const string FriendCheck = "AwakeFriend";

    /// <summary>
    /// The context menu's verbs for a standing character (<c>ContextMenuWindow.StandingVerbs(List, CharacterSnapshot, IReadOnlyList)</c>).
    /// </summary>
    public const string MenuType = "Meitou.Game.Ui.ContextMenuWindow", MenuVerbs = "StandingVerbs";

    /// <summary>
    /// The menu row's caption, the game's own.
    /// </summary>
    public const string PickUp = "Pick Up";

    /// <summary>
    /// The player's slaves after the last look, for the menu; empty before the first world.
    /// </summary>
    static Func<IReadOnlySet<CharacterId>> s_slaves = () => new HashSet<CharacterId>();

    /// <summary>
    /// Queues the menu's order for the running world.
    /// </summary>
    static Action<SimCommand> s_enqueue = _ => { };

    /// <summary>
    /// The running world's tick, for the menu's order.
    /// </summary>
    static Func<long> s_tick = () => 0;

    /// <summary>
    /// Patches the lift check and the menu; logs each one whose target the running game lacks (a renamed method), which then does nothing.
    /// </summary>
    public static void Register(ModContext context, Func<IReadOnlySet<CharacterId>> slaves)
    {
        s_slaves = slaves;
        s_enqueue = context.Enqueue;
        s_tick = () => context.Tick;

        Patch(context, FriendTarget(), nameof(FriendPostfix), "slaves are picked up only when down");
        Patch(context, MenuTarget(), nameof(MenuPostfix), "a standing slave's menu has no Pick Up");
    }

    /// <summary>
    /// The lift check to patch; null when the running game has none of that shape.
    /// </summary>
    public static MethodInfo? FriendTarget() =>
        AccessTools.Method(typeof(CarrySystem), FriendCheck, [typeof(World), typeof(int), typeof(int)]) is { ReturnType: var r } m && r == typeof(bool)
            ? m
            : null;

    /// <summary>
    /// The menu method to patch; null when the running game has none of that shape.
    /// </summary>
    public static MethodInfo? MenuTarget() =>
        typeof(ModContext).Assembly.GetType(MenuType) is { } menu
            ? AccessTools.Method(menu, MenuVerbs, [typeof(List<(string, Action)>), typeof(CharacterSnapshot), typeof(IReadOnlyList<CharacterId>)])
            : null;

    /// <summary>
    /// Adds <paramref name="postfix"/> to <paramref name="target"/>, or logs what is missing.
    /// </summary>
    static void Patch(ModContext context, MethodInfo? target, string postfix, string without)
    {
        if (target is null)
        {
            context.Log("lift patch target missing in this game: " + without);
            return;
        }

        context.Harmony.Patch(target, postfix: new HarmonyMethod(typeof(SlaveLifts), postfix));
    }

    // Harmony binds a postfix's parameters by these names: __0 for the original's first, __result for its answer.
#pragma warning disable IDE1006

    /// <summary>
    /// The lift check's postfix: a lift the game allows stays allowed; besides, a player's character may lift a slave of the player's.
    /// </summary>
    static void FriendPostfix(World __0, int __1, int __2, ref bool __result) => __result = Allows(__0, __1, __2, __result);

    /// <summary>
    /// The menu's postfix: Pick Up on a standing slave of the player's that is free to lift, where the menu has none.
    /// </summary>
    static void MenuPostfix(List<(string, Action)> __0, CharacterSnapshot __1)
    {
        if (!Offers(s_slaves().Contains(__1.Id), __1.Prison is null, __1.CarriedBy.IsNone, __1.Carrying.IsNone, __0.Any(v => v.Item1 == PickUp))) return;

        var id = __1.Id;
        __0.Add((PickUp, () => s_enqueue(new PickUpOrder([], id) { Tick = s_tick() })));
    }

#pragma warning restore IDE1006

    #endregion

    #region Rules

    /// <summary>
    /// The lift check's answer: a lift the game allows stays allowed; besides, one of the player's characters may lift a slave of the player's.
    /// </summary>
    public static bool Allows(World world, int carrier, int body, bool liftable) => liftable || Lifts(world, carrier, body);

    /// <summary>
    /// Whether the menu adds Pick Up: on the player's slave, not caged, not carried and carrying no one, where the menu has none.
    /// </summary>
    public static bool Offers(bool slave, bool uncaged, bool notCarried, bool carriesNobody, bool hasPickUp) =>
        slave && uncaged && notCarried && carriesNobody && !hasPickUp;

    /// <summary>
    /// Whether the character in <paramref name="carrier"/> is one of the player's and the one in <paramref name="body"/> a slave of the carrier's
    /// own faction that is free to lift: not caged, not carried and carrying no one. Another clan's slave in a shared game is not its to lift.
    /// </summary>
    static bool Lifts(World world, int carrier, int body)
    {
        var table = world.Characters;
        if (table.Cold(carrier) is not { IsPlayer: true } lifter || table.Cold(body) is not { } slave) return false;

        return Free(slave) && CaptiveSystem.BondOf(world, slave) == Bond.OwnedByPlayer && slave.SlaveOwner == lifter.Faction;
    }

    /// <summary>
    /// Whether a character is free to lift: not caged, not carried and carrying no one.
    /// </summary>
    public static bool Free(CharacterCold c) => !c.IsImprisoned && c.CarriedBy.IsNone && c.Carrying.IsNone;

    #endregion
}
