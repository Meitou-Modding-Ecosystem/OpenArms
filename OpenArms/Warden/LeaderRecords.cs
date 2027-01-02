using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Warden;

/// <summary>
/// The records of the named raid leaders (docs/open-arms.md "Raid leaders"), made in the late data pass: each leader's CHARACTER (a copy of the one he
/// comes from with his own name and package), his band (a copy of that character's raiding party with him at its head), his DIALOGUE_PACKAGE (his
/// source's, with its own lines said in his words), his arrival speech and his raid, a FACTION_CAMPAIGN the faction never rolls by itself, asked for
/// only by <see cref="WardenSystem"/>. A leader whose faction or source records are missing (another mod removed them) is left out.
/// </summary>
public static class LeaderRecords
{
    /// <summary>
    /// The dialogue's speakers: the speaker himself and a member of his squad (T_ME, T_SQUAD).
    /// </summary>
    const int Me = 0, Squad = 3;

    /// <summary>
    /// Every leader's records. <paramref name="attached"/> holds the characters the late pass gives the prisoner conversation, so a leader whose source
    /// gets it gets it too.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db, IReadOnlySet<string> attached)
    {
        var records = new List<FcsRecord>();
        foreach (var leader in RaidLeaders.All)
            if (Usable(db, leader)) records.AddRange(Build(db, leader, attached.Contains(leader.From)));

        return records;
    }

    /// <summary>
    /// Whether the records a leader is made from are all there.
    /// </summary>
    public static bool Usable(GameDatabase db, RaidLeader leader) =>
        db.Find(leader.Faction) is { Type: FcsRecordType.Faction } && db.Find(leader.From) is { Type: FcsRecordType.Character }
        && db.Find(leader.FromBand) is { Type: FcsRecordType.SquadTemplate };

    /// <summary>
    /// One leader's records: his character, band, package, raid and speech, then his lines.
    /// </summary>
    static List<FcsRecord> Build(GameDatabase db, RaidLeader leader, bool prisonerLines)
    {
        var ids = new Ids(leader);
        var lines = new List<FcsRecord>();
        var dialogues = Dialogues(db, leader, ids, lines);
        var records = new List<FcsRecord> { Character(db, leader, leader.Character, leader.Name, prisonerLines, dialogues is not null) };
        for (int i = 0; i < leader.Fellows.Length; i++)
            records.Add(Character(db, leader, leader.FellowId(i), leader.Fellows[i].Name, prisonerLines, ownPackage: false));
        records.Add(Band(db, leader));
        if (Grown(db, leader) is { } grown) records.Add(grown);
        if (dialogues is not null) records.Add(Package(db, leader, dialogues));
        records.Add(Raid(db, leader));
        if (leader.Announce.Length > 0) records.Add(Announcement(leader, ids, lines));
        records.AddRange(lines);
        foreach (var record in records) record.Id = int.Parse(record.StringId[..record.StringId.IndexOf('-')]);
        return records;
    }

    #region Character and band

    /// <summary>
    /// The leader or one of his fellows: his source's copy under id <paramref name="id"/> and name <paramref name="name"/>, with the leader's
    /// <see cref="RaidLeader.Combat"/>; the leader speaks his own package in place of the source's.
    /// </summary>
    static FcsRecord Character(GameDatabase db, RaidLeader leader, string id, string name, bool prisonerLines, bool ownPackage)
    {
        var record = RecordCopy.Of(db.Find(leader.From)!, id, name);
        record.Bools["unique"] = true;
        if (leader.Combat is { } combat) record.Ints["combat stats"] = combat;

        var packages = record.References.GetValueOrDefault(DialogueAttach.CharacterList) ?? [];
        packages = [.. packages.Select(p => p.TargetStringId == leader.FromPackage && ownPackage ? p with { TargetStringId = leader.Package } : p)];
        if (prisonerLines && packages.All(p => p.TargetStringId != PrisonerDialogue.Package)) packages.Add(new FcsReference(PrisonerDialogue.Package, 0, 0, 0));
        record.References[DialogueAttach.CharacterList] = packages;
        return record;
    }

    /// <summary>
    /// His band: the source's raiding party with him as its leader, one of each fellow, and his recruits in place of its members when he has any.
    /// </summary>
    static FcsRecord Band(GameDatabase db, RaidLeader leader)
    {
        var record = RecordCopy.Of(db.Find(leader.FromBand)!, leader.Band, leader.BandName);
        var old = record.References.GetValueOrDefault("leader") is { Count: > 0 } l ? l[0] : new FcsReference(leader.From, 1, 100, 0);
        record.References["leader"] = [old with { TargetStringId = leader.Character }];

        var members = leader.Recruits is { } recruits
            ? [.. recruits.Select(m => new FcsReference(m.Character, m.Min, m.Max, 0))]
            : record.References.GetValueOrDefault("squad") ?? [];
        record.References["squad"] = [.. leader.Fellows.Select((_, i) => new FcsReference(leader.FellowId(i), 1, 1, 0)), .. members];
        return record;
    }

    /// <summary>
    /// His growing band (<see cref="RaidLeader.GrownBand"/>): his band with room up to <see cref="BandSize.Most"/> men in more of his first
    /// recruits (one entry: a list holds a record once); its spawn caps it to the outpost's size, leader and fellows first, so the rest come only
    /// as needed. Null for a band that doesn't grow.
    /// </summary>
    static FcsRecord? Grown(GameDatabase db, RaidLeader leader)
    {
        int room = BandSize.Room(leader);
        if (leader.BandShare is null || leader.Recruits is not [{ } first, ..] || room <= 0) return null;

        var record = Band(db, leader);
        record.StringId = leader.GrownBand;
        record.Name = leader.BandName + " (grown)";
        record.References["squad"] = [.. record.References["squad"].Select(r => r.TargetStringId == first.Character ? r with { Value0 = first.Min + room, Value1 = 0 } : r)];
        return record;
    }

    #endregion

    #region Raid

    /// <summary>
    /// His raid: a hostile town assault on the game's standard assault AI, led by him, filled up with his faction's squads and announced by his
    /// speech; never rolled by the faction (no <c>territorial triggers</c>, no chance), with no world states and no follow-ups.
    /// </summary>
    static FcsRecord Raid(GameDatabase db, RaidLeader leader)
    {
        var record = new FcsRecord
        {
            StringId = leader.Raid, Flags = 0x10, Name = "Open Arms: " + leader.Key + " raid", RecordType = FcsRecordType.FactionCampaign,
        };
        foreach (string flag in (string[])["can talk before arrival", "ignores chance mults", "ignores nogo zones", "target characters", "territorial triggers"])
            record.Bools[flag] = false;
        record.Bools["is hostile"] = true;
        foreach (string number in (string[])["chance per day", "range far", "range near", "repeat limit"]) record.Floats[number] = 0;
        record.Ints["key"] = 0;
        record.Ints["num forces"] = leader.Forces;
        foreach (string number in (string[])["repetition limit", "target population min", "target tech level >="]) record.Ints[number] = 0;
        record.Ints["travel speed loaded"] = 4;
        record.Ints["travel speed unloaded"] = 1;
        record.Strings["display name"] = ModText.Get(leader.Name);

        if (db.Find(RaidLeaders.StandardAssault) is { Type: FcsRecordType.FactionCampaign })
            record.References["inherits from"] = [new FcsReference(RaidLeaders.StandardAssault, 0, 0, 0)];
        record.References["special leader"] = [new FcsReference(leader.Character, 0, 0, 0)];
        record.References["squads to use"] =
        [
            new FcsReference(leader.Band, 100, 0, 0),
            .. leader.Squads.Where(s => db.Find(s) is { Type: FcsRecordType.SquadTemplate }).Select(s => new FcsReference(s, 100, 0, 0)),
        ];
        if (leader.Announce.Length > 0) record.References["dialog announcement"] = [new FcsReference(leader.Announcement, 0, 0, 0)];
        return record;
    }

    /// <summary>
    /// His arrival speech: a monologue of his lines, his band shouting back after the first.
    /// </summary>
    static FcsRecord Announcement(RaidLeader leader, Ids ids, List<FcsRecord> lines)
    {
        string? next = null;
        for (int i = leader.Announce.Length - 1; i >= 0; i--)
        {
            var line = Line(ids.Next(), Me, leader.Announce[i], next);
            lines.Add(line);
            next = line.StringId;
            if (i != 1 || leader.Crowd.Length == 0) continue;

            var crowd = Line(ids.Next(), Squad, leader.Crowd, next);
            crowd.Bools["interjection"] = true;
            lines.Add(crowd);
            next = crowd.StringId;
        }

        var record = Dialogue(leader.Announcement, "Open Arms: " + leader.Key + " announces");
        if (next is not null) record.References["lines"] = [new FcsReference(next, 0, 0, 0)];
        return record;
    }

    #endregion

    #region Package

    /// <summary>
    /// His package: the source package's inheritance and dialogues, each of his own in its place and the dropped ones left out; null when the
    /// source has no such package.
    /// </summary>
    static FcsRecord Package(GameDatabase db, RaidLeader leader, Dictionary<string, string> own)
    {
        var source = db.Find(leader.FromPackage)!;
        var record = RecordCopy.Of(source, leader.Package, leader.Name);
        record.References["dialogs"] =
        [
            .. source.GetReferences("dialogs")
                .Where(d => !leader.Drops.Contains(d.TargetStringId) && (own.ContainsKey(d.TargetStringId) || !leader.Retexts.ContainsKey(d.TargetStringId)))
                .Select(d => new FcsReference(own.GetValueOrDefault(d.TargetStringId, d.TargetStringId), d.Values.Value0, d.Values.Value1, d.Values.Value2)),
        ];
        return record;
    }

    /// <summary>
    /// His own dialogues, as the source dialogue's id and his copy's: each retexted dialogue copied with every line it reaches, the copies added to
    /// <paramref name="records"/>. Null when he says nothing of his own or the source has no package; a dialogue with a line the leader has no words for is left out.
    /// </summary>
    static Dictionary<string, string>? Dialogues(GameDatabase db, RaidLeader leader, Ids ids, List<FcsRecord> records)
    {
        if (leader.Retexts.Count == 0 || db.Find(leader.FromPackage) is not { Type: FcsRecordType.DialoguePackage }) return null;

        var own = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (dialogue, texts) in leader.Retexts)
        {
            if (db.Find(dialogue) is not { Type: FcsRecordType.Dialogue } source || !Covered(db, source, texts)) continue;

            var copies = texts.Keys.ToDictionary(k => k, _ => ids.Next(), StringComparer.Ordinal);
            var copy = RecordCopy.Of(source, ids.Next(), "Open Arms: " + leader.Key + ": " + source.Name);
            copy.References["lines"] = Relinked(source, copies);
            records.Add(copy);
            foreach (var (line, id) in copies) records.Add(Retexted(db.Find(line)!, id, texts[line], copies));

            own[dialogue] = copy.StringId;
        }
        return own;
    }

    /// <summary>
    /// Whether <paramref name="texts"/> has words for every line <paramref name="dialogue"/> reaches, and nothing else.
    /// </summary>
    public static bool Covered(GameDatabase db, GameRecord dialogue, IReadOnlyDictionary<string, string[]> texts)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var open = new Stack<string>(dialogue.GetReferences("lines").Select(l => l.TargetStringId));
        while (open.TryPop(out string? id))
        {
            if (!reached.Add(id)) continue;
            if (db.Find(id) is not { Type: FcsRecordType.DialogueLine } line) return false;

            foreach (var next in line.GetReferences("lines")) open.Push(next.TargetStringId);
        }
        return reached.SetEquals(texts.Keys);
    }

    /// <summary>
    /// A line's copy saying <paramref name="texts"/>, its following lines relinked to their copies; its conditions and effects stay the source's.
    /// </summary>
    static FcsRecord Retexted(GameRecord line, string id, string[] texts, Dictionary<string, string> copies)
    {
        var record = RecordCopy.Of(line, id, line.Name);
        foreach (string key in record.Strings.Keys.Where(k => k.StartsWith("text", StringComparison.Ordinal)).ToList()) record.Strings.Remove(key);
        for (int i = 0; i < texts.Length; i++) record.Strings["text" + i] = ModText.Get(texts[i]);
        if (line.GetReferences("lines").Count > 0) record.References["lines"] = Relinked(line, copies);
        return record;
    }

    /// <summary>
    /// A record's <c>lines</c> pointing at the copies.
    /// </summary>
    static List<FcsReference> Relinked(GameRecord record, Dictionary<string, string> copies) =>
    [
        .. record.GetReferences("lines")
            .Select(l => new FcsReference(copies.GetValueOrDefault(l.TargetStringId, l.TargetStringId), l.Values.Value0, l.Values.Value1, l.Values.Value2)),
    ];

    #endregion

    #region Builders

    /// <summary>
    /// A monologue DIALOGUE with no conditions.
    /// </summary>
    static FcsRecord Dialogue(string id, string name)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = name, RecordType = FcsRecordType.Dialogue };
        record.Bools["for enemies"] = false;
        record.Bools["locked"] = false;
        record.Bools["monologue"] = true;
        record.Bools["one at a time"] = false;
        record.Floats["chance permanent"] = 100;
        record.Floats["chance temporary"] = 100;
        record.Ints["repetition limit"] = 0;
        record.Ints["score bonus"] = 0;
        record.Ints["target is type"] = 0;
        record.Strings["tag"] = "";
        return record;
    }

    /// <summary>
    /// A DIALOGUE_LINE said by <paramref name="speaker"/>, one of <paramref name="texts"/> picked, followed by <paramref name="next"/>.
    /// </summary>
    static FcsRecord Line(string id, int speaker, string[] texts, string? next)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = "DIALOGUE_LINE", RecordType = FcsRecordType.DialogueLine };
        record.Floats["chance permanent"] = 100;
        record.Floats["chance temporary"] = 100;
        record.Ints["repetition limit"] = 0;
        record.Ints["score bonus"] = 0;
        record.Ints["speaker"] = speaker;
        record.Ints["target is type"] = 0;
        for (int i = 0; i < texts.Length; i++) record.Strings["text" + i] = ModText.Get(texts[i]);
        if (next is not null) record.References["lines"] = [new FcsReference(next, 0, 0, 0)];
        return record;
    }

    /// <summary>
    /// The ids of a leader's lines, handed out in order from <see cref="RaidLeader.LineStart"/>.
    /// </summary>
    sealed class Ids(RaidLeader leader)
    {
        /// <summary>
        /// The next offset.
        /// </summary>
        int _next = RaidLeader.LineStart;

        /// <summary>
        /// The next id; throws past the block's 100.
        /// </summary>
        public string Next() => _next < 100 ? leader.Id(_next++) : throw new InvalidOperationException($"{leader.Key} has more than 100 records");
    }

    #endregion
}
