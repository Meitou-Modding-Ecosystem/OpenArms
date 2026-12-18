using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace OpenArms.Slavery;

/// <summary>
/// Making a prisoner the player's slave (docs/open-arms.md "Enslaving and gear"): the player tells a secured prisoner in one of their cages that it
/// belongs to them now, and the reply enslaves it to the player's faction. A player who never says it keeps recruiting by resistance alone.
/// </summary>
public static class Enslaving
{
    /// <summary>
    /// The condition: the subject is a prisoner in a cage or on a pole the player's faction owns, in locked irons, not yet a slave.
    /// </summary>
    public const int HeldByPlayer = 5216;

    /// <summary>
    /// The effect: the speaker or target, a prisoner the player holds, becomes the player's slave.
    /// </summary>
    public const int Enslave = 5217;

    /// <summary>
    /// Registers the codes.
    /// </summary>
    public static void Register(ModContext context)
    {
        context.AddDialogueCondition(HeldByPlayer, check => check.Matches(Cold(check.World, check.Subject) is { } c
            && CaptiveSystem.BondOf(check.World, c) == Bond.HeldByPlayer && LockSystem.WornShackles(c) is not null));
        context.AddDialogueEffect(Enslave, Enslaved);
    }

    /// <summary>
    /// The effect, on whichever side of the line is the prisoner.
    /// </summary>
    static void Enslaved(DialogueAct act)
    {
        var world = act.World;
        var c = Held(world, act.Speaker) ?? Held(world, act.Target);
        if (c?.InWhat is not { } holder || world.Fixtures.Find(holder) is not { Owner: >= 0 } cage) return;

        FixtureRegistry.Enslave(world, c, cage.Owner);
    }

    /// <summary>
    /// The character's cold record when the player holds it as a prisoner, or null.
    /// </summary>
    static CharacterCold? Held(World world, CharacterId character) =>
        Cold(world, character) is { } c && CaptiveSystem.BondOf(world, c) == Bond.HeldByPlayer ? c : null;

    /// <summary>
    /// The character's cold record, or null.
    /// </summary>
    static CharacterCold? Cold(World world, CharacterId character) =>
        world.Characters.TryResolveNext(character, out int slot) ? world.Characters.Cold(slot) : null;
}
