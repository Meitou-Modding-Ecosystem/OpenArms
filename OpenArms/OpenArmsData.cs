using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Slavery;

namespace OpenArms;

/// <summary>
/// Everything the late data phase adds, as a data file's records: the conversation (<see cref="PrisonerDialogue"/>), one change per character
/// or squad that gets it (<see cref="DialogueAttach"/>), then one per Recruit Prisoners root that the setting gates (<see cref="RecruitPrisoners"/>), then the slave gear
/// (<see cref="SlaveGear"/>), the overseer desk (<see cref="Overseeing.DeskRecords"/>) and the offer of slaves to slavers
/// (<see cref="SlaverLines"/>).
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

        foreach (var group in DialogueAttach.Targets(db).GroupBy(t => t.RecordId)) file.Records.Add(Change(group.ToList()));
        file.Records.AddRange(RecruitPrisoners.Changes(db));
        file.Records.AddRange(SlaveGear.Build(db));
        file.Records.AddRange(Overseeing.DeskRecords.Build(db));
        file.Records.AddRange(SlaverLines.Build(db));
        file.NextId = Math.Max(file.NextId, file.Records.Max(r => r.Id) + 1);
        return file;
    }

    /// <summary>
    /// How many characters and squads the file changes.
    /// </summary>
    public static int ChangedCount(FcsFile file) =>
        file.Records.Count(r => r.IsModified && r.RecordType is FcsRecordType.Character or FcsRecordType.SquadTemplate);

    /// <summary>
    /// How many leg irons, cages and poles the file adds.
    /// </summary>
    public static int GearCount(FcsFile file) =>
        file.Records.Count(r => !r.IsModified && r.RecordType is FcsRecordType.Armour or FcsRecordType.Building && r.StringId != Overseeing.DeskRecords.Desk);

    /// <summary>
    /// Whether the file adds the overseer desk.
    /// </summary>
    public static bool HasDesk(FcsFile file) => file.Records.Any(r => r.StringId == Overseeing.DeskRecords.Desk);

    /// <summary>
    /// How many slave trading choice lists get the offer of the player's slaves.
    /// </summary>
    public static int SlaverMenuCount(FcsFile file) => file.Records.Count(r => r.IsModified && r.RecordType == FcsRecordType.DialogueLine);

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
