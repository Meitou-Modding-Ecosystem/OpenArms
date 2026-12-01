using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms;

/// <summary>
/// Living alongside Recruit Prisoners (Workshop 726254871, docs/open-arms.md "Recruit Prisoners"). Open Arms replaces it, but a player may have
/// both, so the setting <see cref="OpenArmsSettings.Lines"/> picks whose lines a prisoner both cover hears. Its packages get Open Arms' package
/// beside them like any other, and its own prisoner roots get one more condition, code 5206, true only while the setting picks it. Nothing of its
/// text is read or copied: only its records' ids and conditions.
/// </summary>
public static class RecruitPrisoners
{
    /// <summary>
    /// Its data file.
    /// </summary>
    public const string FileName = "RecruitPrisoners.mod";

    /// <summary>
    /// The prefix of its packages' names ("MODRP - Dust Bandit").
    /// </summary>
    const string PackagePrefix = "MODRP";

    /// <summary>
    /// The game's prisoner conditions: DC 14 IS_IMPRISONED and DC 63 IS_IN_LOCKED_CAGE.
    /// </summary>
    public static readonly int[] PrisonerConditions = [14, 63];

    /// <summary>
    /// Whether Recruit Prisoners made the record: its id ends with the mod's file, the file defined it, or it is one of its named packages.
    /// </summary>
    public static bool Made(GameRecord record) =>
        record.StringId.EndsWith("-" + FileName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(Path.GetFileName(record.DefinedBy), FileName, StringComparison.OrdinalIgnoreCase)
        || record.Type == FcsRecordType.DialoguePackage && record.Name.StartsWith(PackagePrefix, StringComparison.Ordinal);

    /// <summary>
    /// Whether any of the packages (with their ancestors, as the game lists them) is one of Recruit Prisoners'.
    /// </summary>
    public static bool AnyMade(GameDatabase db, IEnumerable<string> packages) =>
        packages.Any(p => db.Find(p) is { } record && Made(record));

    /// <summary>
    /// A change for each of its prisoner roots: the root also needs code 5206, so it speaks only while the setting picks Recruit Prisoners.
    /// </summary>
    public static List<FcsRecord> Changes(GameDatabase db)
    {
        var changes = new List<FcsRecord>();
        foreach (var root in Roots(db))
        {
            var change = new FcsRecord { StringId = root.StringId, RecordType = root.Type, Name = root.Name, Flags = 1 };
            change.References["conditions"] = [new FcsReference(PrisonerDialogue.RecruitPrisonersVoice, 1, 0, 0)];
            changes.Add(change);
        }
        return changes;
    }

    /// <summary>
    /// Its own DIALOGUE roots that its packages list and that need a prisoner condition and don't yet follow the setting, once each, in id order.
    /// </summary>
    static IEnumerable<GameRecord> Roots(GameDatabase db) => db.OfType(FcsRecordType.DialoguePackage)
        .Where(Made)
        .SelectMany(p => p.GetReferences("dialogs"))
        .Select(d => db.Find(d.TargetStringId))
        .OfType<GameRecord>()
        .Where(r => r.Type == FcsRecordType.Dialogue && Made(r) && IsPrisonerRoot(db, r) && !Gated(r))
        .DistinctBy(r => r.StringId)
        .OrderBy(r => r.StringId, StringComparer.Ordinal);

    /// <summary>
    /// The root already follows the setting (a second pass).
    /// </summary>
    static bool Gated(GameRecord root) => root.GetReferences("conditions").Any(c => c.TargetStringId == PrisonerDialogue.RecruitPrisonersVoice);

    /// <summary>
    /// The root needs a prisoner condition to be true.
    /// </summary>
    public static bool IsPrisonerRoot(GameDatabase db, GameRecord root) => root.GetReferences("conditions").Any(c => c.Values.Value0 > 0
        && db.Find(c.TargetStringId) is { } action && PrisonerConditions.Contains(action.GetInt("condition name")));
}
