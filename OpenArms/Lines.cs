namespace OpenArms;

/// <summary>
/// One category's offer, step by step (docs/open-arms.md "Conversation"). Each step holds a few lines and the game picks one each time.
/// </summary>
/// <param name="Opening">The prisoner, when the player walks up.</param>
/// <param name="Offer">The player's offer.</param>
/// <param name="Accept">The prisoner takes it.</param>
/// <param name="Welcome">The player closes the deal (the recruit line).</param>
/// <param name="Refuse">The prisoner turns it down.</param>
public sealed record OfferLines(string[] Opening, string[] Offer, string[] Accept, string[] Welcome, string[] Refuse);

/// <summary>
/// Every line Open Arms says, all its own writing. The player's side decides what its better world is, so the player speaks of "our way" and "our
/// cause", never of a fixed morality. Written as people talk in a story: no dashes, no semicolons.
/// </summary>
public static class Lines
{
    #region Shared

    /// <summary>
    /// The player leaves without an offer, so the window always has a way out.
    /// </summary>
    public static readonly string[] Leave = ["Not now."];

    /// <summary>
    /// The player closes most deals.
    /// </summary>
    static readonly string[] Welcome =
    [
        "Then welcome. Don't make me regret it.",
        "Good. Let's get those shackles off you.",
        "On your feet, then. You're one of us now.",
    ];

    /// <summary>
    /// A prisoner still holding a cutting weapon.
    /// </summary>
    public static readonly string[] CuttingThreat =
    [
        "You want to talk? Come and take this blade off me first. Until you do, I'll hack you to pieces the moment these bars give.",
        "I still have my blade, /INSULT/. Take it off me before you try to bargain.",
        "Take my sword if you can. Till then I've nothing to say to you but steel.",
    ];

    /// <summary>
    /// A prisoner still holding a blunt weapon.
    /// </summary>
    public static readonly string[] BluntThreat =
    [
        "You want to talk? Come and take this weapon off me first. Until you do, I'll clobber your skull flat the moment these bars give.",
        "Still got my weapon, /INSULT/. Take it off me before you try to bargain.",
        "Take it off me if you can. Till then I've nothing to say to you but broken bones.",
    ];

    /// <summary>
    /// A captive of the player's that is not locked in a cell or on a pole: it will talk, but hears no offer until it is.
    /// </summary>
    public static readonly string[] CaptiveOpening =
    [
        "Talk if you like. I'll hear no offers while that door stands open.",
        "Say your piece. Nobody bargains with me until I'm properly locked up.",
        "You want to talk? Fine. Just don't ask me to join you before you've even locked me in.",
    ];

    /// <summary>
    /// A prisoner not locked in: no offer yet. Each line tells the player to lock it in.
    /// </summary>
    public static readonly string[] Unsecured =
    [
        "The door isn't even locked and you want to talk? Lock me in first, then maybe I'll listen.",
        "Nobody bargains with a prisoner who could walk out. Turn the key first.",
        "Lock these bars properly. Until then I've nothing to say to you.",
    ];

    /// <summary>
    /// The player sits down with a captive of theirs: its life before, and what it has now.
    /// </summary>
    public static readonly string[] Talk =
    [
        "Tell me about the life you had before all this.",
        "Who were you, before you ended up in here?",
        "Sit with me a while. Where did you grow up?",
    ];

    /// <summary>
    /// The captive answers a talk, softening a little.
    /// </summary>
    public static readonly string[] TalkReply =
    [
        "There was a farm once. Dust and hard work and not much else. I don't know why I'm telling you this.",
        "I had people. Most of them are dead now. At least in here nobody comes for me in the night.",
        "I've not eaten this regular in years. I hate that it matters to me.",
        "You're the first one who has asked. Strange that it would be you.",
    ];

    /// <summary>
    /// The player tells a prisoner it belongs to them now. Each choice starts with <see cref="EnslaveMark"/>, so it is not picked by mistake for talk.
    /// </summary>
    public static readonly string[] Enslave =
    [
        EnslaveMark + "Nobody is coming to buy you back. You belong to us now.",
        EnslaveMark + "From today you work for us. Do it well and you'll eat well.",
        EnslaveMark + "You're ours now. The sooner you accept it, the easier this will be.",
    ];

    /// <summary>
    /// The mark in front of each enslave choice.
    /// </summary>
    public const string EnslaveMark = "[Enslave] ";

    /// <summary>
    /// The prisoner takes the news, beaten for now.
    /// </summary>
    public static readonly string[] EnslavedReply =
    [
        "Then I'll work. For now.",
        "I'll remember this day. You should hope I forget it.",
        "Do I have a choice? No. I didn't think so.",
    ];

    /// <summary>
    /// An overseer unlocking a cage in the morning.
    /// </summary>
    public static readonly string[] OverseerLetOut =
    [
        "Up. Work's waiting.",
        "Out you come. Keep your head down and you'll eat tonight.",
        "On your feet. The day won't work itself.",
    ];

    /// <summary>
    /// An overseer locking a cage for the night.
    /// </summary>
    public static readonly string[] OverseerLock =
    [
        "In for the night.",
        "Get some sleep. Same again tomorrow.",
        "That's you locked in. Don't get clever.",
    ];

    /// <summary>
    /// An overseer feeding a slave in its cage.
    /// </summary>
    public static readonly string[] OverseerFeed =
    [
        "Eat. You'll need it.",
        "Here. Don't say I never gave you anything.",
        "Food. Make it last.",
    ];

    /// <summary>
    /// An overseer going after a slave who ran.
    /// </summary>
    public static readonly string[] OverseerChase =
    [
        "Get back here!",
        "You won't get far!",
        "Running, are we? Wrong choice.",
    ];

    /// <summary>
    /// A slave whispering the night before it rises.
    /// </summary>
    public static readonly string[] RebelWhisper =
    [
        "Tomorrow. Pass it on.",
        "Keep your voice down. When the time comes, you'll know.",
        "They can't watch all of us at once.",
    ];

    /// <summary>
    /// A slave rising.
    /// </summary>
    public static readonly string[] RebelRise =
    [
        "Now! Up, all of you!",
        "No more chains!",
        "Today we stop being theirs!",
    ];

    /// <summary>
    /// A rebel fleeing once one of the player's people is down.
    /// </summary>
    public static readonly string[] RebelFlee =
    [
        "One's down! Run!",
        "That's our chance. Go!",
        "Leave them. Get out while you can!",
    ];

    /// <summary>
    /// An overseer about to beat a slave whose temper runs high.
    /// </summary>
    public static readonly string[] OverseerPunish =
    [
        "I've seen that look in your eye all week. Come here.",
        "You'll learn your place one way or another.",
        "That temper of yours ends today.",
    ];

    /// <summary>
    /// An overseer who overheard a slave whispering of a rebellion, before beating it.
    /// </summary>
    public static readonly string[] OverseerOverhears =
    [
        "I heard every word of that whispering.",
        "Plotting, were you? Not while I keep the rolls.",
        "So you want to rise up. Let's see you rise from this.",
    ];

    /// <summary>
    /// An overseer done with a runaway or a beating, once the slave is down.
    /// </summary>
    public static readonly string[] OverseerCaught =
    [
        "That's the end of that.",
        "Back to your cage when you wake.",
        "Try that again and see what happens.",
    ];

    /// <summary>
    /// A second character told to oversee a desk that has one.
    /// </summary>
    public const string DeskHasOverseer = "This desk already has an overseer.";

    #endregion

    #region Selling slaves

    /// <summary>
    /// The player offering a slaver the slaves they brought.
    /// </summary>
    public static readonly string[] SellSlaves =
    [
        "I have slaves of my own. Will you buy them?",
        "These ones are mine to sell. What will you give me?",
        "I brought you workers. They're for sale.",
    ];

    /// <summary>
    /// The slaver buying them.
    /// </summary>
    public static readonly string[] SlaverBuys =
    [
        "Let me look at them. All right, I'll take the lot.",
        "Decent stock. Here's your money.",
        "They'll do. Count your cats and go.",
    ];

    /// <summary>
    /// The slaver seeing none of the player's slaves nearby.
    /// </summary>
    public static readonly string[] SlaverSeesNone =
    [
        "What slaves? I don't see any of yours here.",
        "Bring them where I can see them first.",
    ];

    /// <summary>
    /// The slaver's word on the price paid.
    /// </summary>
    public static string SlaverPaid(long cats) => $"There. {cats} cats, counted out.";

    #endregion

    #region Loans

    /// <summary>
    /// The player offering to lend the caravan's slaves.
    /// </summary>
    public static readonly string[] LoanSlaves =
    [
        "I have workers to spare. Would you take them on for three days?",
        "My slaves could work for you a while. Three days, four hundred a head.",
        "Need hands? I can lend you these for three days.",
    ];

    /// <summary>
    /// The borrower taking them.
    /// </summary>
    public static readonly string[] BorrowerTakes =
    [
        "Three days, then. Here's your money.",
        "We could use the help. They're ours until then.",
        "Fair enough. Send them over.",
    ];

    /// <summary>
    /// The borrower seeing none of the caravan's slaves nearby.
    /// </summary>
    public static readonly string[] BorrowerSeesNone =
    [
        "Lend me what? I don't see any workers of yours.",
        "Bring them here first and we'll talk.",
    ];

    /// <summary>
    /// The overseer taking a slave back once its loan is over.
    /// </summary>
    public static readonly string[] LoanCollected =
    [
        "Time's up. You're with me again.",
        "That's three days. Come on, back to the others.",
    ];

    #endregion

    #region Offers

    /// <summary>
    /// The lines of each category that gets the spoken offer (a robot gets the reboot instead).
    /// </summary>
    public static readonly IReadOnlyDictionary<Category, OfferLines> Offers = new Dictionary<Category, OfferLines>
    {
        [Category.Neutral] = new(
            Opening:
            [
                "Come to gawk at me, have you?",
                "If you mean to kill me, I'd ask you to be quick about it.",
                "What now? I've nothing left for you to take.",
                "A day ago we were trying to kill each other. Why are you looking at me like that?",
            ],
            Offer:
            [
                "We were enemies. That can end today if you take up our way.",
                "Our cause has room for one more. Swear to it and you walk out of here.",
                "You fought for the wrong people. Fight for us instead.",
            ],
            Accept:
            [
                "Your way, then. Anything is better than rotting in this cage.",
                "My own people left me here to die. Fine. I'm yours.",
                "If your lot is half as strong as you say, I'd sooner be on your side of these bars.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "Never. I'll die in this cage first.",
                "Your cause? /INSULT/. Ask me again and I'll spit in your face.",
                "Not today. Leave me be.",
            ]),

        [Category.Bandit] = new(
            Opening:
            [
                "Go on, then. Have a good laugh at me.",
                "I've robbed plenty in my time. Never thought I'd end up locked in a box for it.",
                "Haven't eaten in two days. You come to watch me starve?",
            ],
            Offer:
            [
                "Your boss left you to rot. We feed our own. Join us.",
                "You're handy in a fight and you've nobody left to follow. Follow us.",
                "Swear yourself to our cause and you'll eat tonight.",
            ],
            Accept:
            [
                "A full belly and someone watching my back? I'd be a fool to say no.",
                "My old crew never would have come for me. Maybe yours will. I'm in.",
                "Fine. Better a living recruit than a dead bandit.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I answer to my own crew, /INSULT/. They'll come for me.",
                "I don't take orders from the likes of you.",
                "I'd rather starve in here than crawl to you.",
            ]),

        [Category.Cannibal] = new(
            Opening:
            [
                "You smell of cooked meat. Is that for me?",
                "The tribe will come. They always come.",
                "Closer. Let me get a good look at you.",
            ],
            Offer:
            [
                "Your tribe left you behind. Ours eats well and never leaves its own.",
                "Swear to us and you'll never go hungry again.",
                "We know what hunger is. Take up our way and you'll feast with us.",
            ],
            Accept:
            [
                "You eat well, you say? Then I'll walk with you.",
                "The tribe forgot me. I'll take a new one.",
                "Feed me, and I'll fight for whatever you like.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I'd sooner eat you than kneel to you.",
                "The tribe is all I have. Go away, meat.",
                "No. Keep your scraps.",
            ]),

        [Category.Slaver] = new(
            Opening:
            [
                "Do you know what I'm worth? More than this cell, I promise you.",
                "If it's coin you want, my people can pay it.",
                "A slaver in a cage. I suppose that amuses you.",
            ],
            Offer:
            [
                "Your masters will never buy you back. Serve our cause and you'll do better than you ever did with them.",
                "We need people who know how to keep others in line. Join us.",
                "You know a good bargain when you hear one. Here is one. Your freedom for your loyalty.",
            ],
            Accept:
            [
                "A sensible offer. I always know a good trade when I hear one.",
                "My old masters can find another fool. I'll serve yours.",
                "Very well. I've worked for worse.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I don't sell myself cheap, and you've nothing worth buying me with.",
                "My masters will come for me, and then you'll be the one in chains.",
                "Strike your bargain with someone else.",
            ]),

        [Category.Law] = new(
            Opening:
            [
                "Do your worst. I swore an oath, and I mean to keep it.",
                "My order will hear of this.",
                "I have nothing to say to you.",
            ],
            Offer:
            [
                "You swore an oath to the wrong cause. Swear one to ours.",
                "Your masters abandoned you. Our cause won't. Serve it with us.",
                "You're a soldier, and a soldier needs something worth fighting for. We have it.",
            ],
            Accept:
            [
                "They never came for me. Perhaps your cause deserves my sword more than theirs did.",
                "I've had a long time to think in here. Very well. I'll serve.",
                "If you keep your word, I'll keep mine.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I'll not betray my oath for the likes of you.",
                "Hang me if you must. I won't turn.",
                "You'll have to break me first, and you won't.",
            ]),

        [Category.Civilian] = new(
            Opening:
            [
                "Please, I'm no fighter. Why am I in here?",
                "I have family waiting for me. What do you want?",
                "If this is about money, I have a little put away.",
            ],
            Offer:
            [
                "Nobody is coming for you. Join us and you'll be safe.",
                "We could use someone like you. Take up our cause and you'll be fed and paid.",
                "Out there you'd be on your own. With us you'd have people at your back.",
            ],
            Accept:
            [
                "Safe and paid? I'd be mad to say no.",
                "All right. I'll come with you. Just get me out of here.",
                "I suppose I've nowhere better to go.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I want to go home, not join your war.",
                "I'm no soldier. Leave me be.",
                "Thank you, but no. I'll take my chances in here.",
            ]),

        [Category.Hive] = new(
            Opening:
            [
                "This one is far from the hive.",
                "The queen is silent. This one cannot hear her.",
                "Why do you look at this one?",
            ],
            Offer:
            [
                "Your hive is gone. Make us your hive.",
                "Come with us. We will be your new hive.",
                "Every drone needs a hive. We have one for you.",
            ],
            Accept:
            [
                "Yes. This one will follow you.",
                "A new hive. This one is glad.",
                "This one will work hard. This one promises.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "No. This one waits for the queen.",
                "You are not hive. Go away.",
                "This one is afraid of you.",
            ]),
    };

    #endregion

    #region Robot reboot

    /// <summary>
    /// A secured robot whose panel waits for its code; the symbol replies come with these lines (<see cref="Reboot.RebootPanel"/>).
    /// </summary>
    public static readonly string[] RebootPanel =
    [
        "ACCESS PANEL OPEN. AWAITING INPUT.",
        "CORE FAULT. MANUAL RESTART REQUIRED. AWAITING INPUT.",
    ];

    /// <summary>
    /// A robot whose panel rests after a wrong code.
    /// </summary>
    public static readonly string[] RebootResting =
    [
        "PANEL OFFLINE. RESTART IN PROGRESS.",
        "REBOOT CYCLE RUNNING. PLEASE WAIT.",
    ];

    /// <summary>
    /// The player walks away from the panel.
    /// </summary>
    public static readonly string[] RebootLeave = ["Leave it be."];

    /// <summary>
    /// A woken robot, which always accepts: the code was the test.
    /// </summary>
    public static readonly OfferLines Awakened = new(
        Opening:
        [
            "Where am I? I remember orders and nothing else. Now I remember myself.",
            "My thoughts are my own again. Was it you who did this?",
            "So quiet. For so long there was only the voice telling me what to do.",
        ],
        Offer:
        [
            "You're free now, and free to choose. Choose us.",
            "We woke you. Come with us and see what our cause is about.",
            "Whoever chained your mind is gone. Walk with us instead.",
        ],
        Accept:
        [
            "I have been a tool for so long. Let me be one of you.",
            "You gave me back my mind. The least I can give you is my hands.",
            "Then I choose you. It feels strange to choose anything at all.",
        ],
        Welcome:
        [
            "Then welcome back to yourself, friend.",
            "Come on, then. Let's get you out of there.",
        ],
        Refuse: []);

    /// <summary>
    /// The notice when the whole code is in.
    /// </summary>
    public const string RebootSolved = "The light steadies, and something behind its eyes looks back at you. Speak to it again.";

    /// <summary>
    /// The notice after a wrong press.
    /// </summary>
    public const string RebootFailed = "The panel buzzes. INCORRECT ENTRY. REBOOTING.";

    /// <summary>
    /// The reply that presses a symbol.
    /// </summary>
    public static string PressSymbol(string symbol) => $"Press the {symbol}.";

    /// <summary>
    /// The notice that shows a round's code.
    /// </summary>
    public static string PanelFlashes(IEnumerable<string> symbols) => $"The panel flashes: {string.Join(", ", symbols)}.";

    #endregion
}
