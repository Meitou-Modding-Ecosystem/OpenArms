using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms;

/// <summary>
/// One player's offer that joins other mods' choice lists, made in the late data phase: the player's line, the NPC's answer that takes it while a
/// count condition is above 0 (carrying an effect), and its answer when the count is 0. It joins every NPC line whose choices lead to a line
/// carrying one of some dialogue actions.
/// </summary>
/// <param name="FirstId">The first record's numeric id; the six records are <c>n-OpenArms.mod</c> onwards.</param>
/// <param name="Count">The count condition's code, on the NPC.</param>
/// <param name="Effect">The effect's code.</param>
/// <param name="Offer">The player's line.</param>
/// <param name="Takes">The NPC's answer that takes it.</param>
/// <param name="Refuses">The NPC's answer when the count is 0.</param>
public sealed record ChoiceOffer(int FirstId, int Count, int Effect, string[] Offer, string[] Takes, string[] Refuses)
{
    #region Ids

    /// <summary>
    /// <c>compare by</c> 0 <c>==</c> and 2 <c>&gt;</c> the reference's val0.
    /// </summary>
    const int EqualTo = 0, MoreThan = 2;

    /// <summary>
    /// The player's line's id.
    /// </summary>
    public string OfferId => $"{FirstId + 5}-{PrisonerDialogue.FileName}";

    #endregion

    #region Records

    /// <summary>
    /// The offer's records, then one change per choice list it joins; none when no choice leads to one of <paramref name="actions"/>.
    /// </summary>
    public List<FcsRecord> Build(GameDatabase db, IReadOnlySet<int> actions)
    {
        var menus = Menus(db, actions);
        if (menus.Count == 0) return [];

        var records = Records();
        foreach (var menu in menus) records.Add(Joined(menu));
        return records;
    }

    /// <summary>
    /// The lines whose choices lead to one of <paramref name="actions"/>, in record id order: the NPC line a player's choice carrying one answers,
    /// or the line before the player's choice that the NPC's line carrying one answers. Open Arms' own lines are left alone.
    /// </summary>
    public static List<GameRecord> Menus(GameDatabase db, IReadOnlySet<int> actions)
    {
        var acts = db.OfType(FcsRecordType.DialogAction)
            .Where(a => actions.Contains(a.GetInt("action name", -1)))
            .Select(a => a.StringId)
            .ToHashSet(StringComparer.Ordinal);
        var parents = Parents(db);

        var menus = new Dictionary<string, GameRecord>(StringComparer.Ordinal);
        foreach (var line in db.OfType(FcsRecordType.DialogueLine))
        {
            if (!line.GetReferences("effects").Any(e => acts.Contains(e.TargetStringId))) continue;

            List<GameRecord> choices = IsPlayerLine(line) ? [line] : parents.GetValueOrDefault(line.StringId, []);
            foreach (var choice in choices.Where(IsPlayerLine))
            {
                foreach (var menu in parents.GetValueOrDefault(choice.StringId, []).Where(IsNpcLine)) menus.TryAdd(menu.StringId, menu);
            }
        }

        return [.. menus.Values.Where(m => !m.StringId.EndsWith(PrisonerDialogue.FileName, StringComparison.Ordinal))
            .OrderBy(m => m.StringId, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The offer: the count above 0, the count at 0, the effect, the answer that takes it, the answer that refuses, the player's line.
    /// </summary>
    List<FcsRecord> Records()
    {
        var some = Condition(FirstId, MoreThan);
        var none = Condition(FirstId + 1, EqualTo);
        var effect = Record(FirstId + 2, FcsRecordType.DialogAction, "DIALOG_ACTION");
        effect.Ints["action name"] = Effect;

        var takes = Line(FirstId + 3, PrisonerDialogue.Me, Takes);
        takes.References["conditions"] = [new FcsReference(some.StringId, 0, 0, 0)];
        takes.References["effects"] = [new FcsReference(effect.StringId, 0, 0, 0)];
        var refuses = Line(FirstId + 4, PrisonerDialogue.Me, Refuses);
        refuses.References["conditions"] = [new FcsReference(none.StringId, 0, 0, 0)];

        var offer = Line(FirstId + 5, PrisonerDialogue.Player, Offer);
        offer.References["lines"] = [new FcsReference(takes.StringId, 0, 0, 0), new FcsReference(refuses.StringId, 0, 0, 0)];
        return [some, none, effect, takes, refuses, offer];
    }

    /// <summary>
    /// A change of a choice list's line that adds the offer, keeping its own choices.
    /// </summary>
    FcsRecord Joined(GameRecord menu)
    {
        var record = new FcsRecord { StringId = menu.StringId, RecordType = menu.Type, Name = menu.Name, Flags = 1 };
        record.References["lines"] = [new FcsReference(OfferId, 0, 0, 0)];
        return record;
    }

    /// <summary>
    /// The lines and roots that lead to each line, by its id.
    /// </summary>
    static Dictionary<string, List<GameRecord>> Parents(GameDatabase db)
    {
        var parents = new Dictionary<string, List<GameRecord>>(StringComparer.Ordinal);
        foreach (var record in db.OfType(FcsRecordType.DialogueLine).Concat(db.OfType(FcsRecordType.Dialogue)))
        {
            foreach (var child in record.GetReferences("lines"))
            {
                if (!parents.TryGetValue(child.TargetStringId, out var list)) parents[child.TargetStringId] = list = [];
                list.Add(record);
            }
        }

        return parents;
    }

    /// <summary>
    /// The speakers of the player's choices: <c>TalkerEnum</c> 1 T_TARGET (the game's slave traders' and most merchants' choices) and 2
    /// T_TARGET_IF_PLAYER.
    /// </summary>
    static readonly HashSet<int> PlayerSpeakers = [1, PrisonerDialogue.Player];

    /// <summary>
    /// Whether a line is one of the player's choices.
    /// </summary>
    public static bool IsPlayerLine(GameRecord record) => PlayerSpeakers.Contains(record.GetInt("speaker"));

    /// <summary>
    /// Whether a record is a line the NPC says.
    /// </summary>
    static bool IsNpcLine(GameRecord record) => record.Type == FcsRecordType.DialogueLine && !IsPlayerLine(record);

    /// <summary>
    /// A DIALOG_ACTION condition on the NPC's count, compared with the reference's val0.
    /// </summary>
    FcsRecord Condition(int id, int compareBy)
    {
        var record = Record(id, FcsRecordType.DialogAction, "DIALOG_ACTION");
        record.Ints["condition name"] = Count;
        record.Ints["compare by"] = compareBy;
        record.Ints["who"] = 0;
        record.Ints["tag"] = -1;
        record.Strings["stringvar"] = "";
        return record;
    }

    /// <summary>
    /// A DIALOGUE_LINE said by <paramref name="speaker"/>, one of <paramref name="texts"/> picked each time.
    /// </summary>
    static FcsRecord Line(int id, int speaker, string[] texts)
    {
        var record = Record(id, FcsRecordType.DialogueLine, "DIALOGUE_LINE");
        record.Ints["speaker"] = speaker;
        record.Ints["repetition limit"] = 0;
        record.Ints["score bonus"] = 0;
        record.Ints["target is type"] = 0;
        for (int i = 0; i < texts.Length; i++) record.Strings["text" + i] = ModText.Get(texts[i]);

        return record;
    }

    /// <summary>
    /// A new record with the id <c>n-OpenArms.mod</c>.
    /// </summary>
    static FcsRecord Record(int id, FcsRecordType type, string name) =>
        new() { StringId = $"{id}-{PrisonerDialogue.FileName}", Id = id, Flags = 0x10, Name = name, RecordType = type };

    #endregion
}
