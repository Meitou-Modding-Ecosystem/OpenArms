using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;

namespace OpenArms.Overseeing;

/// <summary>
/// Keeps a pen's cage for its slave while it is out (<see cref="Reservations"/>) against the game's own caging, whoever orders it: the player's Put
/// in, a town guard of another mod's, an arrest or a kidnapping (docs/open-arms.md "Overseer desk"). Three Harmony patches on the engine: the cage
/// finder every caging asks leaves such a cage out, the Put in order's named cage is refused, and the caging itself fails on one, for a mod that
/// picks a cage and puts its captive in directly. The pen's own slave still goes in.
/// </summary>
public static class CageGuard
{
    #region Patches

    /// <summary>
    /// The engine's caging, which every way into a cage ends in: the private <c>FixtureRegistry.Imprison(World, CharacterId, Fixture, float,
    /// CharacterId?, bool, bool)</c> the public one forwards to (<c>(..., CharacterId?, bool)</c> before Meitou 0.35.0).
    /// </summary>
    public const string Caging = "Imprison";

    /// <summary>
    /// The engine's cage finder (<c>FixtureRegistry.FindCage</c>), asked by Put in without a named cage, arrests, town errands and kidnappings.
    /// </summary>
    public const string Finder = "FindCage";

    /// <summary>
    /// The cage finder's body in newer games (<c>FixtureRegistry.FindCageAmong</c>, internal): <c>FindCage</c> forwards to it, too small then to
    /// be sure of a patch, and town duties call it directly.
    /// </summary>
    public const string FinderAmong = "FindCageAmong";

    /// <summary>
    /// The Put in order's check of the cage it names (<c>ArrestSystem.ChosenCage(World, string, CharacterId)</c>).
    /// </summary>
    public const string Chosen = "ChosenCage";

    /// <summary>
    /// The cages kept now, each with the slave it is kept for; empty before the first world.
    /// </summary>
    static Func<IReadOnlyDictionary<string, CharacterId>> s_kept = () => new Dictionary<string, CharacterId>();

    /// <summary>
    /// Patches the caging, the finder and the named cage; logs each one whose target the running game lacks, which then guards nothing.
    /// </summary>
    public static void Register(ModContext context, Func<IReadOnlyDictionary<string, CharacterId>> kept)
    {
        Keep(kept);

        Patch(context, CagingTarget(), new HarmonyMethod(typeof(CageGuard), nameof(CagingPrefix)), null, "a mod's own caging");
        Patch(context, FinderTarget(), FinderPatch(), null, "the nearest free cage");
        Patch(context, ChosenTarget(), null, new HarmonyMethod(typeof(CageGuard), nameof(ChosenPostfix)), "Put in on a named cage");
    }

    /// <summary>
    /// Sets where the patches read the kept cages from.
    /// </summary>
    internal static void Keep(Func<IReadOnlyDictionary<string, CharacterId>> kept) => s_kept = kept;

    /// <summary>
    /// The caging to patch: the newer shape with its put-in flag (Meitou 0.35.0) where the running game has it, else the older one; null when it has
    /// neither. The prisoner and the cage, all the prefix reads, are the second and third argument of both.
    /// </summary>
    public static MethodInfo? CagingTarget() => CagingWith([typeof(bool), typeof(bool)]) ?? CagingWith([typeof(bool)]);

    /// <summary>
    /// The caging whose parameters after the carrier are <paramref name="flags"/>, or null.
    /// </summary>
    static MethodInfo? CagingWith(Type[] flags) => Shaped(AccessTools.Method(typeof(FixtureRegistry), Caging,
        [typeof(World), typeof(CharacterId), typeof(Fixture), typeof(float), typeof(CharacterId?), .. flags]), typeof(bool));

    /// <summary>
    /// The cage finder to patch: <see cref="FinderAmong"/> where the running game has it, else <see cref="Finder"/>; null when it has neither of
    /// that shape.
    /// </summary>
    public static MethodInfo? FinderTarget() => AmongTarget() ?? FindTarget();

    /// <summary>
    /// The prefix for <see cref="FinderTarget"/>: the filter is the fifth argument of <see cref="Finder"/> and the sixth of
    /// <see cref="FinderAmong"/>.
    /// </summary>
    public static HarmonyMethod FinderPatch() =>
        new(typeof(CageGuard), AmongTarget() is null ? nameof(FinderPrefix) : nameof(AmongPrefix));

    /// <summary>
    /// <see cref="Finder"/>, or null.
    /// </summary>
    static MethodInfo? FindTarget() => Shaped(AccessTools.Method(typeof(FixtureRegistry), Finder,
        [typeof(World), typeof(CharacterCold), typeof(Vector3), typeof(string), typeof(Func<Fixture, bool>), typeof(bool)]), typeof(Fixture));

    /// <summary>
    /// <see cref="FinderAmong"/>, or null: its fifth parameter is the towns whose cages it weighs (<c>PopulationData</c>, Meitou 0.43) or, in
    /// older games, a cage filter. The skip filter is the sixth in both.
    /// </summary>
    static MethodInfo? AmongTarget() => AmongShaped(typeof(PopulationData)) ?? AmongShaped(typeof(Func<Fixture, bool>));

    /// <summary>
    /// <see cref="FinderAmong"/> with <paramref name="fifth"/> as its fifth parameter, or null.
    /// </summary>
    static MethodInfo? AmongShaped(Type fifth) => Shaped(AccessTools.Method(typeof(FixtureRegistry), FinderAmong,
        [typeof(World), typeof(CharacterCold), typeof(Vector3), typeof(string), fifth, typeof(Func<Fixture, bool>), typeof(bool)]),
        typeof(Fixture));

    /// <summary>
    /// The named cage check to patch; null when the running game has none of that shape.
    /// </summary>
    public static MethodInfo? ChosenTarget() =>
        Shaped(AccessTools.Method(typeof(ArrestSystem), Chosen, [typeof(World), typeof(string), typeof(CharacterId)]), typeof(Fixture));

    /// <summary>
    /// <paramref name="method"/> when it answers <paramref name="returns"/>, else null.
    /// </summary>
    static MethodInfo? Shaped(MethodInfo? method, Type returns) => method?.ReturnType == returns ? method : null;

    /// <summary>
    /// Adds the prefix or postfix to <paramref name="target"/>, or logs what is missing.
    /// </summary>
    static void Patch(ModContext context, MethodInfo? target, HarmonyMethod? prefix, HarmonyMethod? postfix, string unguarded)
    {
        if (target is null)
        {
            context.Log("cage guard target missing in this game: " + unguarded + " may fill a cage kept for a slave who is out");
            return;
        }

        context.Harmony.Patch(target, prefix: prefix, postfix: postfix);
    }

    // Harmony binds a patch's parameters by these names: __0 for the original's first, __result for its answer.
#pragma warning disable IDE1006

    /// <summary>
    /// The caging's prefix: a cage kept for another slave takes nobody, and the caging answers false as for a taken cage.
    /// </summary>
    static bool CagingPrefix(CharacterId __1, Fixture __2, ref bool __result)
    {
        if (!Reservations.Refuses(s_kept(), __2.Id, __1)) return true;

        __result = false;
        return false;
    }

    /// <summary>
    /// The finder's prefix: it also leaves out the cages kept for a slave other than the one the carrier carries.
    /// </summary>
    static void FinderPrefix(CharacterCold __1, ref Func<Fixture, bool>? __4) => __4 = Skip(__4, __1.Carrying, s_kept());

    /// <summary>
    /// <see cref="FinderPrefix"/> for <see cref="FinderAmong"/>, whose skip filter is its sixth argument.
    /// </summary>
    static void AmongPrefix(CharacterCold __1, ref Func<Fixture, bool>? __5) => __5 = Skip(__5, __1.Carrying, s_kept());

    /// <summary>
    /// The named cage's postfix: a cage kept for a slave other than the one the carrier carries is no cage to go to.
    /// </summary>
    static void ChosenPostfix(World __0, CharacterId __2, ref Fixture? __result)
    {
        if (__result is { } cage && Reservations.Refuses(s_kept(), cage.Id, CarriedBy(__0, __2))) __result = null;
    }

#pragma warning restore IDE1006

    #endregion

    #region Rules

    /// <summary>
    /// The finder's skip with the kept cages added: those kept for a slave other than <paramref name="body"/>. The finder's own skip unchanged when
    /// no cage is kept.
    /// </summary>
    public static Func<Fixture, bool>? Skip(Func<Fixture, bool>? skip, CharacterId body, IReadOnlyDictionary<string, CharacterId> kept)
    {
        if (kept.Count == 0) return skip;

        return f => skip?.Invoke(f) == true || Reservations.Refuses(kept, f.Id, body);
    }

    /// <summary>
    /// The body <paramref name="carrier"/> carries, or none.
    /// </summary>
    static CharacterId CarriedBy(World world, CharacterId carrier) =>
        world.Characters.TryResolveNext(carrier, out int slot) && world.Characters.Cold(slot) is { } c ? c.Carrying : CharacterId.None;

    #endregion
}
