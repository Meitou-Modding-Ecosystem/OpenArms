using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Warden;

/// <summary>
/// The runner who cries a staged raid at the gate (docs/open-arms.md "Raid leaders"): a shackled slave of a small faction of Open Arms' own, which
/// <see cref="RaidStage"/> keeps at peace with the players so that no turret or guard takes him for a raider. Made in the late data pass: the
/// faction (a copy of the Drifters), the runner (a copy of the game's Slave, with no words of the game's) and his squad of one.
/// </summary>
public static class Heralds
{
    /// <summary>
    /// The block of the runners' records; outside the leaders' blocks of 100 from <see cref="RaidLeaders.FirstBlock"/>.
    /// </summary>
    public const int Block = 6990;

    /// <summary>
    /// The sources: the Drifters' faction, the game's Slave and the Drifter's squad of one.
    /// </summary>
    public const string FromFaction = "51707-rebirth.mod", FromRunner = "5258-gamedata.base", FromSquad = "2206-gamedata.base";

    /// <summary>
    /// The records saves hold; never renumbered.
    /// </summary>
    public static string Faction => Id(0);

    /// <inheritdoc cref="Faction"/>
    public static string Runner => Id(1);

    /// <inheritdoc cref="Faction"/>
    public static string Squad => Id(2);

    /// <summary>
    /// Their names.
    /// </summary>
    public static readonly string FactionName = ModText.Mark("Runners"), RunnerName = ModText.Mark("Runner");

    /// <summary>
    /// The record id <paramref name="offset"/> into the block.
    /// </summary>
    static string Id(int offset) => $"{Block + offset}-{PrisonerDialogue.FileName}";

    /// <summary>
    /// The runners' records, or none when a source is missing (another mod removed it).
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db)
    {
        if (db.Find(FromFaction) is not { Type: FcsRecordType.Faction } faction || db.Find(FromRunner) is not { Type: FcsRecordType.Character } runner
            || db.Find(FromSquad) is not { Type: FcsRecordType.SquadTemplate } squad)
            return [];

        var records = new List<FcsRecord> { FactionRecord(faction), RunnerRecord(runner), SquadRecord(squad) };
        foreach (var record in records) record.Id = int.Parse(record.StringId[..record.StringId.IndexOf('-')]);
        return records;
    }

    /// <summary>
    /// Their faction: the Drifters' copy, friends with nobody in particular.
    /// </summary>
    static FcsRecord FactionRecord(GameRecord from)
    {
        var record = RecordCopy.Of(from, Faction, FactionName);
        record.References.Remove("relations");
        record.Ints["default relation"] = 0;
        return record;
    }

    /// <summary>
    /// The runner: the Slave's copy, in his shackles, who says nothing the game gives slaves to say.
    /// </summary>
    static FcsRecord RunnerRecord(GameRecord from)
    {
        var record = RecordCopy.Of(from, Runner, RunnerName);
        record.References.Remove("dialogue package");
        return record;
    }

    /// <summary>
    /// His squad: the Drifter's squad of one with the runner in the Drifter's place, in his faction, offering no one anything.
    /// </summary>
    static FcsRecord SquadRecord(GameRecord from)
    {
        var record = RecordCopy.Of(from, Squad, RunnerName);
        record.References["leader"] = [new FcsReference(Runner, 1, 0, 0)];
        record.References["faction"] = [new FcsReference(Faction, 0, 100, 0)];
        record.References.Remove("dialog leader");
        record.References.Remove("squad");
        return record;
    }
}
