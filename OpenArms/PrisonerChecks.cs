using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;
using OpenArms.Reboot;

namespace OpenArms;

/// <summary>
/// Open Arms' dialogue conditions (README "Numbers"), each tested on the condition's subject (<c>who</c> 0: the prisoner itself).
/// </summary>
public static class PrisonerChecks
{
    /// <summary>
    /// The condition codes, inside the mod's block 5200-5299.
    /// </summary>
    public const int HoldsCuttingWeapon = 5200, HoldsBluntWeapon = 5201, Secured = 5202, Armed = 5203, CategoryIs = 5204, OpenArmsSpeaks = 5205,
        RecruitPrisonersSpeaks = 5206, Rebooted = 5207, PanelResting = 5208,
        RaidManIs = 5241;

    /// <summary>
    /// Registers the conditions.
    /// </summary>
    public static void Register(ModContext context, OpenArmsSettings settings, Classifier classifier)
    {
        context.AddDialogueCondition(HoldsCuttingWeapon, check => check.Matches(Kind(Subject(check)) == WeaponKind.Cutting));
        context.AddDialogueCondition(HoldsBluntWeapon, check => check.Matches(Kind(Subject(check)) == WeaponKind.Blunt));
        context.AddDialogueCondition(Armed, check => check.Matches(Kind(Subject(check)) != WeaponKind.None));
        context.AddDialogueCondition(Secured, check => check.Matches(IsSecured(check.World, Subject(check))));
        context.AddDialogueCondition(CategoryIs, check => check.Compare((int)CategoryOf(check, classifier)));
        context.AddDialogueCondition(OpenArmsSpeaks, check => check.Matches(Speaks(check, settings.Voice, context)));
        context.AddDialogueCondition(RecruitPrisonersSpeaks, check => check.Matches(settings.Voice == PrisonerLines.RecruitPrisoners));
        context.AddDialogueCondition(Rebooted, check => check.Matches(RebootTags.IsAwake(check.World, context.Id, check.Subject)));
        context.AddDialogueCondition(PanelResting, check => check.Matches(RebootTags.IsResting(check.World, context.Id, check.Subject)));
        context.AddDialogueCondition(RaidManIs, check => check.Compare(Warden.RaidLeaders.ManNumber(Subject(check)?.RecordId)));
    }

    /// <summary>
    /// The subject's category, from its record, its squad's template and the race it has.
    /// </summary>
    static Category CategoryOf(DialogueCheck check, Classifier classifier)
    {
        var subject = Subject(check);
        if (subject is null) return Category.Neutral;

        return classifier.Of(subject.RecordId, TemplateOf(check.World, subject), subject.Race?.StringId);
    }

    /// <summary>
    /// Whether Open Arms speaks for the subject: always with the setting on Open Arms; with it on Recruit Prisoners, only when none of the packages
    /// the game reads for the subject is Recruit Prisoners'.
    /// </summary>
    static bool Speaks(DialogueCheck check, PrisonerLines voice, ModContext context)
    {
        if (voice == PrisonerLines.OpenArms) return true;
        if (!check.World.Characters.TryResolveNext(check.Subject, out int slot) || check.World.Characters.Cold(slot) is not { } subject) return true;

        var squad = subject.SquadId >= 0 ? check.World.Squads.Find(subject.SquadId) : null;
        bool leader = squad is not null && squad.Leader == check.World.Characters.IdOf(slot);
        var set = context.Population.Dialogue.SetFor(subject.RecordId, squad?.TemplateId, leader, player: false, animal: false);
        return !RecruitPrisoners.AnyMade(context.Data, set.Packages);
    }

    /// <summary>
    /// The template of the character's squad, if it has one.
    /// </summary>
    static string? TemplateOf(World world, CharacterCold character) =>
        character.SquadId >= 0 ? world.Squads.Find(character.SquadId)?.TemplateId : null;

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
    /// Imprisoned in a locked cell or on a locked prisoner pole: the state the recruitment conversation needs. Irons are not needed (they are for
    /// enslaving, <see cref="Slavery.Enslaving.HeldByPlayer"/>).
    /// </summary>
    public static bool IsSecured(World world, CharacterCold? character)
    {
        if (character is not { IsImprisoned: true, InWhat: { } holder }) return false;

        return world.Fixtures.Find(holder)?.Lock is { EffectivelyLocked: true };
    }

    /// <summary>
    /// The condition's subject.
    /// </summary>
    static CharacterCold? Subject(DialogueCheck check) =>
        check.World.Characters.TryResolveNext(check.Subject, out int slot) ? check.World.Characters.Cold(slot) : null;
}
