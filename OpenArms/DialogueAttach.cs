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
    /// Every list that should get <see cref="PrisonerDialogue.Package"/>, in record id order: lists holding a unique's own prisoner lines (a root
    /// that needs IS_IMPRISONED or IS_IN_LOCKED_CAGE in a package only that character names) and Open Arms' own records are left alone. Recruit
    /// Prisoners' lines don't count: Open Arms joins them and the setting picks who speaks (<see cref="RecruitPrisoners"/>).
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
    /// A character's own list: when it has packages and none is a unique's own with prisoner lines; when it is empty, only if no squad it can lead
    /// hands its leader the squad's list (filling it would take a leader's squad lines away). A plain member of such a squad takes the squad's list
    /// there whatever its own holds, and may need its own list in another squad (#59).
    /// </summary>
    static void AddCharacter(GameRecord character, Coverage coverage, HashSet<string> squadLed, List<Target> targets)
    {
        var list = character.GetReferences(CharacterList);
        if (list.Count == 0 && squadLed.Contains(character.StringId)) return;
        if (coverage.Covers(list)) return;

        targets.Add(new Target(character.StringId, character.Type, character.Name, CharacterList));
    }

    /// <summary>
    /// A squad's leader and member lists that have packages and no unique's own prisoner lines.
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
    /// The characters that can lead a squad whose leader takes the squad's <c>dialog squad</c> (an empty <c>dialog leader</c> and a non-empty
    /// <c>dialog squad</c>): those of <see cref="LeaderLists"/>, since without a <c>leader</c> the first member spawned leads (MeitouClient
    /// docs/game/factions-squads-towns.md). The game picks the package list at character setup, so the other members never lead it there (Meitou
    /// gives a lost leader's place to a member, which then says its own list).
    /// </summary>
    static HashSet<string> SquadLedCharacters(GameDatabase db)
    {
        var led = new HashSet<string>(StringComparer.Ordinal);
        foreach (var squad in db.OfType(FcsRecordType.SquadTemplate))
        {
            if (squad.ReferenceCount(LeaderList) > 0 || squad.ReferenceCount(SquadList) == 0) continue;

            foreach (var list in LeaderLists(squad))
            {
                foreach (var member in squad.GetReferences(list))
                    if (db.Find(member.TargetStringId) is { Type: FcsRecordType.Character }) led.Add(member.TargetStringId);
            }
        }
        return led;
    }

    /// <summary>
    /// The lists a squad's leader comes from: <c>leader</c>, else the first members spawned, from <c>choosefrom list</c> and <c>squad</c>, else
    /// from <c>squad2</c>.
    /// </summary>
    static string[] LeaderLists(GameRecord squad)
    {
        if (squad.ReferenceCount("leader") > 0) return ["leader"];

        return squad.ReferenceCount("choosefrom list") + squad.ReferenceCount("squad") > 0 ? ["choosefrom list", "squad"] : ["squad2"];
    }

    /// <summary>
    /// Which lists hold a unique's own prisoner lines: a package of the list that has a talk-to root needing a prisoner condition and that only
    /// one CHARACTER names (in any list or <c>inheritsFrom</c>). The game's shared packages hold prisoner roots too ("imprisoned", inherited by
    /// "npc basic human"; "Caged bandit"; "Imprisoned merc"), and mods add more to them, so a shared package never counts: Open Arms joins it and
    /// its roots for the player's own captives outscore the shared ones (<see cref="PrisonerDialogue"/>).
    /// </summary>
    sealed class Coverage(GameDatabase db)
    {
        /// <summary>
        /// The records naming each package, by package id: CHARACTER, SQUAD_TEMPLATE and DIALOGUE_PACKAGE records alike.
        /// </summary>
        readonly Dictionary<string, List<GameRecord>> _namers = Namers(db);

        /// <summary>
        /// True when the list already has the package or a package of it is a unique's own with prisoner lines.
        /// </summary>
        public bool Covers(IReadOnlyList<GameReference> list) =>
            list.Any(p => p.TargetStringId == PrisonerDialogue.Package || Unique(p.TargetStringId));

        /// <summary>
        /// One package: named by one CHARACTER alone, not Recruit Prisoners', with a prisoner root of its own.
        /// </summary>
        bool Unique(string id)
        {
            if (db.Find(id) is not { Type: FcsRecordType.DialoguePackage } package || RecruitPrisoners.Made(package)) return false;
            if (_namers.GetValueOrDefault(id) is not [{ Type: FcsRecordType.Character }]) return false;

            return package.GetReferences("dialogs").Any(d => AnswersTalk(d) && PrisonerRoot(d.TargetStringId));
        }

        /// <summary>
        /// Every record naming a package in a character or squad list or in <c>inheritsFrom</c>.
        /// </summary>
        static Dictionary<string, List<GameRecord>> Namers(GameDatabase db)
        {
            var namers = new Dictionary<string, List<GameRecord>>(StringComparer.Ordinal);
            foreach (var record in db.Records.Values)
            {
                foreach (var list in (string[])[CharacterList, LeaderList, SquadList, "inheritsFrom"])
                {
                    foreach (var named in record.GetReferences(list))
                    {
                        if (!namers.TryGetValue(named.TargetStringId, out var by)) namers[named.TargetStringId] = by = [];
                        by.Add(record);
                    }
                }
            }
            return namers;
        }

        /// <summary>
        /// The entry answers the player's Talk To.
        /// </summary>
        static bool AnswersTalk(GameReference entry) => entry.Values.Value0 == PrisonerDialogue.TalkToMe
            || entry.Values.Value1 == PrisonerDialogue.TalkToMe || entry.Values.Value2 == PrisonerDialogue.TalkToMe;

        /// <summary>
        /// The root needs a prisoner condition to be true.
        /// </summary>
        bool PrisonerRoot(string id) => db.Find(id) is { Type: FcsRecordType.Dialogue } root && RecruitPrisoners.IsPrisonerRoot(db, root);
    }
}
