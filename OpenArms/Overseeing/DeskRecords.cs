using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Overseeing;

/// <summary>
/// The overseer desk's records (docs/open-arms.md "Overseer desk"), made in the late data phase: the desk building, from the imported model
/// (<c>OpenArms/Structures/overseer-desk.glb</c>) or, without it, a copy of the game's first table; its unlock with the game's first research; the
/// slave duty goal, listed in every race's <c>AI Goals</c> so any slave can weigh it (its desire is 0 but for the slaves a desk runs).
/// </summary>
public static class DeskRecords
{
    #region Ids

    /// <summary>
    /// The desk building and the slave duty goal's AI_TASK.
    /// </summary>
    public const string Desk = "4900-" + PrisonerDialogue.FileName, DutyGoal = "4901-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The desk's numeric id (the goal's is the next).
    /// </summary>
    const int DeskId = 4900;

    /// <summary>
    /// The building the structure import makes from the desk's model (docs/structures.md "What it writes").
    /// </summary>
    public const string DeskLook = "900000-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The slave duty goal's type and the overseer job's type (README "Numbers").
    /// </summary>
    public const int DutyType = 5220, OverseerType = 5221;

    /// <summary>
    /// <c>_Default Start</c>, the research every game has finished.
    /// </summary>
    public const string DefaultStart = "5359-gamedata.base";

    /// <summary>
    /// <c>BuildingFunction</c> 16 TABLE (the stand-in look) and 8 CAGE (the build menu category).
    /// </summary>
    const int TableFunction = 16, CageFunction = 8;

    /// <summary>
    /// The desk's cost in building materials.
    /// </summary>
    public const int Materials = 10;

    /// <summary>
    /// The duty goal's tier: urgent (3), so a slave on duty goes before its own squad's routines; Self preservation outscores it in a fight.
    /// </summary>
    const int Urgent = 3;

    /// <summary>
    /// The goal's weight in a list, in hundredths.
    /// </summary>
    const int Weight = 100;

    /// <summary>
    /// The desk's build menu text.
    /// </summary>
    public const string Description = "Where an overseer keeps the slave rolls. Give someone the Overseer job here, then open the desk to choose up to five"
        + " cages or poles, each slave's workplaces and its work hours.";

    #endregion

    #region Building

    /// <summary>
    /// The desk, its unlock, the goal and the race lists; only the goal and lists when the game has no look for the desk.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase db)
    {
        if (Look(db) is { } look)
        {
            yield return DeskRecord(db, look);
            if (db.Find(DefaultStart) is { Type: FcsRecordType.Research } start) yield return Unlock(start);
        }

        yield return Goal();
        foreach (var race in db.OfType(FcsRecordType.Race).OrderBy(r => r.StringId, StringComparer.Ordinal)) yield return Listing(race);
    }

    /// <summary>
    /// The desk's look: the imported model's building, else the game's first table.
    /// </summary>
    public static GameRecord? Look(GameDatabase db) =>
        db.Find(DeskLook) is { Type: FcsRecordType.Building } own
            ? own
            : db.OfType(FcsRecordType.Building)
                .Where(b => HasFunction(db, b, TableFunction) && !b.StringId.EndsWith(PrisonerDialogue.FileName, StringComparison.Ordinal))
                .OrderBy(b => b.StringId, StringComparer.Ordinal)
                .FirstOrDefault();

    /// <summary>
    /// The desk: the look's fields and parts with no function, in the cages' build menu category, costing <see cref="Materials"/>.
    /// </summary>
    static FcsRecord DeskRecord(GameDatabase db, GameRecord look)
    {
        var record = RecordCopy.Of(look, Desk, "Overseer Desk");
        record.Id = DeskId;
        foreach (string list in (string[])["functionality", "upgrades to", "produces", "consumes"]) record.References.Remove(list);

        record.Strings["building category"] = CageCategory(db) ?? look.GetString("building category", "INTERIOR");
        record.Strings["building group"] = "";
        record.Strings["Description"] = Description;
        record.Ints["max operators"] = 0;
        record.Ints["build materials"] = Materials;
        if (record.References.GetValueOrDefault("construction") is { Count: > 0 } cost)
            record.References["construction"] = [cost[0] with { Value0 = Materials }];
        return record;
    }

    /// <summary>
    /// The build menu category of the game's first cage, if any.
    /// </summary>
    static string? CageCategory(GameDatabase db) => db.OfType(FcsRecordType.Building)
        .Where(b => HasFunction(db, b, CageFunction))
        .OrderBy(b => b.StringId, StringComparer.Ordinal)
        .Select(b => b.GetString("building category"))
        .FirstOrDefault(c => c.Length > 0);

    /// <summary>
    /// Whether a building's functionality has <paramref name="function"/>.
    /// </summary>
    static bool HasFunction(GameDatabase db, GameRecord building, int function) => building.GetReferences("functionality")
        .Any(r => db.Find(r.TargetStringId) is { Type: FcsRecordType.BuildingFunctionality } f && f.GetInt("function") == function);

    /// <summary>
    /// A change adding the desk to <c>_Default Start</c>'s <c>enable buildings</c>.
    /// </summary>
    static FcsRecord Unlock(GameRecord start)
    {
        var change = new FcsRecord { StringId = start.StringId, RecordType = start.Type, Name = start.Name, Flags = 1 };
        change.References["enable buildings"] = [new FcsReference(Desk, 0, 0, 0)];
        return change;
    }

    #endregion

    #region Goal

    /// <summary>
    /// The duty goal: an urgent task of the mod's own type, aimed at the slave itself.
    /// </summary>
    static FcsRecord Goal()
    {
        var record = new FcsRecord { Id = DeskId + 1, StringId = DutyGoal, Flags = 0x10, Name = "Slave duty", RecordType = FcsRecordType.AiTask };
        record.Ints["enum"] = DutyType;
        record.Ints["classification"] = Urgent;
        record.Ints["targeting"] = 1;
        record.Ints["ending"] = 0;
        return record;
    }

    /// <summary>
    /// A change of a race adding the goal to its <c>AI Goals</c>.
    /// </summary>
    static FcsRecord Listing(GameRecord race)
    {
        var change = new FcsRecord { StringId = race.StringId, RecordType = race.Type, Name = race.Name, Flags = 1 };
        change.References["AI Goals"] = [new FcsReference(DutyGoal, 0, Weight, 0)];
        return change;
    }

    #endregion
}
