using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms;

/// <summary>
/// Which characters and squads get the prisoner package (docs/open-arms.md "Who gets it"). The game picks one package list per NPC: a leader its
/// squad's <c>dialog leader</c>, else its own <c>dialogue package</c>, else <c>dialog squad</c>; the others <c>dialog squad</c>, else their own
/// (MeitouClient docs/game/dialogue.md "Who has which dialogue"). Every package in the picked list is read, so the package is added to every list
/// that has one, and to an empty <c>dialogue package</c> only where filling it cannot change which list a leader gets.
/// </summary>
public static class DialogueAttach
{
    /// <summary>
    /// A character's package list and a squad's two.
    /// </summary>
    public const string CharacterList = "dialogue package", LeaderList = "dialog leader", SquadList = "dialog squad";

    /// <summary>
    /// One list to add the package to.
    /// </summary>
    public readonly record struct Target(string RecordId, FcsRecordType Type, string Name, string List);

    /// <summary>
    /// Every list that should get <see cref="PrisonerDialogue.Package"/>, in record id order: lists that already hold prisoner lines (a root that
    /// needs IS_IMPRISONED or IS_IN_LOCKED_CAGE, a unique's own or another mod's) and Open Arms' own records are left alone.
    /// </summary>
    public static List<Target> Targets(GameDatabase db)
    {
        var coverage = new Coverage(db);
        var squadLed = SquadLedCharacters(db);
        var targets = new List<Target>();
        foreach (var record in db.Records.Values.OrderBy(r => r.StringId, StringComparer.Ordinal))
        {
            if (record.StringId.EndsWith(PrisonerDialogue.FileName, StringComparison.Ordinal)) continue;

            if (record.Type == FcsRecordType.Character) AddCharacter(record, coverage, squadLed, targets);
            else if (record.Type == FcsRecordType.SquadTemplate) AddSquad(record, coverage, targets);
        }
        return targets;
    }

    /// <summary>
    /// A character's own list: when it has packages and none holds prisoner lines; when it is empty, only if no squad it can lead hands its
    /// leader the squad's list (filling it would take a leader's squad lines away).
    /// </summary>
    static void AddCharacter(GameRecord character, Coverage coverage, HashSet<string> squadLed, List<Target> targets)
    {
        var list = character.GetReferences(CharacterList);
        if (list.Count == 0 && squadLed.Contains(character.StringId)) return;
        if (coverage.Covers(list)) return;

        targets.Add(new Target(character.StringId, character.Type, character.Name, CharacterList));
    }

    /// <summary>
    /// A squad's leader and member lists that have packages and no prisoner lines.
    /// </summary>
    static void AddSquad(GameRecord squad, Coverage coverage, List<Target> targets)
    {
        foreach (var name in (string[])[LeaderList, SquadList])
        {
            var list = squad.GetReferences(name);
            if (list.Count > 0 && !coverage.Covers(list)) targets.Add(new Target(squad.StringId, squad.Type, squad.Name, name));
        }
    }

    /// <summary>
    /// Characters listed in a squad whose leader takes the squad's <c>dialog squad</c>: an empty <c>dialog leader</c> and a non-empty
    /// <c>dialog squad</c>. Any reference of the squad to a CHARACTER counts as a member, whatever its list.
    /// </summary>
    static HashSet<string> SquadLedCharacters(GameDatabase db)
    {
        var led = new HashSet<string>(StringComparer.Ordinal);
        foreach (var squad in db.OfType(FcsRecordType.SquadTemplate))
        {
            if (squad.ReferenceCount(LeaderList) > 0 || squad.ReferenceCount(SquadList) == 0) continue;

            foreach (var list in squad.ReferenceLists)
            {
                foreach (var member in squad.GetReferences(list))
                    if (db.Find(member.TargetStringId) is { Type: FcsRecordType.Character }) led.Add(member.TargetStringId);
            }
        }
        return led;
    }

    /// <summary>
    /// Whether packages hold prisoner lines, cached per package.
    /// </summary>
    sealed class Coverage(GameDatabase db)
    {
        /// <summary>
        /// The game's prisoner conditions: DC 14 IS_IMPRISONED and DC 63 IS_IN_LOCKED_CAGE.
        /// </summary>
        static readonly int[] PrisonerConditions = [14, 63];

        /// <summary>
        /// Answers so far, by package id.
        /// </summary>
        readonly Dictionary<string, bool> _packages = new(StringComparer.Ordinal);

        /// <summary>
        /// True when any package of the list, or an ancestor through <c>inheritsFrom</c>, has a talk-to root that needs a prisoner condition.
        /// </summary>
        public bool Covers(IReadOnlyList<GameReference> list) => list.Any(p => Package(p.TargetStringId, []));

        /// <summary>
        /// One package, with the ones on the way (a loop in the data answers false).
        /// </summary>
        bool Package(string id, HashSet<string> path)
        {
            if (_packages.TryGetValue(id, out bool known)) return known;
            if (!path.Add(id) || db.Find(id) is not { Type: FcsRecordType.DialoguePackage } package) return false;

            bool covered = package.GetReferences("dialogs").Any(d => AnswersTalk(d) && PrisonerRoot(d.TargetStringId))
                || package.GetReferences("inheritsFrom").Any(p => Package(p.TargetStringId, path));
            _packages[id] = covered;
            return covered;
        }

        /// <summary>
        /// The entry answers the player's Talk To.
        /// </summary>
        static bool AnswersTalk(GameReference entry) => entry.Values.Value0 == PrisonerDialogue.TalkToMe
            || entry.Values.Value1 == PrisonerDialogue.TalkToMe || entry.Values.Value2 == PrisonerDialogue.TalkToMe;

        /// <summary>
        /// The root needs a prisoner condition to be true.
        /// </summary>
        bool PrisonerRoot(string id) => db.Find(id) is { Type: FcsRecordType.Dialogue } root
            && root.GetReferences("conditions").Any(c => c.Values.Value0 > 0
                && db.Find(c.TargetStringId) is { } action && PrisonerConditions.Contains(action.GetInt("condition name")));
    }
}
