using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The player's offer of their own slaves to a slaver (docs/open-arms.md "Selling slaves"), made in the late data phase: wherever any mod's dialogue
/// lets the player choose to trade slaves with a character (a line carrying DA 41 CHOOSE_SLAVES_SELLING or DA 42 CHOOSE_SLAVES_BUYING), the same
/// choice list gets the offer, and the slaver's answer sells the slaves near it (<see cref="SlaveSale"/>).
/// </summary>
public static class SlaverLines
{
    #region Ids

    /// <summary>
    /// The first record's numeric id; the records are <c>4800-OpenArms.mod</c> onwards.
    /// </summary>
    const int FirstId = 4800;

    /// <summary>
    /// The player's offer.
    /// </summary>
    public const string Offer = "4805-" + PrisonerDialogue.FileName;

    /// <summary>
    /// The game's slave window actions (MeitouClient docs/game/dialogue.md "Enums").
    /// </summary>
    public const int ChooseSlavesSelling = 41, ChooseSlavesBuying = 42;

    /// <summary>
    /// <c>compare by</c> 0 <c>==</c> and 2 <c>&gt;</c> the reference's val0.
    /// </summary>
    const int EqualTo = 0, MoreThan = 2;

    #endregion

    #region Records

    /// <summary>
    /// The offer's records, then one change per choice list it joins; none when no dialogue trades slaves.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db)
    {
        var menus = Menus(db);
        if (menus.Count == 0) return [];

        var records = OfferRecords();
        foreach (var menu in menus) records.Add(Joined(menu));
        return records;
    }

    /// <summary>
    /// The lines whose choices include trading slaves, in record id order: the NPC line a player's choice carrying DA 41 or 42 answers, or the
    /// line before the player's choice that the NPC's line carrying it answers.
    /// </summary>
    public static List<GameRecord> Menus(GameDatabase db)
    {
        var trades = db.OfType(FcsRecordType.DialogAction)
            .Where(a => a.GetInt("action name", -1) is ChooseSlavesSelling or ChooseSlavesBuying)
            .Select(a => a.StringId)
            .ToHashSet(StringComparer.Ordinal);
        var parents = Parents(db);

        var menus = new Dictionary<string, GameRecord>(StringComparer.Ordinal);
        foreach (var line in db.OfType(FcsRecordType.DialogueLine))
        {
            if (!line.GetReferences("effects").Any(e => trades.Contains(e.TargetStringId))) continue;

            List<GameRecord> choices = line.GetInt("speaker") == PrisonerDialogue.Player ? [line] : parents.GetValueOrDefault(line.StringId, []);
            foreach (var choice in choices.Where(c => c.GetInt("speaker") == PrisonerDialogue.Player))
            {
                foreach (var menu in parents.GetValueOrDefault(choice.StringId, []).Where(IsNpcLine)) menus.TryAdd(menu.StringId, menu);
            }
        }

        return [.. menus.Values.Where(m => !m.StringId.EndsWith(PrisonerDialogue.FileName, StringComparison.Ordinal))
            .OrderBy(m => m.StringId, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The offer: the player's line, the slaver's answer that buys while slaves of the player's stand near it, and its answer when none do.
    /// </summary>
    static List<FcsRecord> OfferRecords()
    {
        var some = Condition(FirstId, MoreThan);
        var none = Condition(FirstId + 1, EqualTo);
        var sell = Record(FirstId + 2, FcsRecordType.DialogAction, "DIALOG_ACTION");
        sell.Ints["action name"] = SlaveSale.Sell;

        var buys = Line(FirstId + 3, PrisonerDialogue.Me, Lines.SlaverBuys);
        buys.References["conditions"] = [new FcsReference(some.StringId, 0, 0, 0)];
        buys.References["effects"] = [new FcsReference(sell.StringId, 0, 0, 0)];
        var seesNone = Line(FirstId + 4, PrisonerDialogue.Me, Lines.SlaverSeesNone);
        seesNone.References["conditions"] = [new FcsReference(none.StringId, 0, 0, 0)];

        var offer = Line(FirstId + 5, PrisonerDialogue.Player, Lines.SellSlaves);
        offer.References["lines"] = [new FcsReference(buys.StringId, 0, 0, 0), new FcsReference(seesNone.StringId, 0, 0, 0)];
        return [some, none, sell, buys, seesNone, offer];
    }

    /// <summary>
    /// A change of a choice list's line that adds the offer, keeping its own choices.
    /// </summary>
    static FcsRecord Joined(GameRecord menu)
    {
        var record = new FcsRecord { StringId = menu.StringId, RecordType = menu.Type, Name = menu.Name, Flags = 1 };
        record.References["lines"] = [new FcsReference(Offer, 0, 0, 0)];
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
    /// Whether a record is a line the NPC says.
    /// </summary>
    static bool IsNpcLine(GameRecord record) => record.Type == FcsRecordType.DialogueLine && record.GetInt("speaker") != PrisonerDialogue.Player;

    /// <summary>
    /// A DIALOG_ACTION condition on the speaker's slaves near (<see cref="SlaveSale.SlavesNear"/>), compared with the reference's val0.
    /// </summary>
    static FcsRecord Condition(int id, int compareBy)
    {
        var record = Record(id, FcsRecordType.DialogAction, "DIALOG_ACTION");
        record.Ints["condition name"] = SlaveSale.SlavesNear;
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
        for (int i = 0; i < texts.Length; i++) record.Strings["text" + i] = texts[i];

        return record;
    }

    /// <summary>
    /// A new record with the id <c>n-OpenArms.mod</c>.
    /// </summary>
    static FcsRecord Record(int id, FcsRecordType type, string name) =>
        new() { StringId = $"{id}-{PrisonerDialogue.FileName}", Id = id, Flags = 0x10, Name = name, RecordType = type };

    #endregion
}
