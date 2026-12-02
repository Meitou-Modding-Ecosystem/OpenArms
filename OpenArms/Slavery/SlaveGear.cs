using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The gear of slavery (docs/open-arms.md "Enslaving and gear"), made in the late data phase from the game's own records so any mod's look and
/// costs carry over: leg irons in four grades (copies of the game's prisoner shackles with their own lock level and hardness, sold wherever those
/// are), the same four grades for races that wear no shoes (copies of the game's hive prisoner shackles, worn on the body), and in the mod's own build menu category a prisoner pole, a travel pole for caravans that costs one building material, and four
/// grades of cage (their own lock bonus, hardness and cost), copied from the game's cage and pole and unlocked by the mod's own research.
/// </summary>
public static class SlaveGear
{
    #region Grades

    /// <summary>
    /// One grade of leg irons: name, lock level, hardness, how much they slow the wearer, value.
    /// </summary>
    public sealed record IronsGrade(string Name, int LockLevel, float Hardness, float Athletics, int Value);

    /// <summary>
    /// One grade of cage: name, lock level bonus, hardness and cost, each relative to the game's cage.
    /// </summary>
    public sealed record CageGrade(string Name, int LockBonus, float HardnessFactor, float CostFactor);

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
    /// The names of the irons for races that wear no shoes, in the order of <see cref="Irons"/>.
    /// </summary>
    public static readonly string[] HiveIrons = ["Rusty Hive Irons", "Hive Irons", "Heavy Hive Irons", "Masterwork Hive Irons"];

    /// <summary>
    /// The cage grades, weakest first; the plain one is as the game's cage.
    /// </summary>
    public static readonly CageGrade[] CageGrades =
    [
        new("Crude Prisoner Cage", -40, 0.5f, 0.5f),
        new("Prisoner Cage", 0, 1, 1),
        new("Reinforced Prisoner Cage", 15, 1.5f, 1.5f),
        new("Iron Prisoner Cage", 25, 2.5f, 2.5f),
    ];

    /// <summary>
    /// The build menu category of the desk, the poles and the cages, so other mods reorganising the game's categories leave them together.
    /// </summary>
    public const string BuildCategory = "OPEN ARMS";

    /// <summary>
    /// The prisoner pole's and the travel pole's names.
    /// </summary>
    public const string PrisonerPole = "Prisoner Pole", TravelPole = "Travel Prisoner Pole";

    /// <summary>
    /// The poles' and the first cage grade's numbers: fixed, so a save finds the same building whatever other mods load.
    /// </summary>
    public const int PoleId = 4910, TravelPoleId = 4911, FirstCageId = 4912;

    /// <summary>
    /// The travel pole's record.
    /// </summary>
    public const string TravelPoleRecord = "4911-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The game's Prisoner Cage and Prisoner Pole, the looks the copies take when they are there (else the first cage, and the first with "Pole"
    /// in its name).
    /// </summary>
    const string VanillaCage = "1783-gamedata.base", VanillaPole = "18913-small_changes_otto.mod";

    /// <summary>
    /// Building materials the travel pole costs.
    /// </summary>
    public const int TravelPoleCost = 1;

    /// <summary>
    /// <c>BuildingFunction</c> 8 CAGE: cages and prisoner poles.
    /// </summary>
    const int CageFunction = 8;

    /// <summary>
    /// The first number of the leg irons' record ids, clear of the conversation's.
    /// </summary>
    const int FirstId = 5000;

    /// <summary>
    /// The first number of the hive irons' record ids, after the leg irons'.
    /// </summary>
    const int FirstHiveId = 5004;

    /// <summary>
    /// The game's hive prisoner shackles' string id: the pair the game puts on a race that wears no shoes.
    /// </summary>
    const string VanillaHiveShackles = "SHACKLES-BODY";

    #endregion

    #region Building

    /// <summary>
    /// The gear's records and the changes that sell it. Nothing when the game has no shackles or cages to copy.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db)
    {
        var records = new List<FcsRecord>();
        int next = FirstId;

        if (Shackles(db) is { } shackles)
        {
            var irons = Irons.Select(g => LegIrons(shackles, g, Id(next++))).ToList();
            records.AddRange(irons);
            records.AddRange(Sold(db, shackles, irons));
        }

        if (HiveShackles(db) is { } hive)
        {
            var irons = Irons.Select((g, i) => LegIrons(hive, g with { Name = HiveIrons[i] }, Id(FirstHiveId + i), "body")).ToList();
            records.AddRange(irons);
            records.AddRange(Sold(db, hive, irons));
        }

        AddCages(db, records);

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
    /// The game's hive prisoner shackles, worn on the body by a race that wears no shoes: <c>SHACKLES-BODY</c>, else the first locked ARMOUR with
    /// "Hive" and "Shackles" in its name that isn't faulty.
    /// </summary>
    public static GameRecord? HiveShackles(GameDatabase db)
    {
        var locked = db.OfType(FcsRecordType.Armour).Where(a => a.GetBool("is locked")).ToList();
        return locked.FirstOrDefault(a => a.StringId == VanillaHiveShackles)
            ?? locked.FirstOrDefault(a => a.Name.Contains("Hive", StringComparison.OrdinalIgnoreCase)
                && a.Name.Contains("Shackles", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("Faulty", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// One grade of irons: a copy of the shackles with the grade's lock, hardness, weight and value; <paramref name="worn"/> names where they go.
    /// </summary>
    static FcsRecord LegIrons(GameRecord shackles, IronsGrade grade, string id, string worn = "legs")
    {
        var record = RecordCopy.Of(shackles, id, grade.Name);
        record.Ints["lock level"] = grade.LockLevel;
        record.Floats["hardness"] = grade.Hardness;
        record.Floats["athletics mult"] = grade.Athletics;
        record.Ints["value"] = grade.Value;
        record.Strings["description"] = $"Locked irons for a prisoner's {worn}. Lock level {grade.LockLevel}, hardness {grade.Hardness:0}.";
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
    /// The copies of the game's cage and pole under their fixed ids (<see cref="OpenArmsResearch"/> unlocks them).
    /// </summary>
    static void AddCages(GameDatabase db, List<FcsRecord> records)
    {
        var cages = Cages(db);
        if (cages.Count == 0) return;

        var cage = cages.FirstOrDefault(c => c.StringId == VanillaCage) ?? cages[0];
        var pole = cages.FirstOrDefault(c => c.StringId == VanillaPole)
            ?? cages.FirstOrDefault(c => c.Name.Contains("Pole", StringComparison.OrdinalIgnoreCase))
            ?? cage;

        var copies = new List<FcsRecord>
        {
            Placed(RecordCopy.Of(pole, Id(PoleId), PrisonerPole)),
            Travel(pole, Id(TravelPoleId)),
        };
        copies.AddRange(CageGrades.Select((g, i) => GradedCage(cage, g, Id(FirstCageId + i))));
        records.AddRange(copies);
    }

    /// <summary>
    /// The buildings of other mods with a cage functionality, in id order.
    /// </summary>
    static List<GameRecord> Cages(GameDatabase db) => [.. db.OfType(FcsRecordType.Building)
        .Where(b => IsCage(db, b) && !b.StringId.EndsWith(PrisonerDialogue.FileName, StringComparison.Ordinal))
        .OrderBy(b => b.StringId, StringComparer.Ordinal)];

    /// <summary>
    /// A record id of the mod's file.
    /// </summary>
    static string Id(int number) => $"{number}-{PrisonerDialogue.FileName}";

    /// <summary>
    /// A building in the mod's own build menu category, a row of its own, with nothing it upgrades to.
    /// </summary>
    static FcsRecord Placed(FcsRecord record)
    {
        record.Strings["building category"] = BuildCategory;
        record.Strings["building group"] = "";
        record.References.Remove("upgrades to");
        return record;
    }

    /// <summary>
    /// A building whose functionality is a cage's.
    /// </summary>
    public static bool IsCage(GameDatabase db, GameRecord building) => building.ReferenceLists
        .SelectMany(building.GetReferences)
        .Any(r => db.Find(r.TargetStringId) is { Type: FcsRecordType.BuildingFunctionality } f && f.GetInt("function") == CageFunction);

    /// <summary>
    /// One grade of the cage, with the grade's lock bonus, hardness and cost.
    /// </summary>
    static FcsRecord GradedCage(GameRecord cage, CageGrade grade, string id)
    {
        var record = Placed(RecordCopy.Of(cage, id, grade.Name));
        record.Ints["lock level bonus"] = cage.GetInt("lock level bonus") + grade.LockBonus;
        record.Floats["hardness"] = MathF.Max(1, cage.GetFloat("hardness", 20) * grade.HardnessFactor);
        Cost(record, cage, grade.CostFactor);
        return record;
    }

    /// <summary>
    /// The travel pole: a pole for the road, one building material, as weak as a crude cage.
    /// </summary>
    static FcsRecord Travel(GameRecord pole, string id)
    {
        var record = Placed(RecordCopy.Of(pole, id, TravelPole));
        record.Ints["lock level bonus"] = pole.GetInt("lock level bonus") + CageGrades[0].LockBonus;
        record.Floats["hardness"] = MathF.Max(1, pole.GetFloat("hardness", 20) * CageGrades[0].HardnessFactor);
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

    #endregion
}
