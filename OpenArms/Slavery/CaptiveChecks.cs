using Meitou.Data;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using OpenArms.Strength;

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
    /// The condition: the captive would accept an offer made now but refuses it for strength (docs/open-arms.md "Strength"), so it answers with a
    /// strength refusal; 5213 is false then.
    /// </summary>
    public const int TooStrong = 5239;

    /// <summary>
    /// The condition: the subject may be offered a place: true unless the game marks it a unique character and the setting "Recruit unique
    /// characters" is off (docs/open-arms.md "Unique characters").
    /// </summary>
    public const int Recruitable = 5240;

    /// <summary>
    /// Salt of the offer's roll, so it differs from other rolls on the same captive.
    /// </summary>
    const ulong OfferSalt = 0x4F70656E41726D73;

    /// <summary>
    /// Salt of the strength refusal's roll, so it is not the offer's.
    /// </summary>
    const ulong RefusalSalt = 0x5374726F6E676572;

    /// <summary>
    /// Registers the codes; <paramref name="ledger"/> gives the ledger of the world running now, <paramref name="combatScale"/> the setting
    /// "Recruit difficulty from combat skill", <paramref name="uniques"/> the setting "Recruit unique characters".
    /// </summary>
    public static void Register(ModContext context, Func<CaptiveLedger> ledger, Func<int> combatScale, FactionStrength strength,
        Func<StrengthSettings> strengthSettings, Func<bool>? uniques = null)
    {
        context.AddDialogueCondition(Recruitable, check => check.Matches(
            MayRecruit(context.Data, Cold(check.World, check.Subject), uniques?.Invoke() ?? true)));
        context.AddDialogueCondition(OwnedByPlayer, check => check.Matches(Record(check, ledger())?.Bond == Bond.OwnedByPlayer));
        context.AddDialogueCondition(Volatility, check => check.Compare(Record(check, ledger())?.Volatility ?? 0));
        context.AddDialogueCondition(Resistance, check => check.Compare(Record(check, ledger())?.Resistance ?? CaptiveRules.StartResistance));
        context.AddDialogueCondition(HoursHeld, check => check.Compare(Record(check, ledger())?.Hours ?? 0));
        context.AddDialogueCondition(AcceptsOffer, check => check.Matches(
            Answer(check, ledger(), combatScale(), strength, strengthSettings()) == OfferAnswer.Accept));
        context.AddDialogueCondition(TooStrong, check => check.Matches(
            Answer(check, ledger(), combatScale(), strength, strengthSettings()) == OfferAnswer.TooStrong));
        context.AddDialogueCondition(CanTalk, check => check.Matches(Id(check.World, check.Subject) is { } id
            && ledger().CanTalk(id, check.World.GameHours)));
        context.AddDialogueCondition(Captive, check => check.Matches(IsCaptive(check, ledger())));
        context.AddDialogueEffect(Talk, act => Talked(act, ledger()));
    }

    /// <summary>
    /// Whether an offer made now is accepted: a roll under the captive's acceptance chance (<see cref="CaptiveRules.AcceptChance"/>, its best
    /// combat stat weighed at <paramref name="combatScale"/> percent), one roll per captive and game day, so a captive answers one offer a day and
    /// asking again that day gives the same answer.
    /// </summary>
    public static bool Accepts(ulong id, CaptiveRecord record, double hours, double combatStat = 0, int combatScale = 0)
    {
        long window = (long)Math.Floor(hours / CaptiveRules.DayHours);
        return CaptiveRules.Roll(id, window, OfferSalt) < CaptiveRules.AcceptChance(record.Resistance, combatStat, combatScale);
    }

    /// <summary>
    /// Whether a captive refuses for strength (docs/open-arms.md "Strength"): a roll of its own under <paramref name="refusalChance"/> percent,
    /// one per captive and game day like the offer's.
    /// </summary>
    public static bool RefusesForStrength(ulong id, double hours, double refusalChance)
    {
        long window = (long)Math.Floor(hours / CaptiveRules.DayHours);
        return refusalChance > 0 && CaptiveRules.Roll(id, window, RefusalSalt) < refusalChance;
    }

    /// <summary>
    /// The subject's answer to an offer made now, its best combat stat read live.
    /// </summary>
    static OfferAnswer Answer(DialogueCheck check, CaptiveLedger ledger, int combatScale, FactionStrength strength, StrengthSettings settings)
    {
        if (Id(check.World, check.Subject) is not { } id || ledger.Find(id) is not { HasResistance: true } record) return OfferAnswer.Refuse;
        if (Cold(check.World, check.Subject) is not { } c) return OfferAnswer.Refuse;

        double hours = check.World.GameHours;
        double combat = combatScale > 0 ? CaptiveSystem.BestCombatStat(c) : 0;
        if (!Accepts(id, record, hours, combat, combatScale)) return OfferAnswer.Refuse;

        double refusal = RefusalChance(check.World, c, Played.Of(check.World, check.Speaker), strength, settings);
        return RefusesForStrength(id, hours, refusal) ? OfferAnswer.TooStrong : OfferAnswer.Accept;
    }

    /// <summary>
    /// The chance, in percent, that a captive refuses a played faction for strength now; 0 while the check is off.
    /// </summary>
    public static double RefusalChance(World world, CharacterCold captive, int faction, FactionStrength strength, StrengthSettings settings) =>
        settings.Scale <= 0 ? 0 : settings.RefusalChance(CharacterScore.Value(captive), strength.Of(world, faction));

    /// <summary>
    /// Whether <paramref name="captive"/> may be offered a place: always while <paramref name="uniques"/> is on, else only when its record isn't a
    /// unique character's (the game's <c>unique</c> flag, <see cref="UniqueCharacters.IsUnique"/>).
    /// </summary>
    public static bool MayRecruit(GameDatabase? data, CharacterCold? captive, bool uniques) =>
        uniques || captive is null || !UniqueCharacters.IsUnique(data?.Find(captive.RecordId));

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
    static ulong? Id(World world, CharacterId character) => Cold(world, character) is { LastingId.IsNone: false } c ? c.LastingId.Value : null;

    /// <summary>
    /// The character's cold state, or null when it is gone.
    /// </summary>
    static CharacterCold? Cold(World world, CharacterId character) =>
        world.Characters.TryResolveNext(character, out int slot) ? world.Characters.Cold(slot) : null;
}

/// <summary>
/// A captive's answer to an offer made now.
/// </summary>
public enum OfferAnswer
{
    /// <summary>
    /// It joins.
    /// </summary>
    Accept,

    /// <summary>
    /// Its resistance (or its combat skill) turns the offer down.
    /// </summary>
    Refuse,

    /// <summary>
    /// It would join, but it is too strong for the faction asking.
    /// </summary>
    TooStrong,
}
