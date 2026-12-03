using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Slavery;

/// <summary>
/// The captive dialogue codes (README "Numbers"), read from the <see cref="CaptiveLedger"/> for the condition's subject, and the talk effect. A
/// character the ledger doesn't know is held by no one the player is: 5209, 5213 and 5214 are false and the numbers are 0, its resistance 100.
/// </summary>
public static class CaptiveChecks
{
    /// <summary>
    /// The conditions: the subject is the player's slave; its volatility, resistance and game hours held, compared with the value; it accepts the
    /// offer made now; it can be talked with now.
    /// </summary>
    public const int OwnedByPlayer = 5209, Volatility = 5210, Resistance = 5211, HoursHeld = 5212, AcceptsOffer = 5213, CanTalk = 5214;

    /// <summary>
    /// The effect: the captive is talked with (<see cref="CaptiveLedger.Talk"/>).
    /// </summary>
    public const int Talk = 5215;

    /// <summary>
    /// The condition: the subject is the player's captive, a prisoner held or a slave owned, whose resistance moves (talk wears it down). Read live
    /// from the world as well as from the ledger, so a prisoner caged a moment ago counts before the ledger's next look.
    /// </summary>
    public const int Captive = 5232;

    /// <summary>
    /// Salt of the offer's roll, so it differs from other rolls on the same captive.
    /// </summary>
    const ulong OfferSalt = 0x4F70656E41726D73;

    /// <summary>
    /// Registers the codes; <paramref name="ledger"/> gives the ledger of the world running now.
    /// </summary>
    public static void Register(ModContext context, Func<CaptiveLedger> ledger)
    {
        context.AddDialogueCondition(OwnedByPlayer, check => check.Matches(Record(check, ledger())?.Bond == Bond.OwnedByPlayer));
        context.AddDialogueCondition(Volatility, check => check.Compare(Record(check, ledger())?.Volatility ?? 0));
        context.AddDialogueCondition(Resistance, check => check.Compare(Record(check, ledger())?.Resistance ?? CaptiveRules.StartResistance));
        context.AddDialogueCondition(HoursHeld, check => check.Compare(Record(check, ledger())?.Hours ?? 0));
        context.AddDialogueCondition(AcceptsOffer, check => check.Matches(Accepts(check, ledger())));
        context.AddDialogueCondition(CanTalk, check => check.Matches(Id(check.World, check.Subject) is { } id
            && ledger().CanTalk(id, check.World.GameHours)));
        context.AddDialogueCondition(Captive, check => check.Matches(IsCaptive(check, ledger())));
        context.AddDialogueEffect(Talk, act => Talked(act, ledger()));
    }

    /// <summary>
    /// Whether an offer made now is accepted: a roll under the captive's acceptance chance, one roll per captive and six game hours (the offer's
    /// rest), so asking twice gives the same answer.
    /// </summary>
    public static bool Accepts(ulong id, CaptiveRecord record, double hours)
    {
        long window = (long)Math.Floor(hours / CaptiveRules.CheckHours);
        return CaptiveRules.Roll(id, window, OfferSalt) < CaptiveRules.AcceptChance(record.Resistance);
    }

    /// <summary>
    /// The subject's answer to an offer made now.
    /// </summary>
    static bool Accepts(DialogueCheck check, CaptiveLedger ledger) =>
        Id(check.World, check.Subject) is { } id && ledger.Find(id) is { HasResistance: true } record && Accepts(id, record, check.World.GameHours);

    /// <summary>
    /// The talk effect, on whichever side of the line is the captive.
    /// </summary>
    static void Talked(DialogueAct act, CaptiveLedger ledger)
    {
        if ((Id(act.World, act.Speaker) ?? Id(act.World, act.Target)) is { } id && ledger.Find(id) is not null) ledger.Talk(id, act.World.GameHours);
    }

    /// <summary>
    /// Whether the subject is the player's captive: its record has resistance, or it is held now.
    /// </summary>
    static bool IsCaptive(DialogueCheck check, CaptiveLedger ledger) =>
        Record(check, ledger) is { HasResistance: true } || HeldNow(check.World, check.Subject);

    /// <summary>
    /// Whether the character is a prisoner in one of the player's cages or poles, or a slave the player owns, now
    /// (<see cref="CaptiveSystem.BondOf"/>).
    /// </summary>
    public static bool HeldNow(World world, CharacterId character) =>
        world.Characters.TryResolveNext(character, out int slot) && world.Characters.Cold(slot) is { } c
        && CaptiveSystem.BondOf(world, c) is Bond.HeldByPlayer or Bond.OwnedByPlayer;

    /// <summary>
    /// The subject's record.
    /// </summary>
    static CaptiveRecord? Record(DialogueCheck check, CaptiveLedger ledger) => Id(check.World, check.Subject) is { } id ? ledger.Find(id) : null;

    /// <summary>
    /// The lasting id a character already has (a condition only reads, so it never gives one), or null.
    /// </summary>
    static ulong? Id(World world, CharacterId character)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(character, out int slot) || table.Cold(slot) is not { LastingId.IsNone: false } c) return null;

        return c.LastingId.Value;
    }
}
