using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;

namespace OpenArms;

/// <summary>
/// Open Arms' dialogue conditions (README "Numbers"), each tested on the condition's subject (<c>who</c> 0: the prisoner itself).
/// </summary>
public static class PrisonerChecks
{
    /// <summary>
    /// The condition codes, inside the mod's block 5200-5299.
    /// </summary>
    public const int HoldsCuttingWeapon = 5200, HoldsBluntWeapon = 5201, Secured = 5202, Armed = 5203;

    /// <summary>
    /// Registers the conditions.
    /// </summary>
    public static void Register(ModContext context)
    {
        context.AddDialogueCondition(HoldsCuttingWeapon, check => check.Matches(Kind(Subject(check)) == WeaponKind.Cutting));
        context.AddDialogueCondition(HoldsBluntWeapon, check => check.Matches(Kind(Subject(check)) == WeaponKind.Blunt));
        context.AddDialogueCondition(Armed, check => check.Matches(Kind(Subject(check)) != WeaponKind.None));
        context.AddDialogueCondition(Secured, check => check.Matches(IsSecured(check.World, Subject(check))));
    }

    /// <summary>
    /// What a character's weapon mostly does.
    /// </summary>
    public enum WeaponKind
    {
        /// <summary>
        /// No weapon (or no character).
        /// </summary>
        None,

        /// <summary>
        /// A weapon whose cut multiplier is at least its blunt one: it hacks.
        /// </summary>
        Cutting,

        /// <summary>
        /// A weapon whose blunt multiplier is above its cut one: it clobbers.
        /// </summary>
        Blunt,
    }

    /// <summary>
    /// The kind of the character's weapon, the one the game's IM_UNARMED (DC 48) tests: its drawn weapon, else the one it would draw.
    /// </summary>
    public static WeaponKind Kind(CharacterCold? character) => KindOf(character?.Fighter is { IsAnimal: false } fighter ? fighter.Weapon : null);

    /// <summary>
    /// The kind of a weapon.
    /// </summary>
    public static WeaponKind KindOf(WeaponInstance? weapon)
    {
        if (weapon is null) return WeaponKind.None;

        return weapon.Stats.CutMultiplier >= weapon.Stats.BluntMultiplier ? WeaponKind.Cutting : WeaponKind.Blunt;
    }

    /// <summary>
    /// Imprisoned in a locked cell or on a locked prisoner pole, and wearing locked shackles: the state the recruitment conversation needs.
    /// </summary>
    public static bool IsSecured(World world, CharacterCold? character)
    {
        if (character is not { IsImprisoned: true, InWhat: { } holder }) return false;
        if (world.Fixtures.Find(holder)?.Lock is not { EffectivelyLocked: true }) return false;

        return LockSystem.WornShackles(character) is not null;
    }

    /// <summary>
    /// The condition's subject.
    /// </summary>
    static CharacterCold? Subject(DialogueCheck check) =>
        check.World.Characters.TryResolveNext(check.Subject, out int slot) ? check.World.Characters.Cold(slot) : null;
}
