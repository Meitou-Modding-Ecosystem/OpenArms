using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The gear of slavery (docs/open-arms.md "Enslaving and gear"), made in the late data phase from the game's own records so any mod's look and
/// costs carry over: leg irons in four grades (copies of the game's prisoner shackles with their own lock level and hardness, sold wherever those
/// are), cages and poles in three grades beside each one the player can build (their own lock bonus, hardness and cost, unlocked by the same
/// research), and a travel pole for caravans that costs one building material.
/// </summary>
public static class SlaveGear
{
    #region Grades

    /// <summary>
    /// One grade of leg irons: name, lock level, hardness, how much they slow the wearer, value.
    /// </summary>
    public sealed record IronsGrade(string Name, int LockLevel, float Hardness, float Athletics, int Value);

    /// <summary>
    /// One grade of cage: name prefix, lock level bonus, hardness and cost, each relative to the game's cage.
    /// </summary>
    public sealed record CageGrade(string Prefix, int LockBonus, float HardnessFactor, float CostFactor);

    /// <summary>
    /// The leg irons, weakest first. Better irons are harder to pick, cut and break.
    /// </summary>
    public static readonly IronsGrade[] Irons =
    [
        new("Rusty Leg Irons", 10, 10, 0.9f, 60),
        new("Leg Irons", 35, 30, 0.85f, 250),
        new("Heavy Leg Irons", 60, 50, 0.75f, 600),
        new("Masterwork Leg Irons", 85, 75, 0.85f, 1500),
    ];

    /// <summary>
    /// The cage grades beside the game's own (which stays as the standard one).
    /// </summary>
    public static readonly CageGrade[] Cages =
    [
        new("Crude", -40, 0.5f, 0.5f),
        new("Reinforced", 15, 1.5f, 1.5f),
        new("Iron", 25, 2.5f, 2.5f),
    ];

    /// <summary>
    /// The travel pole's name and cost in building materials.
    /// </summary>
    public const string TravelPole = "Travel Prisoner Pole";

    /// <summary>
    /// Building materials the travel pole costs.
    /// </summary>
    public const int TravelPoleCost = 1;

    /// <summary>
    /// <c>BuildingFunction</c> 8 CAGE: cages and prisoner poles.
    /// </summary>
    const int CageFunction = 8;

    /// <summary>
    /// The first number of the gear's record ids, clear of the conversation's.
    /// </summary>
    const int FirstId = 5000;

    #endregion

    #region Building

    /// <summary>
    /// The gear's records and the changes that sell and unlock it. Nothing when the game has no shackles or cages to copy.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db)
    {
        var records = new List<FcsRecord>();
        int next = FirstId;
        string Id() => $"{next++}-{PrisonerDialogue.FileName}";

        if (Shackles(db) is { } shackles)
        {
            var irons = Irons.Select(g => LegIrons(shackles, g, Id())).ToList();
            records.AddRange(irons);
            records.AddRange(Sold(db, shackles, irons));
        }

        var unlocks = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var cage in BuildableCages(db, out var enabledBy))
        {
            var copies = Cages.Select(g => GradedCage(cage, g, Id())).ToList();
            if (cage.Name.Contains("Pole", StringComparison.OrdinalIgnoreCase) && !records.Any(r => r.Name == TravelPole))
                copies.Add(Travel(cage, Id()));
            records.AddRange(copies);
            foreach (var research in enabledBy[cage.StringId]) Unlocks(unlocks, research).AddRange(copies.Select(c => c.StringId));
        }

        records.AddRange(unlocks.Select(u => Unlock(db, u.Key, u.Value)));
        foreach (var record in records.Where(r => !r.IsModified)) record.Id = int.Parse(record.StringId[..record.StringId.IndexOf('-')]);
        return records;
    }

    /// <summary>
    /// The game's prisoner shackles: the locked ARMOUR named "Prisoner Shackles", else the first locked ARMOUR with "Shackles" in its name that
    /// isn't faulty or a hive one.
    /// </summary>
    public static GameRecord? Shackles(GameDatabase db)
    {
        var locked = db.OfType(FcsRecordType.Armour).Where(a => a.GetBool("is locked")).ToList();
        return locked.FirstOrDefault(a => a.Name == "Prisoner Shackles")
            ?? locked.FirstOrDefault(a => a.Name.Contains("Shackles", StringComparison.OrdinalIgnoreCase)
                && !a.Name.Contains("Faulty", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("Hive", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// One grade of leg irons: a copy of the shackles with the grade's lock, hardness, weight on the legs and value.
    /// </summary>
    static FcsRecord LegIrons(GameRecord shackles, IronsGrade grade, string id)
    {
        var record = RecordCopy.Of(shackles, id, grade.Name);
        record.Ints["lock level"] = grade.LockLevel;
        record.Floats["hardness"] = grade.Hardness;
        record.Floats["athletics mult"] = grade.Athletics;
        record.Ints["value"] = grade.Value;
        record.Strings["description"] = $"Locked irons for a prisoner's legs. Lock level {grade.LockLevel}, hardness {grade.Hardness:0}.";
        return record;
    }

    /// <summary>
    /// Changes that put the irons on every vendor list selling the shackles, in the same list with the same values.
    /// </summary>
    static IEnumerable<FcsRecord> Sold(GameDatabase db, GameRecord shackles, List<FcsRecord> irons)
    {
        foreach (var vendor in db.OfType(FcsRecordType.VendorList))
        {
            var change = new FcsRecord { StringId = vendor.StringId, RecordType = vendor.Type, Name = vendor.Name, Flags = 1 };
            foreach (var list in vendor.ReferenceLists)
            {
                if (vendor.GetReferences(list).FirstOrDefault(r => r.TargetStringId == shackles.StringId) is not { TargetStringId: not null } entry) continue;
                var v = entry.Values;
                change.References[list] = [.. irons.Select(i => new FcsReference(i.StringId, v.Value0, v.Value1, v.Value2))];
            }
            if (change.References.Count > 0) yield return change;
        }
    }

    /// <summary>
    /// The cages and poles the player can build (a research enables them), in id order, with the researches enabling each.
    /// </summary>
    static List<GameRecord> BuildableCages(GameDatabase db, out Dictionary<string, List<string>> enabledBy)
    {
        enabledBy = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var research in db.OfType(FcsRecordType.Research))
        {
            foreach (var building in research.GetReferences("enable buildings"))
                Unlocks(enabledBy, building.TargetStringId).Add(research.StringId);
        }

        var known = enabledBy;
        return [.. db.OfType(FcsRecordType.Building)
            .Where(b => known.ContainsKey(b.StringId) && IsCage(db, b) && !b.StringId.EndsWith(PrisonerDialogue.FileName, StringComparison.Ordinal))
            .OrderBy(b => b.StringId, StringComparer.Ordinal)];
    }

    /// <summary>
    /// A building whose functionality is a cage's.
    /// </summary>
    static bool IsCage(GameDatabase db, GameRecord building) => building.ReferenceLists
        .SelectMany(building.GetReferences)
        .Any(r => db.Find(r.TargetStringId) is { Type: FcsRecordType.BuildingFunctionality } f && f.GetInt("function") == CageFunction);

    /// <summary>
    /// One grade of a cage: in the original's build group, with the grade's lock bonus, hardness and cost.
    /// </summary>
    static FcsRecord GradedCage(GameRecord cage, CageGrade grade, string id)
    {
        var record = RecordCopy.Of(cage, id, $"{grade.Prefix} {cage.Name}");
        record.Strings["building group"] = cage.GetString("building group", cage.Name);
        record.Ints["lock level bonus"] = cage.GetInt("lock level bonus") + grade.LockBonus;
        record.Floats["hardness"] = MathF.Max(1, cage.GetFloat("hardness", 20) * grade.HardnessFactor);
        Cost(record, cage, grade.CostFactor);
        return record;
    }

    /// <summary>
    /// The travel pole: a pole for the road, one building material, as weak as a crude one.
    /// </summary>
    static FcsRecord Travel(GameRecord pole, string id)
    {
        var record = RecordCopy.Of(pole, id, TravelPole);
        record.Strings["building group"] = pole.GetString("building group", pole.Name);
        record.Ints["lock level bonus"] = pole.GetInt("lock level bonus") + Cages[0].LockBonus;
        record.Floats["hardness"] = MathF.Max(1, pole.GetFloat("hardness", 20) * Cages[0].HardnessFactor);
        record.Ints["build materials"] = TravelPoleCost;
        record.References.Remove("construction");
        return record;
    }

    /// <summary>
    /// Scales a copy's cost: its building materials and each <c>construction</c> item's amount, at least one of each.
    /// </summary>
    static void Cost(FcsRecord record, GameRecord original, float factor)
    {
        if (original.Ints.ContainsKey("build materials"))
            record.Ints["build materials"] = Math.Max(1, (int)MathF.Round(original.GetInt("build materials") * factor));
        if (record.References.TryGetValue("construction", out var items))
            record.References["construction"] = [.. items.Select(i => i with { Value0 = Math.Max(1, (int)MathF.Round(i.Value0 * factor)) })];
    }

    /// <summary>
    /// A change that adds the copies to a research's <c>enable buildings</c>.
    /// </summary>
    static FcsRecord Unlock(GameDatabase db, string research, List<string> buildings)
    {
        var record = db.Find(research)!;
        var change = new FcsRecord { StringId = research, RecordType = record.Type, Name = record.Name, Flags = 1 };
        change.References["enable buildings"] = [.. buildings.Select(b => new FcsReference(b, 0, 0, 0))];
        return change;
    }

    /// <summary>
    /// The list under a key, made on first use.
    /// </summary>
    static List<string> Unlocks(Dictionary<string, List<string>> map, string key)
    {
        if (!map.TryGetValue(key, out var list)) map[key] = list = [];
        return list;
    }

    #endregion
}
