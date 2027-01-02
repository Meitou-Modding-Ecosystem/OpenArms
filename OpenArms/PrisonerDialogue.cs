using GutenStructure.Localisation;
using Meitou.Data.Fcs;
using OpenArms.Reboot;
using OpenArms.Slavery;

namespace OpenArms;

/// <summary>
/// The prisoner conversation (docs/open-arms.md "Conversation"): one DIALOGUE_PACKAGE whose roots answer the player's Talk To (event 1) only while
/// the speaker is imprisoned. A secured, unarmed prisoner hears its category's offer; an armed one threatens by its weapon's kind; one not yet
/// shackled and locked in taunts. The text is in <see cref="Lines"/>.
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
    /// The condition Recruit Prisoners' own prisoner lines get (<see cref="RecruitPrisoners"/>): code 5206 at value 1.
    /// </summary>
    public const string RecruitPrisonersVoice = "2-" + FileName;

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
    /// <c>repetition limit</c> 2: the line rests 6 game hours after it is said, so a refused offer can't be asked again at once; asked again the same game day, the captive gives the same answer
    /// (<see cref="CaptiveChecks.Accepts"/>).
    /// </summary>
    public const int SixHours = 2;

    /// <summary>
    /// The <c>score bonus</c> of the roots for the player's own captives (5232): the game reads the highest scoring roots that pass and the shared
    /// packages every NPC inherits hold prisoner roots of their own ("captured - meets imprisoner", "Caged bandit", other mods' lines), so these
    /// must outscore all of them. The taunt for anyone else's prisoner scores below everything instead, so the game's own lines for a prisoner in
    /// a town's jail (its pleas for a jailbreak) keep their place.
    /// </summary>
    public const int CaptiveBonus = 100, OthersBonus = -20;

    #endregion

    #region Records

    /// <summary>
    /// Every record of the conversation: the package first.
    /// </summary>
    public static List<FcsRecord> Build()
    {
        var b = new Builder();
        var package = b.Add(FcsRecordType.DialoguePackage, "Open Arms: prisoner");
        b.Condition(PrisonerChecks.RecruitPrisonersSpeaks);
        var c = new Conditions(b);
        var join = b.Effect(JoinSquadWithEdit);

        var roots = new List<string>();
        foreach (var (category, lines) in Lines.Offers) roots.Add(OfferRoot(b, c, category, lines, join));
        roots.AddRange(RobotRoots(b, c, join, out string panel));
        roots.Add(b.Root("Open Arms: armed, cutting", b.Line(Me, Lines.CuttingThreat), CaptiveBonus, c.Voice, (c.Imprisoned, 1), (c.Captive, 1),
            (c.Cutting, 1)));
        roots.Add(b.Root("Open Arms: armed, blunt", b.Line(Me, Lines.BluntThreat), CaptiveBonus, c.Voice, (c.Imprisoned, 1), (c.Captive, 1),
            (c.Blunt, 1)));
        roots.Add(CaptiveRoot(b, c));
        roots.Add(b.Root("Open Arms: not secured", b.Line(Me, Lines.Unsecured), OthersBonus, c.Voice, (c.Imprisoned, 1), (c.Secured, 0),
            (c.Armed, 0), (c.Captive, 0)));
        roots.AddRange(CaravanRoots(b, c));
        RebootLines(b, panel);
        roots.AddRange(ManRoots(b, c, join));

        package.References["dialogs"] = [.. roots.Select(r => new FcsReference(r, TalkToMe, 0, 0))];
        return b.Records;
    }

    /// <summary>
    /// A secured robot's three states (docs/open-arms.md "Robot reboot"): its panel waiting for the code, which gets the symbol replies; its panel
    /// resting after a wrong code; awake, when it always accepts.
    /// </summary>
    static string[] RobotRoots(Builder b, Conditions c, string join, out string panel)
    {
        var robot = (c.Category, (int)Category.Robot);
        var welcome = b.Line(Player, Lines.Awakened.Welcome);
        b.Records.First(r => r.StringId == welcome).References["effects"] = [new FcsReference(join, 0, 0, 0)];
        var offer = b.When(b.Line(Player, Lines.Awakened.Offer, b.Line(Me, Lines.Awakened.Accept, welcome)), (c.Recruitable, 1));
        var awake = b.Line(Me, Lines.Awakened.Opening, offer, b.Line(Player, Lines.Leave));

        panel = b.Line(Me, Lines.RebootPanel, b.Line(Player, Lines.RebootLeave));
        return
        [
            b.Root("Open Arms: robot panel", panel, CaptiveBonus, c.Voice,
                (c.Imprisoned, 1), (c.Captive, 1), (c.Secured, 1), (c.Armed, 0), robot, (c.Rebooted, 0), (c.Resting, 0)),
            b.Root("Open Arms: robot panel resting", b.Line(Me, Lines.RebootResting), CaptiveBonus, c.Voice,
                (c.Imprisoned, 1), (c.Captive, 1), (c.Secured, 1), (c.Armed, 0), robot, (c.Rebooted, 0), (c.Resting, 1)),
            b.Root("Open Arms: robot awake", awake, CaptiveBonus, c.Voice, (c.Imprisoned, 1), (c.Captive, 1), (c.Secured, 1), (c.Armed, 0), robot,
                (c.Rebooted, 1)),
        ];
    }

    /// <summary>
    /// The panel's code, in lines added after every other record so the earlier records keep their ids (docs/open-arms.md "Robot reboot"): the
    /// player's reply to the panel line opens it (a new code, which the robot says), each symbol reply presses one, and the robot's answer is
    /// picked by what the press did: "accepted" and the symbols again, the next round and the symbols again, or a bark that ends the attempt.
    /// </summary>
    static void RebootLines(Builder b, string panel)
    {
        var open = b.Effect(RebootAttempts.Open);
        var press = b.Effect(RebootAttempts.Press);
        var end = b.Effect(RebootAttempts.End);
        var pressed = b.Condition(RebootAttempts.Pressed);

        var leave = b.Line(Player, Lines.RebootLeave);
        var symbols = RebootPuzzle.Symbols
            .Select((name, i) => b.With(b.Line(Player, [Lines.PressSymbol(name)]), (press, i)))
            .ToArray();
        string[] choices = [.. symbols, leave];
        var accepted = b.When(b.Line(Me, Lines.RebootAccepted, choices), (pressed, (int)PressResult.Next));
        var nextRound = b.When(b.Line(Me, Lines.RebootNextRound, choices), (pressed, (int)PressResult.RoundDone));
        var wrong = b.When(b.With(b.Line(Me, Lines.RebootWrong), (end, 0)), (pressed, (int)PressResult.Wrong));
        var complete = b.When(b.With(b.Line(Me, Lines.RebootComplete), (end, 1)), (pressed, (int)PressResult.Solved));
        foreach (var symbol in symbols) b.Follow(symbol, accepted, nextRound, wrong, complete);

        var sequence = b.Line(Me, Lines.RebootSequence, choices);
        var reply = b.With(b.Line(Player, Lines.RebootOpen, sequence), (open, 0));
        b.Follow(panel, [reply, .. Follows(b, panel)]);
    }

    /// <summary>
    /// The lines that follow <paramref name="line"/> now.
    /// </summary>
    static string[] Follows(Builder b, string line) =>
        [.. b.Records.First(r => r.StringId == line).References["lines"].Select(r => r.TargetStringId)];

    /// <summary>
    /// One category's offer: the opening, then the player's offer (resting six hours) or leaving; the offer gets an acceptance, which the player
    /// answers with the recruit line, a refusal, or a strength refusal (docs/open-arms.md "Strength"). Their conditions leave one answer.
    /// </summary>
    static string OfferRoot(Builder b, Conditions c, Category category, OfferLines lines, string join) =>
        OfferRoot(b, c, category, lines, join, $"Open Arms: offer, {category}", CaptiveBonus, (c.Category, (int)category));

    /// <summary>
    /// An offer as <see cref="OfferRoot(Builder, Conditions, Category, OfferLines, string)"/> makes it, under <paramref name="name"/>, scoring
    /// <paramref name="bonus"/>, with <paramref name="more"/> conditions on top of the captive's; its strength refusal is <paramref name="category"/>'s.
    /// </summary>
    static string OfferRoot(Builder b, Conditions c, Category category, OfferLines lines, string join, string name, int bonus,
        params (string Condition, int Value)[] more)
    {
        var welcome = b.Line(Player, lines.Welcome);
        b.Records.First(r => r.StringId == welcome).References["effects"] = [new FcsReference(join, 0, 0, 0)];
        var accept = b.When(b.Line(Me, lines.Accept, welcome), (c.Accepts, 1));
        var refuse = b.When(b.Line(Me, lines.Refuse), (c.Accepts, 0), (c.TooStrong, 0));
        var tooStrong = b.When(b.Line(Me, Lines.TooStrong[category]), (c.TooStrong, 1));
        var offer = b.When(b.Line(Player, lines.Offer, accept, refuse, tooStrong), (c.Recruitable, 1));
        b.Records.First(r => r.StringId == offer).Ints["repetition limit"] = SixHours;

        var opening = b.Line(Me, lines.Opening, offer, TalkLine(b, c), EnslaveLine(b, c), b.Line(Player, Lines.Leave));
        (string, int)[] conditions = [(c.Imprisoned, 1), (c.Captive, 1), (c.Secured, 1), (c.Armed, 0), .. more];
        return b.Root(name, opening, bonus, c.Voice, conditions);
    }

    /// <summary>
    /// Each named raid man's own offer (<see cref="Warden.RaidLeaders.Men"/>): his caged lines open it, the player offers and welcomes in the bandits'
    /// words, and he accepts or refuses in his own. Tested on 5241 and outscoring every category's offer; made after every other record, so the
    /// records before keep their ids.
    /// </summary>
    static IEnumerable<string> ManRoots(Builder b, Conditions c, string join)
    {
        var man = b.Condition(PrisonerChecks.RaidManIs);
        var bandit = Lines.Offers[Category.Bandit];
        foreach (var (raid, number) in Warden.RaidLeaders.Men.Select((m, i) => (m, i + 1)))
        {
            var voice = raid.Voice;
            var lines = new OfferLines(voice.Caged, bandit.Offer, voice.Accept, bandit.Welcome, voice.Refuse);
            yield return OfferRoot(b, c, Category.Bandit, lines, join, $"Open Arms: offer, {raid.Leader.Key} {number}", CaptiveBonus + 3,
                (man, number));
        }
    }

    /// <summary>
    /// A captive of the player's that is not shackled in a locked cage or pole (docs/open-arms.md "Volatility and resistance"): no offer, but the
    /// talk that wears its resistance down, and the enslave line for a prisoner in a cage.
    /// </summary>
    static string CaptiveRoot(Builder b, Conditions c)
    {
        var opening = b.Line(Me, Lines.CaptiveOpening, TalkLine(b, c), EnslaveLine(b, c), b.Line(Player, Lines.Leave));
        return b.Root("Open Arms: captive, not secured", opening, CaptiveBonus, c.Voice, (c.Captive, 1), (c.Secured, 0), (c.Armed, 0));
    }

    /// <summary>
    /// A slave of the player's out with a caravan on a mission's trip (docs/open-arms.md "Missions"): it opens with what it is being taken to do
    /// (condition 5233, <see cref="Lines.CaravanOpening"/>), then offers the talk. Each errand's root outscores the captive root by one, and its
    /// Hiver root outscores that by one more. Made after every other root, so the records before keep their ids.
    /// </summary>
    static IEnumerable<string> CaravanRoots(Builder b, Conditions c)
    {
        var errand = b.Condition(Overseeing.CaravanErrands.OnErrand);
        var hive = (c.Category, (int)Category.Hive);
        foreach (var (kind, lines) in Lines.CaravanOpening)
        {
            var on = (errand, (int)kind);
            yield return b.Root($"Open Arms: caravan, {kind}", CaravanOpening(b, c, lines.Anyone), CaptiveBonus + 1, c.Voice, (c.Captive, 1),
                (c.Secured, 0), (c.Armed, 0), on);
            yield return b.Root($"Open Arms: caravan, {kind}, hive", CaravanOpening(b, c, lines.Hive), CaptiveBonus + 2, c.Voice, (c.Captive, 1),
                (c.Secured, 0), (c.Armed, 0), on, hive);
        }
    }

    /// <summary>
    /// A caravan slave's opening, followed by the talk and leaving.
    /// </summary>
    static string CaravanOpening(Builder b, Conditions c, string[] lines) => b.Line(Me, lines, TalkLine(b, c), b.Line(Player, Lines.Leave));

    /// <summary>
    /// The player's talk with a captive of theirs (docs/open-arms.md "Volatility and resistance"): offered once each six game hours. The captive
    /// answers with its category's lines (<see cref="Lines.TalkReplies"/>, one reply per category, each tested on 5204), and the answer carries the
    /// talk effect.
    /// </summary>
    static string TalkLine(Builder b, Conditions c)
    {
        var replies = Lines.TalkReplies.Select(entry => TalkReply(b, c, entry.Key, entry.Value)).ToArray();
        return b.When(b.Line(Player, Lines.Talk, replies), (c.CanTalk, 1));
    }

    /// <summary>
    /// One category's answer to a talk: said only by a captive of <paramref name="category"/>, carrying the talk effect.
    /// </summary>
    static string TalkReply(Builder b, Conditions c, Category category, string[] lines)
    {
        var reply = b.Line(Me, lines);
        b.Records.First(r => r.StringId == reply).References["effects"] = [new FcsReference(c.Talk, 0, 0, 0)];
        return b.When(reply, (c.Category, (int)category));
    }

    /// <summary>
    /// The player claims a prisoner they hold as their slave (docs/open-arms.md "Enslaving and gear"); the prisoner's answer carries the enslave
    /// effect.
    /// </summary>
    static string EnslaveLine(Builder b, Conditions c)
    {
        var reply = b.Line(Me, Lines.EnslavedReply);
        b.Records.First(r => r.StringId == reply).References["effects"] = [new FcsReference(c.Enslave, 0, 0, 0)];
        return b.When(b.Line(Player, Lines.Enslave, reply), (c.Held, 1));
    }

    /// <summary>
    /// The conditions the roots test, one DIALOG_ACTION each.
    /// </summary>
    sealed class Conditions(Builder b)
    {
        /// <summary>
        /// The captive accepts an offer made now (<see cref="CaptiveChecks.AcceptsOffer"/>).
        /// </summary>
        public string Accepts { get; } = b.Condition(CaptiveChecks.AcceptsOffer);

        /// <summary>
        /// The captive refuses an offer made now for strength (<see cref="CaptiveChecks.TooStrong"/>).
        /// </summary>
        public string TooStrong { get; } = b.Condition(CaptiveChecks.TooStrong);

        /// <summary>
        /// The captive may be offered a place (<see cref="CaptiveChecks.Recruitable"/>).
        /// </summary>
        public string Recruitable { get; } = b.Condition(CaptiveChecks.Recruitable);

        /// <summary>
        /// The captive can be talked with now.
        /// </summary>
        public string CanTalk { get; } = b.Condition(CaptiveChecks.CanTalk);

        /// <summary>
        /// The talk effect.
        /// </summary>
        public string Talk { get; } = b.Effect(CaptiveChecks.Talk);

        /// <summary>
        /// The speaker is the player's captive, whose resistance moves.
        /// </summary>
        public string Captive { get; } = b.Condition(CaptiveChecks.Captive);

        /// <summary>
        /// The speaker is a prisoner the player holds, not yet a slave.
        /// </summary>
        public string Held { get; } = b.Condition(Enslaving.HeldByPlayer);

        /// <summary>
        /// The enslave effect.
        /// </summary>
        public string Enslave { get; } = b.Effect(Enslaving.Enslave);

        /// <summary>
        /// The game's DC 14 IS_IMPRISONED.
        /// </summary>
        public string Imprisoned { get; } = b.Condition(IsImprisoned);

        /// <summary>
        /// Open Arms' codes (<see cref="PrisonerChecks"/>).
        /// </summary>
        public string Secured { get; } = b.Condition(PrisonerChecks.Secured);

        /// <summary>
        /// Holds a weapon.
        /// </summary>
        public string Armed { get; } = b.Condition(PrisonerChecks.Armed);

        /// <summary>
        /// Holds a cutting weapon.
        /// </summary>
        public string Cutting { get; } = b.Condition(PrisonerChecks.HoldsCuttingWeapon);

        /// <summary>
        /// Holds a blunt weapon.
        /// </summary>
        public string Blunt { get; } = b.Condition(PrisonerChecks.HoldsBluntWeapon);

        /// <summary>
        /// The speaker's category, compared with the entry's value.
        /// </summary>
        public string Category { get; } = b.Condition(PrisonerChecks.CategoryIs);

        /// <summary>
        /// A robot's code was entered.
        /// </summary>
        public string Rebooted { get; } = b.Condition(PrisonerChecks.Rebooted);

        /// <summary>
        /// A robot's panel rests after a wrong code.
        /// </summary>
        public string Resting { get; } = b.Condition(PrisonerChecks.PanelResting);

        /// <summary>
        /// The condition every root needs: Open Arms speaks for this prisoner (the Recruit Prisoners setting).
        /// </summary>
        public (string, int) Voice { get; } = (b.Condition(PrisonerChecks.OpenArmsSpeaks), 1);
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
        /// A DIALOGUE root with one first line, its <c>score bonus</c> and its conditions (DIALOG_ACTION id, value).
        /// </summary>
        public string Root(
            string name, string first, int bonus, (string Condition, int Value) voice, params (string Condition, int Value)[] conditions)
        {
            var record = Add(FcsRecordType.Dialogue, name);
            record.Ints["repetition limit"] = 0;
            record.Ints["score bonus"] = bonus;
            record.Ints["target is type"] = 0;
            record.Bools["for enemies"] = true;
            record.Bools["locked"] = false;
            record.Bools["monologue"] = true;
            record.Bools["one at a time"] = true;
            record.References["conditions"] = [.. conditions.Prepend(voice).Select(c => new FcsReference(c.Condition, c.Value, 0, 0))];
            record.References["lines"] = [new FcsReference(first, 0, 0, 0)];
            return record.StringId;
        }

        /// <summary>
        /// Gives a line conditions (DIALOG_ACTION id, value), so it is said only while they hold; answers the line.
        /// </summary>
        public string When(string line, params (string Condition, int Value)[] conditions)
        {
            Records.First(r => r.StringId == line).References["conditions"] = [.. conditions.Select(c => new FcsReference(c.Condition, c.Value, 0, 0))];
            return line;
        }

        /// <summary>
        /// Gives a line effects (DIALOG_ACTION id, value), run when it is said; answers the line.
        /// </summary>
        public string With(string line, params (string Effect, int Value)[] effects)
        {
            Records.First(r => r.StringId == line).References["effects"] = [.. effects.Select(e => new FcsReference(e.Effect, e.Value, 0, 0))];
            return line;
        }

        /// <summary>
        /// Sets the lines that follow <paramref name="line"/>, also lines made after it (a loop back to an earlier line too).
        /// </summary>
        public void Follow(string line, params string[] children) =>
            Records.First(r => r.StringId == line).References["lines"] = [.. children.Select(c => new FcsReference(c, 0, 0, 0))];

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
            for (int i = 0; i < texts.Length; i++) record.Strings["text" + i] = ModText.Get(texts[i]);

            if (children.Length > 0) record.References["lines"] = [.. children.Select(c => new FcsReference(c, 0, 0, 0))];
            return record.StringId;
        }
    }

    #endregion
}
