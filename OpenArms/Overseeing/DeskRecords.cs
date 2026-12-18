using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;

namespace OpenArms.Overseeing;

/// <summary>
/// The overseer desk's records (docs/open-arms.md "Overseer desk"), made in the late data phase: the desk building, from the imported model
/// (<c>OpenArms/Structures/overseer-desk.glb</c>) or, without it, a copy of the game's first table (<see cref="OpenArmsResearch"/> unlocks it), a
/// resource storage that takes only shackles, so haulers can stock it for the capturers (docs/open-arms.md "Capturing"); the slave duty goal, listed in every race's <c>AI Goals</c> so any slave can weigh it (its desire is 0 but for the slaves a desk runs).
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
    /// <c>BuildingFunction</c> 16 TABLE (the stand-in look).
    /// </summary>
    const int TableFunction = 16;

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
    public static readonly string Description = ModText.Mark("Where an overseer keeps the slave rolls. Give someone the Overseer job here, then open the desk "
        + "to choose up to five cages or poles, each slave's workplaces and its work hours. Its drawer holds shackles for the capturers.");

    /// <summary>
    /// How many pairs of the biggest shackles the desk's drawer holds: <see cref="DrawerColumns"/> by <see cref="DrawerRows"/>.
    /// </summary>
    public const int DrawerColumns = 5, DrawerRows = 2;

    /// <summary>
    /// The game's use node (NODE_USE, node type 4): the build ghost draws its green figure and arrow (engine docs, "Usage node markers").
    /// </summary>
    public const string UseNode = "1183-gamedata.base";

    /// <summary>
    /// Ground units each use node sits beside the overseer's spot, across the desk (local X): the game takes a building's position marker from
    /// its use nodes only with two or more, so haulers stocking the drawer come round to the overseer's side too.
    /// </summary>
    public const float NodeSpread = 3;

    /// <summary>
    /// A use node's turn about Y, in radians: +90 degrees, so its marker (its local -X) points at the desk from behind it (local +Z), as the
    /// game's front nodes turn -90 degrees to point back at -Z.
    /// </summary>
    public const float NodeYaw = MathF.PI / 2;

    #endregion

    #region Building

    /// <summary>
    /// The desk, the goal and the race lists; only the goal and lists when the game has no look for the desk. The desk's drawer takes
    /// <paramref name="shackles"/> (string ids of locked ARMOUR), the game's and Open Arms' own.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase db, IReadOnlyList<string>? shackles = null)
    {
        if (Look(db) is { } look) yield return DeskRecord(db, look, shackles ?? []);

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
    /// The desk: the look's fields and parts with no function, in the mod's build menu category, costing <see cref="Materials"/>.
    /// </summary>
    static FcsRecord DeskRecord(GameDatabase db, GameRecord look, IReadOnlyList<string> shackles)
    {
        var record = RecordCopy.Of(look, Desk, ModText.Mark("Overseer Desk"));
        record.Id = DeskId;
        foreach (string list in (string[])["functionality", "upgrades to", "produces", "consumes"]) record.References.Remove(list);

        record.Strings["building category"] = Slavery.SlaveGear.BuildCategory;
        record.Strings["building group"] = "";
        record.Strings["Description"] = ModText.Get(Description);
        record.Ints["max operators"] = 0;
        record.Ints["build materials"] = Materials;
        if (record.References.GetValueOrDefault("construction") is { Count: > 0 } cost)
            record.References["construction"] = [cost[0] with { Value0 = Materials }];
        Drawer(db, record, shackles);
        UseNodes(record);
        return record;
    }

    /// <summary>
    /// The overseer's place behind the desk (<see cref="DeskSpot"/>), as two use nodes in place of any the look had, in the record's own units (the
    /// game multiplies node positions by the building's <c>scale</c>).
    /// </summary>
    static void UseNodes(FcsRecord desk)
    {
        desk.Instances.RemoveAll(i => i.Target == UseNode);

        float scale = desk.Floats.GetValueOrDefault("scale", 1);
        if (scale <= 0) scale = 1;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, NodeYaw);
        foreach (float side in (float[])[-NodeSpread, NodeSpread])
        {
            var at = new Vector3(side, 0, -DeskSpot.Behind) / scale;
            desk.Instances.Add(new FcsInstance { Id = $"overseer{desk.Instances.Count + 1}", Target = UseNode, Position = at, Rotation = turn });
        }
    }

    /// <summary>
    /// The drawer: the game's resource storage functionality (function 2, the one class that reads <c>limit inventory</c>), ARMOUR only, the
    /// shackles listed, room for <see cref="DrawerColumns"/> x <see cref="DrawerRows"/> of the biggest. Nothing without a resource storage to name.
    /// </summary>
    static void Drawer(GameDatabase db, FcsRecord desk, IReadOnlyList<string> shackles)
    {
        if (shackles.Count == 0 || ResourceStorage(db) is not { } storage) return;

        desk.References["functionality"] = [new FcsReference(storage.StringId, 0, 0, 0)];
        desk.References["limit inventory"] = [.. shackles.Select(s => new FcsReference(s, 0, 0, 0))];
        desk.Ints["itemtype limit"] = (int)FcsRecordType.Armour;
        desk.Bools["has inventory"] = true;
        desk.Floats["stackable bonus mult"] = 1;
        desk.Strings["inventory content name"] = "Shackles";

        var sizes = shackles.Select(db.Find).OfType<GameRecord>().ToList();
        int width = sizes.Count == 0 ? 2 : sizes.Max(s => Math.Max(1, s.GetInt("inventory footprint width", 1)));
        int height = sizes.Count == 0 ? 2 : sizes.Max(s => Math.Max(1, s.GetInt("inventory footprint height", 1)));
        desk.Ints["storage size width"] = width * DrawerColumns;
        desk.Ints["storage size height"] = height * DrawerRows;
    }

    /// <summary>
    /// The game's first resource storage functionality (<c>function</c> 2), in id order.
    /// </summary>
    static GameRecord? ResourceStorage(GameDatabase db) => db.OfType(FcsRecordType.BuildingFunctionality)
        .Where(f => f.GetInt("function") == MachineData.ResourceStorageFunction)
        .OrderBy(f => f.StringId, StringComparer.Ordinal)
        .FirstOrDefault();

    /// <summary>
    /// The string ids of every locked ARMOUR: the game's and other mods' shackles in <paramref name="db"/>, and <paramref name="added"/>'s.
    /// </summary>
    public static List<string> Shackles(GameDatabase db, IEnumerable<FcsRecord> added) =>
    [
        .. db.OfType(FcsRecordType.Armour).Where(a => a.GetBool("is locked")).Select(a => a.StringId)
            .Concat(added.Where(r => !r.IsModified && r.RecordType == FcsRecordType.Armour && r.Bools.GetValueOrDefault("is locked")).Select(r => r.StringId))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>
    /// Whether a building's functionality has <paramref name="function"/>.
    /// </summary>
    static bool HasFunction(GameDatabase db, GameRecord building, int function) => building.GetReferences("functionality")
        .Any(r => db.Find(r.TargetStringId) is { Type: FcsRecordType.BuildingFunctionality } f && f.GetInt("function") == function);

    #endregion

    #region Goal

    /// <summary>
    /// The duty goal: an urgent task of the mod's own type, aimed at the slave itself.
    /// </summary>
    static FcsRecord Goal()
    {
        var record = new FcsRecord { Id = DeskId + 1, StringId = DutyGoal, Flags = 0x10, Name = ModText.Get("Slave duty"), RecordType = FcsRecordType.AiTask };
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
