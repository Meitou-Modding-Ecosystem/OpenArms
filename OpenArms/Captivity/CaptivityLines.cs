namespace OpenArms.Captivity;

/// <summary>
/// One owner group's lines for earned freedom (docs/open-arms.md "Earned freedom"): the guard who sends for the master, the master's praise and
/// the order that frees the slave.
/// </summary>
/// <param name="Guard">The guard's answer to "I want to speak with my master."</param>
/// <param name="Master">The master's praise.</param>
/// <param name="Release">The master's order to strike the irons.</param>
public sealed record FreedomLines(string Guard, string Master, string Release);

/// <summary>
/// Every line of playing as a slave (docs/open-arms.md "Playing as a slave"), all new writing: no dashes or semicolons, spoken as people in a story
/// speak. Overhead lines are said with the game's bark; the player's own words are the conversation replies.
/// </summary>
public static class CaptivityLines
{
    #region The start

    /// <summary>
    /// A guard walking a slave who began the game out of its cell to one.
    /// </summary>
    public static readonly string[] ToTheCell =
    [
        "You, the new one. Your cell is this way. Walk with me.",
        "Come along. Nobody lays a hand on you if you keep walking.",
        "This way. You sleep in a cell like the rest of them.",
    ];

    #endregion

    #region First day

    /// <summary>
    /// The 6 am rundown, one line every few seconds, in order.
    /// </summary>
    public static readonly string[] RollCall =
    [
        "Up. On your feet, all of you.",
        "Whatever you were before, it stayed outside these walls.",
        "You work, you eat. You slack off, you go hungry.",
        "And if you run, we'll break your legs before we drag you back.",
    ];

    /// <summary>
    /// A guard sending the slaves to the dig.
    /// </summary>
    public static readonly string[] ToTheDig =
    [
        "Move. There's rock to break and you've got the hands for it.",
        "Walk. Pick up the pace or I'll pick it up for you.",
    ];

    /// <summary>
    /// A guard sending the slaves round the slave shop to clear rubbish, with no deposit within reach.
    /// </summary>
    public static readonly string[] Rubbish =
    [
        "Pick up that rubbish. All of it.",
        "Nothing to dig round here, so you can clean. Every scrap off the ground.",
    ];

    /// <summary>
    /// The guards talking on the walk back, two lines and an answer, for a captor who sells at Eyesocket.
    /// </summary>
    public static readonly string[] WalkBack =
    [
        "The Eyesocket buyers come at first light.",
        "Good riddance. This lot has been nothing but trouble.",
        "Tomorrow they're somebody else's problem.",
    ];

    /// <summary>
    /// The Holy Nation guards talking on the walk back.
    /// </summary>
    public static readonly string[] WalkBackHolyNation =
    [
        "The wagon for Rebirth leaves at first light.",
        "Good. A season breaking stone will teach them humility.",
        "Okran will make something of them yet.",
    ];

    /// <summary>
    /// The Holy Nation guards talking on the walk back where the slaves stay, at Rebirth.
    /// </summary>
    public static readonly string[] WalkBackRebirth =
    [
        "No wagon for this lot. They stay and break stone right here.",
        "Good. Rebirth has room for every sinner.",
        "Let them work until Okran's light finds them.",
    ];

    /// <summary>
    /// The guards talking on the walk back where the buyers come to the slaves.
    /// </summary>
    public static readonly string[] WalkBackBuyersHere =
    [
        "The buyers come here in the morning.",
        "About time. I'm sick of feeding this lot.",
        "I hope they fetch a decent price.",
    ];

    /// <summary>
    /// The walk back talk: where the slaves go tomorrow, or that they stay (<paramref name="stays"/>), in the Holy Nation's voice or another's.
    /// </summary>
    public static string[] WalkBackFor(bool stays, bool holyNation) => (stays, holyNation) switch
    {
        (true, true) => WalkBackRebirth,
        (true, false) => WalkBackBuyersHere,
        (false, true) => WalkBackHolyNation,
        _ => WalkBack,
    };

    #endregion

    #region Sold on

    /// <summary>
    /// The escort leader setting out.
    /// </summary>
    public static readonly string[] EscortSetsOut =
    [
        "Time to go. Keep up and keep quiet.",
        "Long road ahead. Fall behind and you'll wish you hadn't.",
    ];

    /// <summary>
    /// The escort leader caging the slave for the night in a town on the way.
    /// </summary>
    public static readonly string[] EscortNight =
    [
        "In you go. We move again at dawn.",
        "Get some sleep. You'll need your legs tomorrow.",
    ];

    /// <summary>
    /// The new owner's address to all its new slaves, in order.
    /// </summary>
    public static readonly string[] Bought =
    [
        "Welcome to your new lives! Today, I gift you with a glorious new purpose!",
        "We are rebuilding the world, one stone at a time!",
        "I will be your glorious architect, and you...",
        "My precious stones!",
    ];

    #endregion

    #region Daily work

    /// <summary>
    /// A guard sending the slaves to the day's work.
    /// </summary>
    public static readonly string[] ToWork =
    [
        "Off to work. The day won't wait for you.",
        "Come on, come on. Those hands won't earn your supper by themselves.",
    ];

    /// <summary>
    /// The leash's warning at 200 m from the nearest guard.
    /// </summary>
    public static readonly string[] LeashWarning =
    [
        "Oi! That's far enough. Back to work.",
        "One more step and we come for you.",
    ];

    /// <summary>
    /// A guard giving chase at 350 m.
    /// </summary>
    public static readonly string[] LeashChase =
    [
        "Runner! After them!",
        "That's it. You were warned.",
    ];

    /// <summary>
    /// A guard locking the slaves in for the night.
    /// </summary>
    public static readonly string[] Night =
    [
        "Back in the cage. Lights out.",
        "That's enough for today. In you go.",
    ];

    #endregion

    #region Earned freedom

    /// <summary>
    /// The player's opening, to any guard of its owner at 100 standing.
    /// </summary>
    public const string AskForMaster = "I want to speak with my master.";

    /// <summary>
    /// The player's answer to the master.
    /// </summary>
    public const string Thanks = "Thank you. I won't forget this.";

    /// <summary>
    /// The player's answer to a Holy Nation master.
    /// </summary>
    public const string ThanksHolyNation = "Praise Okran.";

    /// <summary>
    /// Each owner group's freedom lines.
    /// </summary>
    public static readonly IReadOnlyDictionary<OwnerGroup, FreedomLines> Freedom = new Dictionary<OwnerGroup, FreedomLines>
    {
        [OwnerGroup.Slavers] = new(
            "You? Fine. The boss has had an eye on you anyway. Stay put.",
            "I've been watching you. You work harder than any three of the others put together. Truth is, you stopped being stock a while ago. "
            + "You're one of us now, if you want it.",
            "Get those irons off. Go on, before I change my mind."),
        [OwnerGroup.Nobles] = new(
            "A slave asking for an audience. How bold. Wait here and keep your eyes down.",
            "My overseers speak well of you, which is rare enough to catch my attention. Diligence like yours deserves a better station. "
            + "Consider your debt to this house paid.",
            "Strike the chains. You are free to go."),
        [OwnerGroup.Bandits] = new(
            "Huh. Alright, I'll get the boss. Don't you move.",
            "You know what, you've got guts. Never once cried about it. Way I see it, you've earned a seat by the fire.",
            "Somebody get the key. This one walks."),
        [OwnerGroup.HolyNation] = new(
            "Okran sees all who labour. Wait here, and I will fetch the overseer.",
            "Your labour has been a prayer, and Okran has heard it. You came to us lost. Through toil you have found your way back to the light.",
            "Go in peace, child of Okran. Your bonds are lifted."),
        [OwnerGroup.Other] = new(
            "Wait here. I'll fetch the master.",
            "Your hard work hasn't gone unnoticed. After all this time, you're one of us. You've earned that much.",
            "Take off those chains. You're free."),
    };

    /// <summary>
    /// The Holy Nation master casting out a slave who isn't human, in order: two lines of the master's, then the release.
    /// </summary>
    public static readonly string[] CastOut =
    [
        "Okran does not suffer your kind among His faithful. Yet you laboured without a word of complaint.",
        "So you will not die in chains. You are cast out. Leave these lands and never return.",
        "Unchain it and see it past the gate.",
    ];

    /// <summary>
    /// The notice when a slave is freed.
    /// </summary>
    public const string FreedNotice = "Your master has set you free. Your gear stays where it was locked away.";

    #endregion

    #region Guards

    /// <summary>
    /// The player's three free questions to a guard.
    /// </summary>
    public static readonly string[] Questions =
    [
        "They pay you well for this?",
        "What's the boss like?",
        "You ever feel sorry for us?",
    ];

    /// <summary>
    /// A bribable guard's answers, a few wordings per question in <see cref="Questions"/> order.
    /// </summary>
    public static readonly string[][] BribableAnswers =
    [
        [
            "Pay? I haven't seen a full purse since spring. I've got debts that won't wait.",
            "If they paid me what this job is worth I'd own a house by now. I don't.",
            "Pay is a fine word for what they hand me. Barely buys a drink.",
        ],
        [
            "The boss eats well, I'll say that much. The rest of us get what's left.",
            "The boss? Couldn't tell you what the boss looks like by daylight. Never comes down here.",
            "Gets fatter every season while my boots fall apart. Draw your own conclusions.",
        ],
        [
            "Keep your voice down. Some of you don't deserve this, that's all I'll say.",
            "Sometimes. Not that it changes anything. Now quiet.",
            "I've seen worse folk walk free than some of the ones in these cages.",
        ],
    ];

    /// <summary>
    /// A loyal guard's answers, a few wordings per question in <see cref="Questions"/> order.
    /// </summary>
    public static readonly string[][] LoyalAnswers =
    [
        [
            "Never enough. But I earn every cat honestly.",
            "Could be better. Could be worse. I'm not complaining to the likes of you.",
            "Enough that I'm not about to throw it away for a slave.",
        ],
        [
            "The boss has kept this place standing for ten years. Show some respect.",
            "Hard but fair. More than you deserve to know.",
            "Best leader I ever served under. Say otherwise and see what happens.",
        ],
        [
            "Sorry for you? You'd have done the same to me if you'd had the chance.",
            "Not once. You lot made your choices.",
            "Feel sorry for the rock you're breaking. It works harder than you.",
        ],
    ];

    /// <summary>
    /// A loyal guard's vague answer to the second or third question.
    /// </summary>
    public static readonly string[] Vague =
    [
        "Can't say I think about it.",
        "Why do you care?",
        "Ask me again tomorrow.",
    ];

    /// <summary>
    /// The player's bribe offers: the irons, then the cage.
    /// </summary>
    public static readonly string[] BribeOffers =
    [
        "Here. Leave my irons loose tonight.",
        "Here. Leave my cage open tonight.",
    ];

    /// <summary>
    /// A bribable guard taking a bribe.
    /// </summary>
    public static readonly string[] BribeTaken =
    [
        "I never saw you. Tonight, after the second watch.",
        "Fine. But if anyone asks, you picked it yourself.",
    ];

    /// <summary>
    /// A loyal guard refusing a bribe.
    /// </summary>
    public static readonly string[] BribeRefused =
    [
        "You think I'm for sale? Put that away before I take it and your teeth with it.",
        "Try that again and you'll be breaking rock with broken fingers.",
    ];

    /// <summary>
    /// A guard asked to do both unlocks: the mocking refusal.
    /// </summary>
    public static readonly string[] BribeBoth =
    [
        "The cage and the irons both? They'd have me in the cell next to yours by breakfast.",
        "One favour, friend. Ask for two and I'll be the one wearing chains.",
    ];

    /// <summary>
    /// A guard catching a slave scrounging.
    /// </summary>
    public static readonly string[] CaughtScrounging =
    [
        "Hands where I can see them! Empty your pockets.",
        "Thieving, are we? Let's see what you've got.",
    ];

    /// <summary>
    /// A guard on its round catching a slave at a lock.
    /// </summary>
    public static readonly string[] CaughtAtLock =
    [
        "Get your hands off that lock!",
        "I heard that scratching from the yard. Step back from the bars.",
        "Picking at your irons again? Not while I stand here.",
        "You think the dark hides you? I can hear every click.",
        "Away from the door and keep your hands still.",
        "Try that again and the whole camp hears about it.",
    ];

    /// <summary>
    /// A minder stepping away from its slave for a moment.
    /// </summary>
    public static readonly string[] MinderBreak =
    [
        "Stay right here. I need a drink.",
        "Don't move. I'll be back before you miss me.",
        "I'm stepping away for a moment. You'd better be here when I return.",
        "Keep at your work. My eyes are never far.",
        "Wait here and don't get clever.",
        "My feet are killing me. Stay where I can find you.",
    ];

    /// <summary>
    /// A minder finding its slave gone.
    /// </summary>
    public static readonly string[] MinderAlarm =
    [
        "Where do you think you're going? Escapee!",
        "I turned my back for a moment! Catch that slave!",
        "The slave's run off! After them!",
        "Runaway! Bring them down!",
    ];

    /// <summary>
    /// What a guard calls to a slave walking off before it counts as escaping: it has a few seconds to stop or get back to its work.
    /// </summary>
    public static readonly string[] EscapeWarning =
    [
        "Hey! Get back here, slave!",
        "Stop right there. Don't make me chase you.",
        "Where are you off to? Back to work, now.",
        "I see you. One more step and you'll regret it.",
        "You there! Stop walking and get back to it.",
        "I won't tell you twice. Back to your work.",
        "Halt! Slaves don't wander.",
        "Don't even think about it. Back where you belong.",
    ];

    /// <summary>
    /// The notice when a search begins at the container.
    /// </summary>
    public const string SearchingNotice = "You start rummaging through it.";

    /// <summary>
    /// The notice for a find.
    /// </summary>
    public const string FoundNotice = "Scrounged: {0}.";

    /// <summary>
    /// The notice for nothing found.
    /// </summary>
    public const string FoundNothingNotice = "Nothing worth taking.";

    /// <summary>
    /// The notice when a container was searched today.
    /// </summary>
    public const string SearchedNotice = "Already searched today.";

    /// <summary>
    /// The menu row on a container.
    /// </summary>
    public const string ScroungeVerb = "Scrounge";

    /// <summary>
    /// The message for a change of standing: the slave's name, standing before and after, and the reason.
    /// </summary>
    public const string StandingNotice = "{0}: standing {1} to {2}, {3}.";

    /// <summary>
    /// The message when a guard called the slave back to its work.
    /// </summary>
    public const string CalledBackNotice = "{0} was called back to work. No penalty.";

    /// <summary>
    /// The message when standing reaches 25, 50 or 75.
    /// </summary>
    public const string MilestoneNotice = "Your owners trust you a little more.";

    /// <summary>
    /// The message when standing reaches 100.
    /// </summary>
    public const string TrustedNotice = "Your owners trust you now. You may ask a guard for your master.";

    /// <summary>
    /// The heading of the recent changes in the standing line's tooltip.
    /// </summary>
    public const string ChangesHeading = "Recent changes:";

    /// <summary>
    /// One recent change in the tooltip: the game day, standing before and after, and the reason.
    /// </summary>
    public const string ChangeRow = "Day {0}: {1} to {2}, {3}";

    /// <summary>
    /// The panel line with the last change.
    /// </summary>
    public const string LastChangeLabel = "Last change";

    /// <summary>
    /// The last change on the panel: the points and the reason.
    /// </summary>
    public const string LastChangeValue = "{0}, {1}";

    /// <summary>
    /// The reason for hours of work.
    /// </summary>
    public const string WorkReason = "work";

    /// <summary>
    /// The reason for a day without trouble.
    /// </summary>
    public const string QuietDayReason = "a quiet day";

    /// <summary>
    /// The reason for a day's gains: work and a quiet day.
    /// </summary>
    public const string DayReason = "a quiet day and your work";

    /// <summary>
    /// The reason for being seen sneaking or at a lock.
    /// </summary>
    public const string SeenReason = "seen sneaking or at a lock";

    /// <summary>
    /// The reason for being caught scrounging.
    /// </summary>
    public const string ScroungingReason = "caught scrounging";

    /// <summary>
    /// The reason for a bribe offered to a guard who takes none.
    /// </summary>
    public const string WrongBribeReason = "a bribe offered to the wrong guard";

    /// <summary>
    /// The reason for running off and coming back alone.
    /// </summary>
    public const string CameBackReason = "came back after running off";

    /// <summary>
    /// The reason for being caught after running.
    /// </summary>
    public const string CaughtRunningReason = "caught running";

    /// <summary>
    /// The reason for striking one of the owner's people.
    /// </summary>
    public const string StruckGuardReason = "struck one of your owners' people";

    /// <summary>
    /// The reason for a sale: standing starts again.
    /// </summary>
    public const string SoldReason = "sold to new owners";

    /// <summary>
    /// The reason shown for a guard's call back.
    /// </summary>
    public const string CalledBackReason = "called back to work, no penalty";

    #endregion

    #region Fellow slaves

    /// <summary>
    /// The player's talk with a fellow slave.
    /// </summary>
    public const string TalkToSlave = "How are you holding up?";

    /// <summary>
    /// A fellow slave's answers as its trust grows, lowest first.
    /// </summary>
    public static readonly string[] SlaveTalk =
    [
        "Leave me be. Talking only gets you noticed.",
        "Still breathing. That's something, I suppose.",
        "Better, with someone to talk to. Thank you for that.",
        "You're the only one here I'd trust with my life.",
    ];

    /// <summary>
    /// The tip at 40 trust, naming a bribable guard: {0} is the guard's name.
    /// </summary>
    public const string Tip = "Listen. {0} will take a bribe. Grumbles about pay louder than anyone.";

    /// <summary>
    /// The tip at 40 trust with no bribable guard to name.
    /// </summary>
    public const string TipNoGuard = "The guards are thinnest in the small hours. Remember that.";

    /// <summary>
    /// The lesson at 60 trust.
    /// </summary>
    public const string Lesson = "Watch how I hold my weight. Soft steps, and nobody hears you coming.";

    /// <summary>
    /// The blade at 80 trust.
    /// </summary>
    public const string Blade = "Take this. I kept it back from the work. Hide it well.";

    /// <summary>
    /// The player's whisper.
    /// </summary>
    public const string Whisper = "When the time comes, will you rise with me?";

    /// <summary>
    /// A fellow slave agreeing to rise.
    /// </summary>
    public static readonly string[] RiseYes =
    [
        "I'm with you. Just tell me when.",
        "I'd rather die on my feet. Count me in.",
    ];

    /// <summary>
    /// A fellow slave refusing to rise.
    /// </summary>
    public static readonly string[] RiseNo =
    [
        "Not me. I want to live to see the end of this.",
        "You'll get us all killed. Leave me out of it.",
    ];

    /// <summary>
    /// The player setting the hour, to a slave who agreed: midnight, the small hours, first light.
    /// </summary>
    public static readonly string[] SetHour =
    [
        "We rise at midnight.",
        "We rise in the small hours, when the guards are tired.",
        "We rise at first light.",
    ];

    /// <summary>
    /// The game hours of <see cref="SetHour"/>.
    /// </summary>
    public static readonly double[] Hours = [0, 3, 5];

    /// <summary>
    /// A rebel acknowledging the hour.
    /// </summary>
    public const string HourHeard = "Then we're ready. I'll pass the word.";

    /// <summary>
    /// A rebel rising.
    /// </summary>
    public static readonly string[] Rise =
    [
        "Now! Everyone, now!",
        "Break the chains!",
        "For freedom!",
    ];

    /// <summary>
    /// The player taking a slave who escaped with it into its squad.
    /// </summary>
    public const string JoinYes = "Come on, then. We stick together now.";

    /// <summary>
    /// A freed slave the player catches up with, offering to join.
    /// </summary>
    public static readonly string[] JoinOffer =
    [
        "There you are! I thought I'd never see you again. I'm with you, if you'll have me.",
        "You made it too. After what we went through, I'll follow you anywhere.",
    ];

    #endregion

    /// <summary>
    /// Every line above, for the punctuation test.
    /// </summary>
    public static IEnumerable<string> All() =>
    [
        .. ToTheCell, .. RollCall, .. ToTheDig, .. Rubbish, .. WalkBack, .. WalkBackHolyNation, .. WalkBackRebirth, .. WalkBackBuyersHere,
        .. EscortSetsOut, .. EscortNight, .. Bought, .. ToWork,
        .. LeashWarning, .. LeashChase, .. Night, AskForMaster, Thanks, ThanksHolyNation,
        .. Freedom.Values.SelectMany(f => new[] { f.Guard, f.Master, f.Release }), .. CastOut, FreedNotice, .. Questions,
        .. BribableAnswers.SelectMany(a => a), .. LoyalAnswers.SelectMany(a => a), .. Vague, .. BribeOffers, .. BribeTaken, .. BribeRefused,
        .. BribeBoth, .. CaughtScrounging, .. CaughtAtLock, .. MinderBreak, .. MinderAlarm, .. EscapeWarning, SearchingNotice, FoundNotice,
        FoundNothingNotice, SearchedNotice, ScroungeVerb, StandingNotice, CalledBackNotice, MilestoneNotice, TrustedNotice, ChangesHeading,
        ChangeRow, LastChangeLabel, LastChangeValue, WorkReason, QuietDayReason, DayReason, SeenReason, ScroungingReason, WrongBribeReason,
        CameBackReason, CaughtRunningReason, StruckGuardReason, SoldReason, CalledBackReason, TalkToSlave, .. SlaveTalk, Tip,
        TipNoGuard, Lesson, Blade, Whisper, .. RiseYes, .. RiseNo, .. SetHour, HourHeard, .. Rise, .. JoinOffer, JoinYes,
    ];
}
