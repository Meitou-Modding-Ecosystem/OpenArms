using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;

namespace OpenArms;

/// <summary>
/// What kind of person a prisoner is, which picks the lines it hears (docs/open-arms.md "Categories"). The numbers are the values of dialogue code
/// 5204, so they never change.
/// </summary>
public enum Category
{
    /// <summary>
    /// Anyone no other rule matches: the plain offer.
    /// </summary>
    Neutral = 0,

    /// <summary>
    /// A robot race (RACE <c>is robot</c>): the reboot puzzle.
    /// </summary>
    Robot = 1,

    /// <summary>
    /// A hive race (the race or its RACE_GROUP named Hive).
    /// </summary>
    Hive = 2,

    /// <summary>
    /// A squad or faction running a cannibal AI package.
    /// </summary>
    Cannibal = 3,

    /// <summary>
    /// A squad or faction that gathers or ships slaves, or a character of NPC class Slaver.
    /// </summary>
    Slaver = 4,

    /// <summary>
    /// A bandit faction (<c>fundamental type</c> 8) or a character of NPC class Bandit.
    /// </summary>
    Bandit = 5,

    /// <summary>
    /// Law enforcement: a faction of <c>fundamental type</c> 1 or one that offers bounties, or a character of NPC class Law Enforcement.
    /// </summary>
    Law = 6,

    /// <summary>
    /// Traders, civilians and diplomats, by NPC class, faction type or a trader squad.
    /// </summary>
    Civilian = 7,
}

/// <summary>
/// Sorts characters into <see cref="Category"/> from the merged data alone, so a new mod's people are sorted without a patch. The first rule that
/// matches wins: race (robot, hive), then the squad's and faction's AI packages (cannibal, slaver), then faction and NPC class (bandit, law,
/// civilian). Answers are cached; the database must not change after it is made.
/// </summary>
public sealed class Classifier(GameDatabase db)
{
    #region Rules

    /// <summary>
    /// <c>BlackboardSignalFunctions</c> of cannibal packages (MeitouClient docs/game/ai.md "Signal functions"): 1 and 25 retreat from a raid, 4 the
    /// cannibal patrol, 27 Cannibals at home, 32 the cannibal war assault.
    /// </summary>
    static readonly int[] CannibalSignals = [1, 4, 25, 27, 32];

    /// <summary>
    /// Signals of slaver packages: 10 and 24 gather prisoners, 11 and 28 ship them.
    /// </summary>
    static readonly int[] SlaverSignals = [10, 11, 24, 28];

    /// <summary>
    /// Answers so far, by character and squad template id.
    /// </summary>
    readonly Dictionary<(string Character, string Template, string Race), Category> _answers = [];

    /// <summary>
    /// The faction that lists each squad template in <c>squads</c> or <c>squad default</c>, first in load order; made on first use.
    /// </summary>
    Dictionary<string, string>? _listedBy;

    /// <summary>
    /// The category of a character, in a squad of <paramref name="templateId"/> or none, of race <paramref name="raceId"/> (the race it has in the
    /// world) or else its record's first race. A CHARACTER may name no race and take one of its faction's <c>races</c> when it spawns (Universal
    /// Wasteland Expansion's Scorched Ones, skeletons of a dozen robot races), so the race it has decides robot and hive before its faction does.
    /// </summary>
    public Category Of(string characterId, string? templateId, string? raceId = null)
    {
        var key = (characterId, templateId ?? "", raceId ?? "");
        if (_answers.TryGetValue(key, out var known)) return known;

        var race = raceId is null ? null : db.Find(raceId);
        var answer = Sort(db.Find(characterId), templateId is null ? null : db.Find(templateId), race);
        _answers[key] = answer;
        return answer;
    }

    /// <summary>
    /// The rules in order.
    /// </summary>
    Category Sort(GameRecord? character, GameRecord? template, GameRecord? race)
    {
        race ??= First(character, "race");
        if (race is not null && race.GetBool("is robot")) return Category.Robot;
        if (race is not null && IsHive(race)) return Category.Hive;

        var faction = FactionOf(character, template);
        var signals = Signals(template, faction);
        if (signals.Overlaps(CannibalSignals)) return Category.Cannibal;

        var npcClass = NpcClassOf(character);
        if (signals.Overlaps(SlaverSignals) || npcClass == FundamentalType.Slaver) return Category.Slaver;

        var factionType = (FundamentalType)(faction?.GetInt("fundamental type") ?? 0);
        if (factionType == FundamentalType.Bandit || npcClass == FundamentalType.Bandit) return Category.Bandit;
        if (IsLaw(faction, factionType, npcClass)) return Category.Law;
        if (IsCivilian(template, factionType, npcClass)) return Category.Civilian;

        return Category.Neutral;
    }

    /// <summary>
    /// CHARACTER <c>NPC class</c>, the editor's default MILITARY when missing; none without a CHARACTER.
    /// </summary>
    static FundamentalType NpcClassOf(GameRecord? character) => character is { Type: FcsRecordType.Character }
        ? (FundamentalType)character.GetInt("NPC class", (int)FundamentalType.Military)
        : FundamentalType.None;

    /// <summary>
    /// A hive race: its name or its RACE_GROUP's says Hive (the base game's hivers and a mod's that follow the naming).
    /// </summary>
    bool IsHive(GameRecord race)
    {
        if (race.Name.Contains("Hive", StringComparison.OrdinalIgnoreCase)) return true;

        return db.OfType(FcsRecordType.RaceGroup).Any(g => g.Name.Contains("Hive", StringComparison.OrdinalIgnoreCase)
            && g.GetReferences("races").Any(r => r.TargetStringId == race.StringId));
    }

    /// <summary>
    /// Law: the faction books bounties, or the character is of the law enforcement class.
    /// </summary>
    static bool IsLaw(GameRecord? faction, FundamentalType factionType, FundamentalType npcClass) =>
        factionType == FundamentalType.LawEnforcement || npcClass == FundamentalType.LawEnforcement
        || faction?.GetBool("offers bounties") == true;

    /// <summary>
    /// Civilian: a trader, civilian or diplomat by class or faction, or a member of a trader squad.
    /// </summary>
    static bool IsCivilian(GameRecord? template, FundamentalType factionType, FundamentalType npcClass)
    {
        FundamentalType[] civilian = [FundamentalType.Trader, FundamentalType.Civilian, FundamentalType.Diplomat];
        return civilian.Contains(factionType) || civilian.Contains(npcClass) || template?.GetBool("is trader") == true;
    }

    /// <summary>
    /// The faction a squad of the template belongs to: its own <c>faction</c>, else the first faction listing it; without a template, the
    /// character's.
    /// </summary>
    GameRecord? FactionOf(GameRecord? character, GameRecord? template)
    {
        if (First(template, "faction") is { } own) return own;
        if (template is not null && ListedBy().TryGetValue(template.StringId, out var listing)) return db.Find(listing);

        return First(character, "faction");
    }

    /// <summary>
    /// The signals of the squad's AI packages and the faction's fallback packages.
    /// </summary>
    HashSet<int> Signals(GameRecord? template, GameRecord? faction)
    {
        var packages = (template?.GetReferences("AI packages") ?? []).Concat(faction?.GetReferences("AI fallback") ?? []);
        return [.. packages.Select(p => db.Find(p.TargetStringId)).OfType<GameRecord>().Select(p => p.GetInt("signal func"))];
    }

    /// <summary>
    /// Which faction lists each template.
    /// </summary>
    Dictionary<string, string> ListedBy()
    {
        if (_listedBy is not null) return _listedBy;

        _listedBy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var faction in db.OfType(FcsRecordType.Faction))
        {
            foreach (var list in (string[])["squads", "squad default"])
            {
                foreach (var squad in faction.GetReferences(list)) _listedBy.TryAdd(squad.TargetStringId, faction.StringId);
            }
        }
        return _listedBy;
    }

    /// <summary>
    /// The record a list's first entry names.
    /// </summary>
    GameRecord? First(GameRecord? record, string list) =>
        record?.GetReferences(list) is [var first, ..] ? db.Find(first.TargetStringId) : null;

    #endregion

    #region Report

    /// <summary>
    /// Each faction with the categories of the characters that name it, most common first (the F10 row's list).
    /// </summary>
    public List<string> FactionReport()
    {
        var rows = new List<string>();
        foreach (var faction in db.OfType(FcsRecordType.Faction).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            var counts = db.OfType(FcsRecordType.Character)
                .Where(c => First(c, "faction")?.StringId == faction.StringId)
                .GroupBy(c => Of(c.StringId, null))
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key.ToString(), StringComparer.Ordinal)
                .Select(g => $"{g.Key} {g.Count()}")
                .ToList();
            if (counts.Count > 0) rows.Add($"{faction.Name}: {string.Join(", ", counts)}");
        }
        return rows;
    }

    #endregion
}
