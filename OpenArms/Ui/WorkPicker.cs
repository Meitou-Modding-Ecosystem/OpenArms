using Meitou.Data.Gameplay.Bodies;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// One row of the work picker: the workplace's site id and its caption.
/// </summary>
public sealed record WorkRow(string Id, string Caption);

/// <summary>
/// What the overseer desk's work picker lists (docs/open-arms.md "Overseer desk"): every workplace in the desk's reach, sorted by name, each with
/// the pen slave's level in the skill its work uses.
/// </summary>
public static class WorkPicker
{
    /// <summary>
    /// The rows for <paramref name="workplaces"/>, sorted by name (then by site id), for a slave with <paramref name="skills"/> (null: unknown).
    /// </summary>
    public static List<WorkRow> Rows(IEnumerable<Choice> workplaces, IReadOnlyDictionary<StatsEnumerated, float>? skills) => [.. workplaces
        .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
        .ThenBy(w => w.Id, StringComparer.Ordinal)
        .Select(w => new WorkRow(w.Id, Caption(w, skills)))];

    /// <summary>
    /// The rows the picker lists for <paramref name="search"/>: <see cref="Rows"/> whose caption has it in it, any case (all for an empty search).
    /// </summary>
    public static List<WorkRow> Shown(IEnumerable<Choice> workplaces, IReadOnlyDictionary<StatsEnumerated, float>? skills, string search) =>
        AutoList.Filter(Rows(workplaces, skills), search);

    /// <summary>
    /// A workplace's caption: its name and, where its work uses a skill, the skill with the slave's level when known.
    /// </summary>
    public static string Caption(Choice workplace, IReadOnlyDictionary<StatsEnumerated, float>? skills)
    {
        if (workplace.Skill == StatsEnumerated.None) return workplace.Name;

        string skill = SkillName(workplace.Skill);
        return skills is not null && skills.TryGetValue(workplace.Skill, out float level)
            ? $"{workplace.Name} ({skill} {Math.Floor(level):0})"
            : $"{workplace.Name} ({skill})";
    }

    /// <summary>
    /// A skill's name as the stats window gives it.
    /// </summary>
    public static string SkillName(StatsEnumerated skill) => skill switch
    {
        StatsEnumerated.SmithingWeapon => "Weapon Smithing",
        StatsEnumerated.SmithingArmour => "Armour Smithing",
        StatsEnumerated.SmithingBow => "Crossbow Smithing",
        StatsEnumerated.Medic => "Field Medic",
        StatsEnumerated.Thieving => "Thievery",
        _ => Spaced(skill.ToString()),
    };

    /// <summary>
    /// The number of pages <paramref name="count"/> rows fill at <paramref name="perPage"/> a page, at least one.
    /// </summary>
    public static int Pages(int count, int perPage) => Math.Max(1, (count + perPage - 1) / perPage);

    /// <summary>
    /// An enum name with a space before each capital after the first.
    /// </summary>
    static string Spaced(string name) => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));
}
