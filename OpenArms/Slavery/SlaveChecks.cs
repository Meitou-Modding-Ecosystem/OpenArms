using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Slavery;

/// <summary>
/// The slavery framework's dialogue conditions (README "Numbers"), read from the <see cref="SlaveLedger"/> for the condition's subject. A
/// character the ledger doesn't know is no slave of the player's story: 5209 is false and the numbers are 0.
/// </summary>
public static class SlaveChecks
{
    /// <summary>
    /// The codes: the subject is the player's slave; its obedience, hope and game hours enslaved, each compared with the value.
    /// </summary>
    public const int OwnedByPlayer = 5209, Obedience = 5210, Hope = 5211, HoursEnslaved = 5212;

    /// <summary>
    /// Registers the conditions.
    /// </summary>
    public static void Register(ModContext context, SlaveLedger ledger)
    {
        context.AddDialogueCondition(OwnedByPlayer, check => check.Matches(Record(check, ledger)?.Bond == Bond.OwnedByPlayer));
        context.AddDialogueCondition(Obedience, check => check.Compare(Record(check, ledger)?.Obedience ?? 0));
        context.AddDialogueCondition(Hope, check => check.Compare(Record(check, ledger)?.Hope ?? 0));
        context.AddDialogueCondition(HoursEnslaved, check => check.Compare(Record(check, ledger)?.Hours ?? 0));
    }

    /// <summary>
    /// The subject's record, by the lasting id it already has (a condition only reads, so it never gives one).
    /// </summary>
    static SlaveRecord? Record(DialogueCheck check, SlaveLedger ledger)
    {
        var table = check.World.Characters;
        if (!table.TryResolveNext(check.Subject, out int slot) || table.Cold(slot) is not { } subject) return null;

        return subject.LastingId.IsNone ? null : ledger.Find(subject.LastingId.Value);
    }
}
