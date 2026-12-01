using Meitou.Data.Fcs;

namespace OpenArms;

/// <summary>
/// The prisoner conversation (docs/open-arms.md "Conversation"): one DIALOGUE_PACKAGE whose roots answer the player's Talk To (event 1) only while
/// the speaker is imprisoned. A secured, unarmed prisoner hears the offer; an armed one threatens by its weapon's kind; one not yet shackled and
/// locked in taunts. All text is Open Arms' own.
/// </summary>
public static class PrisonerDialogue
{
    #region Ids

    /// <summary>
    /// The mod's data file; every record Open Arms adds has an id ending with it.
    /// </summary>
    public const string FileName = "OpenArms.mod";

    /// <summary>
    /// The package every character and squad gets.
    /// </summary>
    public const string Package = "1-" + FileName;

    /// <summary>
    /// <c>EventTriggerEnum</c> 1 PLAYER_TALK_TO_ME, the event the roots answer.
    /// </summary>
    public const int TalkToMe = 1;

    /// <summary>
    /// The game's dialogue numbers the conversation uses (MeitouClient docs/game/dialogue.md "Enums"): DC 14 IS_IMPRISONED, DA 3
    /// JOIN_SQUAD_WITH_EDIT; speakers T_ME and T_TARGET_IF_PLAYER (the player's reply).
    /// </summary>
    public const int IsImprisoned = 14, JoinSquadWithEdit = 3, Me = 0, Player = 2;

    /// <summary>
    /// <c>repetition limit</c> 2: the line rests 6 game hours after it is said, so a refused offer can't be asked again at once.
    /// </summary>
    public const int SixHours = 2;

    #endregion

    #region Texts

    /// <summary>
    /// A secured prisoner, when the player walks up.
    /// </summary>
    public static readonly string[] Opening =
    [
        "So. Come to look at what you caught?",
        "If you're going to kill me, get it over with.",
        "What do you want from me now?",
        "We were at each other's throats a day ago. What's this, then?",
    ];

    /// <summary>
    /// The player's offer: the player's side decides what its better world is.
    /// </summary>
    public static readonly string[] Offer =
    [
        "We were enemies. That can end today, if you take up our way.",
        "Our cause has room for one more. Swear to it and you walk out of here.",
        "You fought for the wrong side. Ours is better. Join us.",
    ];

    /// <summary>
    /// The prisoner takes the offer.
    /// </summary>
    public static readonly string[] Accept =
    [
        "...Your way, then. Anything's better than rotting in here.",
        "My old crew left me to die. Fine. I'm yours.",
        "If your lot is half as strong as you make out, I'd rather be on your side of the bars.",
    ];

    /// <summary>
    /// The player closes the deal (the recruit line).
    /// </summary>
    public static readonly string[] Welcome =
    [
        "Then welcome. Don't make me regret it.",
        "Good choice. Let's get those shackles off.",
    ];

    /// <summary>
    /// The prisoner turns the offer down.
    /// </summary>
    public static readonly string[] Refuse =
    [
        "Never. I'd rather die in this cage.",
        "Your cause? /INSULT/. Ask me again and I'll spit.",
        "Not today. Maybe the cage will change my mind. Maybe it won't.",
    ];

    /// <summary>
    /// The player leaves without an offer, so the window always has a way out.
    /// </summary>
    public static readonly string[] Leave = ["Not now."];

    /// <summary>
    /// A prisoner still holding a cutting weapon.
    /// </summary>
    public static readonly string[] CuttingThreat =
    [
        "Come closer. I'll hack you to pieces the moment these bars give.",
        "I still have my blade, /INSULT/. You're not frightening anyone.",
        "Open that door and I'll carve you up where you stand.",
    ];

    /// <summary>
    /// A prisoner still holding a blunt weapon.
    /// </summary>
    public static readonly string[] BluntThreat =
    [
        "Come closer. I'll clobber your skull flat the moment these bars give.",
        "Still got my club, /INSULT/. Afraid of you? Hah.",
        "Open that door and I'll break every bone you've got.",
    ];

    /// <summary>
    /// A prisoner neither shackled nor locked in: no offer yet.
    /// </summary>
    public static readonly string[] Unsecured =
    [
        "These bars won't hold me forever.",
        "No chains on me yet. Think about that.",
        "You call this a prison?",
    ];

    #endregion

    #region Records

    /// <summary>
    /// Every record of the conversation: the package first.
    /// </summary>
    public static List<FcsRecord> Build()
    {
        var b = new Builder();
        var package = b.Add(FcsRecordType.DialoguePackage, "Open Arms - prisoner");
        var imprisoned = b.Condition(IsImprisoned);
        var secured = b.Condition(PrisonerChecks.Secured);
        var armed = b.Condition(PrisonerChecks.Armed);
        var cutting = b.Condition(PrisonerChecks.HoldsCuttingWeapon);
        var blunt = b.Condition(PrisonerChecks.HoldsBluntWeapon);
        var join = b.Effect(JoinSquadWithEdit);

        string[] roots =
        [
            OfferRoot(b, imprisoned, secured, armed, join),
            b.Root("Open Arms - armed, cutting", b.Line(Me, CuttingThreat), (imprisoned, 1), (cutting, 1)),
            b.Root("Open Arms - armed, blunt", b.Line(Me, BluntThreat), (imprisoned, 1), (blunt, 1)),
            b.Root("Open Arms - not secured", b.Line(Me, Unsecured), (imprisoned, 1), (secured, 0), (armed, 0)),
        ];
        package.References["dialogs"] = [.. roots.Select(r => new FcsReference(r, TalkToMe, 0, 0))];
        return b.Records;
    }

    /// <summary>
    /// The offer: the opening, then the player's offer (resting six hours) or leaving; the offer gets an acceptance, which the player answers with
    /// the recruit line, or a refusal. The game picks between the two answers evenly.
    /// </summary>
    static string OfferRoot(Builder b, string imprisoned, string secured, string armed, string join)
    {
        var welcome = b.Line(Player, Welcome);
        b.Records.First(r => r.StringId == welcome).References["effects"] = [new FcsReference(join, 0, 0, 0)];
        var offer = b.Line(Player, Offer, b.Line(Me, Accept, welcome), b.Line(Me, Refuse));
        b.Records.First(r => r.StringId == offer).Ints["repetition limit"] = SixHours;

        var opening = b.Line(Me, Opening, offer, b.Line(Player, Leave));
        return b.Root("Open Arms - offer", opening, (imprisoned, 1), (secured, 1), (armed, 0));
    }

    /// <summary>
    /// Makes the records with ids <c>n-OpenArms.mod</c> in order.
    /// </summary>
    sealed class Builder
    {
        /// <summary>
        /// The records made, in order.
        /// </summary>
        public List<FcsRecord> Records { get; } = [];

        /// <summary>
        /// A new record.
        /// </summary>
        public FcsRecord Add(FcsRecordType type, string name)
        {
            var record = new FcsRecord { StringId = $"{Records.Count + 1}-{FileName}", Id = Records.Count + 1, Flags = 0x10, Name = name, RecordType = type };
            Records.Add(record);
            return record;
        }

        /// <summary>
        /// A DIALOG_ACTION used as a condition on the subject <c>who</c> 0 (the speaker); its value is the referencing entry's val0.
        /// </summary>
        public string Condition(int code)
        {
            var record = Add(FcsRecordType.DialogAction, "DIALOG_ACTION");
            record.Ints["condition name"] = code;
            record.Ints["compare by"] = 0;
            record.Ints["who"] = 0;
            record.Ints["tag"] = -1;
            record.Strings["stringvar"] = "";
            return record.StringId;
        }

        /// <summary>
        /// A DIALOG_ACTION used as an effect.
        /// </summary>
        public string Effect(int action)
        {
            var record = Add(FcsRecordType.DialogAction, "DIALOG_ACTION");
            record.Ints["action name"] = action;
            return record.StringId;
        }

        /// <summary>
        /// A DIALOGUE root with one first line and its conditions (DIALOG_ACTION id, value).
        /// </summary>
        public string Root(string name, string first, params (string Condition, int Value)[] conditions)
        {
            var record = Add(FcsRecordType.Dialogue, name);
            record.Ints["repetition limit"] = 0;
            record.Ints["score bonus"] = 0;
            record.Ints["target is type"] = 0;
            record.Bools["for enemies"] = true;
            record.Bools["locked"] = false;
            record.Bools["monologue"] = true;
            record.Bools["one at a time"] = true;
            record.References["conditions"] = [.. conditions.Select(c => new FcsReference(c.Condition, c.Value, 0, 0))];
            record.References["lines"] = [new FcsReference(first, 0, 0, 0)];
            return record.StringId;
        }

        /// <summary>
        /// A DIALOGUE_LINE said by <paramref name="speaker"/>, one of <paramref name="texts"/> picked each time, followed by <paramref name="children"/>.
        /// </summary>
        public string Line(int speaker, string[] texts, params string[] children)
        {
            var record = Add(FcsRecordType.DialogueLine, "DIALOGUE_LINE");
            record.Ints["speaker"] = speaker;
            record.Ints["repetition limit"] = 0;
            record.Ints["score bonus"] = 0;
            record.Ints["target is type"] = 0;
            for (int i = 0; i < texts.Length; i++) record.Strings["text" + i] = texts[i];

            if (children.Length > 0) record.References["lines"] = [.. children.Select(c => new FcsReference(c, 0, 0, 0))];
            return record.StringId;
        }
    }

    #endregion
}
