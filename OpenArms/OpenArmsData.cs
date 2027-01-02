using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Slavery;

namespace OpenArms;

/// <summary>
/// Everything the late data phase adds, as a data file's records: the conversation (<see cref="PrisonerDialogue"/>), one change per character
/// or squad that gets it (<see cref="DialogueAttach"/>), then one per Recruit Prisoners root that the setting gates (<see cref="RecruitPrisoners"/>), then the slave gear
/// (<see cref="SlaveGear"/>) and its place at the Weapon Smith and Heavy Armour Smithy (<see cref="IronsSmithy"/>) and the Shackle Station
/// (<see cref="ShackleStation"/>), the overseer desk (<see cref="Overseeing.DeskRecords"/>), the research unlocking them
/// (<see cref="OpenArmsResearch"/>) and the offer of slaves to slavers
/// (<see cref="SlaverLines"/>) and the offer to lend the caravan's slaves (<see cref="Overseeing.LoanLines"/>).
/// </summary>
public static class OpenArmsData
{
    /// <summary>
    /// The file built from the merged game data.
    /// </summary>
    public static FcsFile Build(GameDatabase db)
    {
        var file = new FcsFile { Author = "Open Arms", Description = "Prisoner recruitment for every character. Generated; see docs/open-arms.md." };
        file.Records.AddRange(PrisonerDialogue.Build());
        file.NextId = file.Records.Count + 1;

        var targets = DialogueAttach.Targets(db);
        foreach (var group in targets.GroupBy(t => t.RecordId)) file.Records.Add(Change(group.ToList()));
        file.Records.AddRange(RecruitPrisoners.Changes(db));
        var gear = SlaveGear.Build(db);
        var captivity = Captivity.CaptivityRecords.Build(db);
        file.Records.AddRange(gear);
        file.Records.AddRange(IronsSmithy.Build(db, SlaveGear.Made(gear)));
        file.Records.AddRange(ShackleStation.Build(db, SlaveGear.Made(gear)));
        file.Records.AddRange(Overseeing.DeskRecords.Build(db, Overseeing.DeskRecords.Shackles(db, gear.Concat(captivity))));
        file.Records.AddRange(OpenArmsResearch.Build(db, Unlockable(file)));
        file.Records.AddRange(SlaverLines.Build(db));
        file.Records.AddRange(Overseeing.LoanLines.Build(db));
        file.Records.AddRange(captivity);
        file.Records.AddRange(Warden.LeaderRecords.Build(db, Attached(targets)));
        file.Records.AddRange(Warden.Heralds.Build(db));
        file.NextId = Math.Max(file.NextId, file.Records.Max(r => r.Id) + 1);
        return file;
    }

    /// <summary>
    /// The characters whose own package list gets the prisoner conversation.
    /// </summary>
    static HashSet<string> Attached(List<DialogueAttach.Target> targets) =>
        [.. targets.Where(t => t.List == DialogueAttach.CharacterList).Select(t => t.RecordId)];

    /// <summary>
    /// The buildings and armour the file adds, what its research can unlock.
    /// </summary>
    static HashSet<string> Unlockable(FcsFile file) =>
        [.. file.Records.Where(r => !r.IsModified && r.RecordType is FcsRecordType.Building or FcsRecordType.Armour).Select(r => r.StringId)];

    /// <summary>
    /// How many named raid leaders the file makes (docs/open-arms.md "Raid leaders").
    /// </summary>
    public static int LeaderCount(FcsFile file) =>
        Warden.RaidLeaders.Every.Count(l => file.Records.Any(r => r.StringId == l.Raid));

    /// <summary>
    /// How many characters and squads the file changes.
    /// </summary>
    public static int ChangedCount(FcsFile file) =>
        file.Records.Count(r => r.IsModified && r.RecordType is FcsRecordType.Character or FcsRecordType.SquadTemplate);

    /// <summary>
    /// How many leg irons, cages and poles the file adds.
    /// </summary>
    public static int GearCount(FcsFile file) =>
        file.Records.Count(r => !r.IsModified && r.RecordType is FcsRecordType.Armour or FcsRecordType.Building
            && r.StringId is not (Overseeing.DeskRecords.Desk or ShackleStation.Station));

    /// <summary>
    /// Whether the file adds the overseer desk.
    /// </summary>
    public static bool HasDesk(FcsFile file) => file.Records.Any(r => r.StringId == Overseeing.DeskRecords.Desk);

    /// <summary>
    /// Whether the file adds the Shackle Station.
    /// </summary>
    public static bool HasStation(FcsFile file) => file.Records.Any(r => r.StringId == ShackleStation.Station);

    /// <summary>
    /// How many slave trading choice lists get the offer of the player's slaves.
    /// </summary>
    public static int SlaverMenuCount(FcsFile file) => MenuCount(file, SlaverLines.Offer);

    /// <summary>
    /// How many choice lists of merchants, police and barracks get the offer to lend the caravan's slaves.
    /// </summary>
    public static int LoanMenuCount(FcsFile file) => MenuCount(file, Overseeing.LoanLines.Offer);

    /// <summary>
    /// How many choice lists the file changes to add <paramref name="offer"/>.
    /// </summary>
    static int MenuCount(FcsFile file, string offer) =>
        file.Records.Count(r => r.IsModified && r.RecordType == FcsRecordType.DialogueLine
            && r.References.TryGetValue("lines", out var lines) && lines.Any(l => l.TargetStringId == offer));

    /// <summary>
    /// How many Recruit Prisoners roots the file gates.
    /// </summary>
    public static int GatedCount(FcsFile file) => file.Records.Count(r => r.IsModified && r.RecordType == FcsRecordType.Dialogue);

    /// <summary>
    /// A change of one record that adds the package to each of its targeted lists, keeping what is there.
    /// </summary>
    static FcsRecord Change(List<DialogueAttach.Target> targets)
    {
        var first = targets[0];
        var record = new FcsRecord { StringId = first.RecordId, RecordType = first.Type, Name = first.Name, Flags = 1 };
        foreach (var target in targets) record.References[target.List] = [new FcsReference(PrisonerDialogue.Package, 0, 0, 0)];
        return record;
    }
}
