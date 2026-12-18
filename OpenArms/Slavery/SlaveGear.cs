using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The gear of slavery (docs/open-arms.md "Enslaving and gear"), made in the late data phase from the game's own records so any mod's look and
/// look carries over: leg irons in four grades (copies of the game's prisoner shackles with their own lock level, hardness and recipe, sold wherever
/// those are and made at the Weapon Smith, <see cref="IronsSmithy"/>), the same four grades for races that wear no shoes (copies of the game's hive
/// prisoner shackles, worn on the body), and in the mod's own build menu category a prisoner pole, a travel pole for caravans that costs one
/// building material, and four grades of cage (their own lock bonus, hardness and cost), copied from the game's cage and pole and unlocked by the
/// mod's own research.
/// </summary>
public static class SlaveGear
{
    #region Grades

    /// <summary>
    /// One item of a recipe or a building's cost: the item and how many.
    /// </summary>
    public sealed record Material(string Item, int Count);

    /// <summary>
    /// One grade of leg irons: name, lock level, hardness, how much they slow the wearer, value and what a pair is made of: at most two items, one
    /// of each (the game draws each <c>ingredients</c> item of an armour at its total coverage / 100, 1 for the irons, whatever the amount).
    /// </summary>
    public sealed record IronsGrade(string Name, int LockLevel, float Hardness, float Athletics, int Value, Material[] Recipe);

    /// <summary>
    /// What a building costs: building materials and the other items.
    /// </summary>
    public sealed record BuildCost(int BuildMaterials, Material[] Items);

    /// <summary>
    /// One grade of cage: name, lock level bonus and hardness relative to the game's cage, and its own cost (null: the game's cage's).
    /// </summary>
    public sealed record CageGrade(string Name, int LockBonus, float HardnessFactor, BuildCost? Cost);

    /// <summary>
    /// The game's metals the irons and cages are made of.
    /// </summary>
    public const string Copper = "42158-gamedata.base", IronPlates = "42159-gamedata.base", CopperAlloyPlates = "42160-gamedata.base",
        SteelBars = "579-gamedata.base";

    /// <summary>
    /// The names the metals go by, for a game whose records carry other ids.
    /// </summary>
    static readonly Dictionary<string, string> MaterialNames = new(StringComparer.Ordinal)
    {
        [Copper] = "Copper",
        [IronPlates] = "Iron Plates",
        [CopperAlloyPlates] = "Copper Alloy Plates",
        [SteelBars] = "Steel bars",
    };

    /// <summary>
    /// The leg irons, weakest first. Better irons are harder to pick, cut and break.
    /// </summary>
    public static readonly IronsGrade[] Irons =
    [
        new(ModText.Mark("Rusty Leg Irons"), 10, 10, 0.9f, 60, [new(IronPlates, 1)]),
        new(ModText.Mark("Leg Irons"), 35, 30, 0.85f, 250, [new(Copper, 1), new(IronPlates, 1)]),
        new(ModText.Mark("Heavy Leg Irons"), 60, 50, 0.75f, 600, [new(CopperAlloyPlates, 1), new(IronPlates, 1)]),
        new(ModText.Mark("Masterwork Leg Irons"), 85, 75, 0.85f, 1500, [new(SteelBars, 1), new(CopperAlloyPlates, 1)]),
    ];

    /// <summary>
    /// The names of the irons for races that wear no shoes, in the order of <see cref="Irons"/>.
    /// </summary>
    public static readonly string[] HiveIrons =
        [ModText.Mark("Rusty Hive Irons"), ModText.Mark("Hive Irons"), ModText.Mark("Heavy Hive Irons"), ModText.Mark("Masterwork Hive Irons")];

    /// <summary>
    /// The cage grades, weakest first; the plain one is as the game's cage.
    /// </summary>
    public static readonly CageGrade[] CageGrades =
    [
        new(ModText.Mark("Crude Prisoner Cage"), -40, 0.5f, new(1, [new(Copper, 1)])),
        new(ModText.Mark("Prisoner Cage"), 0, 1, null),
        new(ModText.Mark("Reinforced Prisoner Cage"), 15, 1.5f, new(1, [new(IronPlates, 1)])),
        new(ModText.Mark("Iron Prisoner Cage"), 25, 2.5f, new(2, [new(IronPlates, 2), new(CopperAlloyPlates, 1)])),
    ];

    /// <summary>
    /// The build menu category of the desk, the poles and the cages, so other mods reorganising the game's categories leave them together.
    /// </summary>
    public const string BuildCategory = "OPEN ARMS";

    /// <summary>
    /// The prisoner pole's and the travel pole's names.
    /// </summary>
    public static readonly string PrisonerPole = ModText.Mark("Prisoner Pole"), TravelPole = ModText.Mark("Travel Prisoner Pole");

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
            var irons = Irons.Select(g => LegIrons(db, shackles, g, Id(next++))).ToList();
            records.AddRange(irons);
            records.AddRange(Sold(db, shackles, irons));
        }

        if (HiveShackles(db) is { } hive)
        {
            var irons = Irons.Select((g, i) => LegIrons(db, hive, g with { Name = HiveIrons[i] }, Id(FirstHiveId + i), "body")).ToList();
            records.AddRange(irons);
            records.AddRange(Sold(db, hive, irons));
        }

        AddCages(db, records);

        foreach (var record in records.Where(r => !r.IsModified)) record.Id = int.Parse(record.StringId[..record.StringId.IndexOf('-')]);
        return records;
    }

    /// <summary>
    /// The graded irons among <paramref name="gear"/>, leg irons then hive irons (not the slaver's irons, which no smith makes).
    /// </summary>
    public static List<string> Made(IEnumerable<FcsRecord> gear) => [.. gear
        .Where(r => !r.IsModified && r.RecordType == FcsRecordType.Armour)
        .Select(r => r.StringId)];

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
    /// One grade of irons: a copy of the shackles with the grade's lock, hardness, weight, value and recipe (each item's <c>ingredients</c> v0 a
    /// hundred per unit); <paramref name="worn"/> names where they go.
    /// </summary>
    static FcsRecord LegIrons(GameDatabase db, GameRecord shackles, IronsGrade grade, string id, string worn = "legs")
    {
        var record = RecordCopy.Of(shackles, id, grade.Name);
        record.Ints["lock level"] = grade.LockLevel;
        record.Floats["hardness"] = grade.Hardness;
        record.Floats["athletics mult"] = grade.Athletics;
        record.Ints["value"] = grade.Value;
        record.Strings["description"] = ModText.Format(worn == "body"
            ? ModText.Mark("Locked irons for a prisoner's body. Lock level {1}, hardness {2}.")
            : ModText.Mark("Locked irons for a prisoner's legs. Lock level {1}, hardness {2}."), grade.LockLevel, grade.Hardness.ToString("0"));

        if (worn == "body")
        {
            // Body irons go on any prisoner, as the fallback for leg irons: no race limit.
            record.References.Remove("races");
            record.References.Remove("races exclude");
        }

        var recipe = Present(db, grade.Recipe);
        if (recipe.Count > 0) record.References["ingredients"] = [.. recipe.Select(m => new FcsReference(m.Item, m.Count * 100, 0, 0))];
        else record.References.Remove("ingredients");
        return record;
    }

    /// <summary>
    /// The materials the game has, each under its id there: the game's own id, else the first ITEM of its name; one the game lacks is left out.
    /// </summary>
    public static List<Material> Present(GameDatabase db, IEnumerable<Material> materials) => [.. materials
        .Select(m => Item(db, m.Item) is { } item ? m with { Item = item } : null)
        .OfType<Material>()];

    /// <summary>
    /// A metal's id in the game: its own, else the first ITEM by its name.
    /// </summary>
    static string? Item(GameDatabase db, string id) => db.Find(id) is { Type: FcsRecordType.Item } item
        ? item.StringId
        : db.OfType(FcsRecordType.Item).FirstOrDefault(i => i.Name == MaterialNames.GetValueOrDefault(id))?.StringId;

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
        copies.AddRange(CageGrades.Select((g, i) => GradedCage(db, cage, g, Id(FirstCageId + i))));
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
    static FcsRecord GradedCage(GameDatabase db, GameRecord cage, CageGrade grade, string id)
    {
        var record = Placed(RecordCopy.Of(cage, id, grade.Name));
        record.Ints["lock level bonus"] = cage.GetInt("lock level bonus") + grade.LockBonus;
        record.Floats["hardness"] = MathF.Max(1, cage.GetFloat("hardness", 20) * grade.HardnessFactor);
        if (grade.Cost is { } cost) Cost(db, record, cost);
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
    /// Gives a copy its own cost: its building materials and, in place of the original's, the <c>construction</c> items the game has.
    /// </summary>
    static void Cost(GameDatabase db, FcsRecord record, BuildCost cost)
    {
        record.Ints["build materials"] = cost.BuildMaterials;
        var items = Present(db, cost.Items);
        if (items.Count > 0) record.References["construction"] = [.. items.Select(m => new FcsReference(m.Item, m.Count, 0, 0))];
        else record.References.Remove("construction");
    }

    #endregion
}
