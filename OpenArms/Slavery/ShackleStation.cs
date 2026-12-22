using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The Shackle Station (docs/open-arms.md "Enslaving and gear"), made in the late data phase: a smithing bench that makes every grade of irons and
/// nothing else, from the imported model (<c>OpenArms/Structures/shackle-station.glb</c>) or, without it, a copy of the game's Weapon Smith. Its
/// functionality is a copy of the Weapon Smith's (stat, clip, sound, what a Meitou without armour recipes charges) with the irons as its only
/// crafts; the Rusty Irons research unlocks it (<see cref="OpenArmsResearch"/>).
/// </summary>
public static class ShackleStation
{
    #region Ids

    /// <summary>
    /// The station building and its functionality.
    /// </summary>
    public const string Station = "4916-" + PrisonerDialogue.FileName, Function = "4917-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The station's numeric id (its functionality's is the next).
    /// </summary>
    const int StationId = 4916;

    /// <summary>
    /// The building the structure import makes from the station's model (docs/structures.md "What it writes"; block 1 in
    /// <c>Structures/ids.json</c>).
    /// </summary>
    public const string StationLook = "900100-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The station's cost in building materials.
    /// </summary>
    public const int Materials = 10;

    /// <summary>
    /// The station's build menu text.
    /// </summary>
    public static readonly string Description = ModText.Mark("A small forge and anvil for making irons and their locks. Every grade of irons the "
        + "research has taught can be made here, and nothing else.");

    /// <summary>
    /// Ground units (0.1 m) from the model's middle to each use node across its front (local X), and from its middle to the nodes out front
    /// (local +Z, the side the model's open shelf faces): the bench is 1.9 m wide and 0.9 m deep at its 1.25 m height, so the two smiths stand
    /// 0.45 m either side of its middle, 0.4 m clear of its front.
    /// </summary>
    public const float NodeSpread = 4.5f, NodeFront = 8.5f;

    /// <summary>
    /// A use node's turn about Y, in radians: -90 degrees, so its marker (its local -X) points back at the bench from in front of it (local -Z), as
    /// the game's front nodes do.
    /// </summary>
    public const float NodeYaw = -MathF.PI / 2;

    #endregion

    #region Building

    /// <summary>
    /// The station and its functionality; nothing without <paramref name="irons"/>, without a Weapon Smith functionality to copy or without a look.
    /// </summary>
    public static IEnumerable<FcsRecord> Build(GameDatabase db, IReadOnlyList<string> irons)
    {
        if (irons.Count == 0 || Smithing(db) is not { } smithing || Look(db) is not { } look) yield break;

        yield return StationRecord(look);
        yield return FunctionRecord(smithing, irons);
    }

    /// <summary>
    /// The station's look: the imported model's building, else the game's Weapon Smith.
    /// </summary>
    public static GameRecord? Look(GameDatabase db) =>
        db.Find(StationLook) is { Type: FcsRecordType.Building } own ? own : db.Find(IronsSmithy.WeaponSmith) is { Type: FcsRecordType.Building } smith ? smith : null;

    /// <summary>
    /// The game's Weapon Smith functionality, else the first functionality that smiths weapons, in id order.
    /// </summary>
    static GameRecord? Smithing(GameDatabase db) =>
        db.Find(IronsSmithy.WeaponSmithing) is { Type: FcsRecordType.BuildingFunctionality } own
            ? own
            : db.OfType(FcsRecordType.BuildingFunctionality)
                .Where(f => f.ReferenceCount("weapon crafts") > 0)
                .OrderBy(f => f.StringId, StringComparer.Ordinal)
                .FirstOrDefault();

    /// <summary>
    /// The station: the look's fields and parts with the station's functionality, in the mod's build menu category, costing
    /// <see cref="Materials"/>; two use nodes out front when the look is the mod's model (the Weapon Smith's own otherwise).
    /// </summary>
    static FcsRecord StationRecord(GameRecord look)
    {
        var record = RecordCopy.Of(look, Station, ModText.Mark("Shackle Station"));
        record.Id = StationId;
        foreach (string list in (string[])["upgrades to", "produces", "consumes"]) record.References.Remove(list);

        record.References["functionality"] = [new FcsReference(Function, 0, 0, 0)];
        record.Strings["building category"] = SlaveGear.BuildCategory;
        record.Strings["building group"] = "";
        record.Strings["Description"] = ModText.Get(Description);
        record.Ints["max operators"] = -1;
        record.Ints["build materials"] = Materials;
        if (record.References.GetValueOrDefault("construction") is { Count: > 0 } cost)
            record.References["construction"] = [cost[0] with { Value0 = Materials }];
        if (look.StringId == StationLook) UseNodes(record);
        return record;
    }

    /// <summary>
    /// Two use nodes side by side in front of the bench (<see cref="NodeSpread"/>, <see cref="NodeFront"/>), in place of any the look had, in the
    /// record's own units (the game multiplies node positions by the building's <c>scale</c>).
    /// </summary>
    static void UseNodes(FcsRecord station)
    {
        station.Instances.RemoveAll(i => i.Target == Overseeing.DeskRecords.UseNode);

        float scale = station.Floats.GetValueOrDefault("scale", 1);
        if (scale <= 0) scale = 1;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, NodeYaw);
        foreach (float side in (float[])[-NodeSpread, NodeSpread])
        {
            var at = new Vector3(side, 0, NodeFront) / scale;
            station.Instances.Add(new FcsInstance { Id = $"smith{station.Instances.Count + 1}", Target = Overseeing.DeskRecords.UseNode, Position = at, Rotation = turn });
        }
    }

    /// <summary>
    /// The station's functionality: a copy of <paramref name="smithing"/> whose only crafts are the irons.
    /// </summary>
    static FcsRecord FunctionRecord(GameRecord smithing, IReadOnlyList<string> irons)
    {
        var record = RecordCopy.Of(smithing, Function, "shackle smith");
        record.Id = StationId + 1;
        foreach (string list in record.References.Keys.Where(k => k.EndsWith(" crafts", StringComparison.Ordinal)).ToList()) record.References.Remove(list);

        record.References["armour crafts"] = [.. irons.Select(i => new FcsReference(i, 0, 0, 0))];
        return record;
    }

    #endregion
}
