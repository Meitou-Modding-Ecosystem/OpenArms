using GutenStructure.Localisation;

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
        "Welcome. You'll eat with us tonight.",
        "Good choice. Let's find you some proper gear.",
        "Then it's done. Come on, the others will want to meet you.",
    ];

    /// <summary>
    /// A prisoner still holding a cutting weapon.
    /// </summary>
    public static readonly string[] CuttingThreat =
    [
        "You want to talk? Come and take this blade off me first. Until you do, I'll hack you to pieces the moment these bars give.",
        "I still have my blade, /INSULT/. Take it off me before you try to bargain.",
        "Take my sword if you can. Till then I've nothing to say to you but steel.",
        "Step a little closer. I've been sharpening this on the bars all night, so take it off me while you still can.",
        "You left me my blade. That was your first mistake. Take it off me before you make a second.",
        "Take this sword out of my hands first. Then I'll hear your words, and not a moment before.",
    ];

    /// <summary>
    /// A prisoner still holding a blunt weapon.
    /// </summary>
    public static readonly string[] BluntThreat =
    [
        "You want to talk? Come and take this weapon off me first. Until you do, I'll clobber your skull flat the moment these bars give.",
        "Still got my weapon, /INSULT/. Take it off me before you try to bargain.",
        "Take it off me if you can. Till then I've nothing to say to you but broken bones.",
        "I've still got something heavy in my hands. Come in and take it, and see what it does to your face.",
        "You forgot to take my weapon. I didn't forget I've got it.",
        "Take this off me first. Until then the only thing I'll say to you is with this.",
    ];

    /// <summary>
    /// A captive of the player's that is not locked in a cell or on a pole: it will talk, but hears no offer until it is.
    /// </summary>
    public static readonly string[] CaptiveOpening =
    [
        "Talk if you like. I'll hear no offers while that door stands open.",
        "Say your piece. Nobody bargains with me until I'm properly locked up.",
        "You want to talk? Fine. Just don't ask me to join you before you've even locked me in.",
        "I'm not going anywhere in these irons. Talk, if that's what you came for.",
        "Strange sort of prison with the door wide open. What do you want?",
        "I'll listen. Don't expect me to promise you anything while I'm half free.",
        "You keep me close, I'll give you that. Go on, then.",
        "I want to know what you mean to do with me. Tell me that first.",
        "Sit down if you're staying. My neck hurts from looking up at you.",
    ];

    /// <summary>
    /// A prisoner not locked in: no offer yet. Each line tells the player to lock it in.
    /// </summary>
    public static readonly string[] Unsecured =
    [
        "The door isn't even locked and you want to talk? Lock me in first, then maybe I'll listen.",
        "Nobody bargains with a prisoner who could walk out. Turn the key first.",
        "Lock these bars properly. Until then I've nothing to say to you.",
        "You can't keep me in here with that lock hanging open. I'll be gone by morning.",
        "Turn the key, fool. Then we'll see if you're worth talking to.",
        "I want out, and that open lock says I'll get my wish. Fix it if you want me to stay.",
        "Who leaves a cage unlocked? Lock it, and then come back and talk.",
        "Lock me in or let me go. I'm not bargaining with a door that swings.",
        "That lock isn't even shut. I don't talk terms with careless jailers.",
    ];

    /// <summary>
    /// The player sits down with a captive of theirs: its life before, and what it has now. The answer is the captive's category's
    /// (<see cref="TalkReplies"/>).
    /// </summary>
    public static readonly string[] Talk =
    [
        "Tell me about the life you had before all this.",
        "Who were you, before you ended up in here?",
        "Sit with me a while. Where did you grow up?",
        "I brought you something to eat. Tell me about yourself while you eat it.",
        "What do you miss most, from before?",
        "Have you got family out there somewhere?",
        "I'm not here to hurt you. I only want to talk. What was your life like?",
        "What did you do, before the fighting found you?",
        "How are you holding up in here?",
    ];

    /// <summary>
    /// The player tells a prisoner it belongs to them now. Each choice starts with <see cref="EnslaveMark"/>, so it is not picked by mistake for talk.
    /// </summary>
    public static readonly string[] Enslave =
    [
        EnslaveMark + "Nobody is coming to buy you back. You belong to us now.",
        EnslaveMark + "From today you work for us. Do it well and you'll eat well.",
        EnslaveMark + "You're ours now. The sooner you accept it, the easier this will be.",
        EnslaveMark + "Those irons are yours to wear from now on. So is the work.",
        EnslaveMark + "You'll labour for us now. Earn your keep and you'll be treated fairly.",
        EnslaveMark + "Forget your old name and your old masters. You serve us now.",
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
        "Fine. Point me at the work and leave me alone.",
        "I've been a slave before. I got out last time too.",
        "So that's what I am now. Something you own.",
        "You can chain my legs. You can't chain what I think of you.",
        "I'll do the work. Don't expect me to smile about it.",
        "Every day I'll be watching for my chance. Remember that.",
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
    /// A market overseer at its desk in the morning with no slaver to sell to.
    /// </summary>
    public static readonly string[] OverseerNoSlaver =
    [
        "No slaver near enough who'd trade with me. The lot of you stay put today.",
        "Nobody to sell to. Every slaver within walking distance would sooner stick a blade in me.",
        "I'm not marching a caravan into a town that wants my head. You stay in your cages.",
        "No buyers out there that won't cut me down on sight. Another day in the pens for you.",
        "The slavers round here won't deal with us. Somebody tell the boss.",
        "Not a friendly slaver for miles. Get comfortable.",
        "No market today. The only slavers out there are ones I won't walk up to.",
        "Can't sell you if there's nobody to buy you. Sit tight.",
        "Every slaver around would rather fight than haggle. We wait.",
        "No sale today. Find someone friendly who buys flesh and we march.",
    ];

    /// <summary>
    /// A rental overseer at its desk in the morning with no borrower to lend to.
    /// </summary>
    public static readonly string[] OverseerNoBorrower =
    [
        "Nobody near wants to hire our slaves and keep the peace with me. You stay here.",
        "No one to rent you out to today. The only takers would sooner kill me.",
        "I won't hand slaves to people who'd attack me on sight. Back to your cages.",
        "No borrowers around who'll deal with us. Somebody tell the boss.",
        "Not a friendly face for miles who needs hands. Another day at home.",
        "Can't lend you to anyone if nobody friendly is asking. Sit tight.",
        "Every outfit that might hire you wants my head first. We wait.",
        "No work out there for you today. Not from anyone worth trusting.",
        "Nobody to lend you to. Find a town that tolerates us and we march.",
        "No hire today. Better kept at home than walked into a fight.",
    ];

    /// <summary>
    /// A law enforcement overseer at its desk in the morning with no jail to hand its prisoners in at.
    /// </summary>
    public static readonly string[] OverseerNoJail =
    [
        "No jail near that will take our prisoners. They stay in the cages for now.",
        "I'm not walking a line of prisoners into a town that wants me hanged. We wait.",
        "Nobody keeping the law around here will deal with us today.",
        "No police station or garrison that's friendly. The prisoners stay put.",
        "Can't hand anyone in if every guard post out there is hostile. Sit tight.",
        "The only lawmen near would sooner arrest me than take a prisoner off my hands.",
        "No jail today. Somebody tell the boss.",
        "Not a friendly barracks for miles. The cages will have to hold them.",
        "No one to pay out bounties around here. We wait for better roads.",
        "Every jail in reach belongs to someone who hates us. They keep.",
    ];

    /// <summary>
    /// A market overseer calling out the town it walks its caravan to, <c>{0}</c> the town's name.
    /// </summary>
    public static readonly string[] OverseerToMarket =
    [
        "On your feet. We walk to {0}, and the slavers there will want a good look at you.",
        "{0} it is. Keep up and keep quiet.",
        "Market day in {0}. Stand straight when the buyers come round.",
        "I'll get a fair price for you lot in {0}, or I'll know why.",
        "Eyes front. It's a long walk to {0}.",
        "Nobody limps on the road to {0}. A limp knocks the price down.",
        "The slavers in {0} pay in good cats. Don't make me look a fool.",
        "Move along. {0} won't come to us.",
        "I want us in {0} before the dust picks up.",
        "Walk tidy. A buyer in {0} pays more for a slave who doesn't stumble.",
        "Still a ways to {0}. Save your breath for walking.",
        "Keep those chains quiet. I can hear you rattling all the way to {0}.",
        "Think of {0} as a fresh start. Somebody there might even be kind to you.",
        "You'll fetch more in {0} with your head up. Try it.",
        "I've sold slaves in {0} before. The buyers there don't haggle much.",
        "The road to {0} won't walk itself.",
        "Anyone who drops in the dust before {0} gets carried, and I won't be gentle about it.",
        "Pick up your feet. The slavers in {0} close their pens at dark.",
        "Wipe that look off your face before we reach {0}. Sullen slaves sell cheap.",
        "I didn't feed you all this time to sell you short in {0}.",
        "Keep in a line. The guards near {0} get twitchy around a straggling caravan.",
        "Run on the road to {0} and you'll wish the slavers had you instead.",
        "{0}, then a hot meal for me and a new master for you.",
        "Every one of you is worth good cats in {0}. Walk like it.",
    ];

    /// <summary>
    /// A rental overseer calling out the town it walks its caravan to, <c>{0}</c> the town's name.
    /// </summary>
    public static readonly string[] OverseerToRent =
    [
        "There's work for you in {0}. Somebody else's work, but you'll do it all the same.",
        "We're hiring you out in {0}. Behave and you'll come home in one piece.",
        "{0} needs strong backs. Lucky for them, I brought some.",
        "I've a deal to strike in {0}. You lot are the deal.",
        "On to {0}. Whoever takes you, you work for them as you'd work for me.",
        "Keep moving. They pay for hands in {0}, not for stragglers.",
        "Walk on. {0} is where you earn your keep this week.",
        "I mean to be in {0} by nightfall.",
        "The guards in {0} want hands for a few days. Mind your manners with them.",
        "Don't get comfortable in {0}. I'll be back for every one of you.",
        "Somebody in {0} is paying good cats for your sweat. Don't waste it.",
        "Work hard in {0} and the cage at home won't seem so bad.",
        "I'll know if you slack off in {0}. Word travels.",
        "A few days' work in {0}, then home. That's the whole of it.",
        "Stay in line. We'll reach {0} sooner if nobody wanders.",
        "Whoever borrows you in {0} gives you back to me. Remember that.",
        "The merchants in {0} want porters. Try not to drop anything.",
        "Long road to {0}. Longer if I have to keep stopping for you.",
        "I've promised {0} good workers. Don't make a liar of me.",
        "Keep walking. {0} has wells, and you'll drink when we get there.",
        "Nobody runs off in {0}. They hunt runaways there for sport.",
        "Think of {0} as a change of scenery. You'll still be working.",
        "I've rented hands out in {0} before. They feed them well enough.",
        "Step lively. The cats {0} pays are what keep your bowls full.",
    ];

    /// <summary>
    /// A rental overseer calling out the town it walks to, to take back slaves whose loan is over, <c>{0}</c> the town's name.
    /// </summary>
    public static readonly string[] OverseerToFetch =
    [
        "Time's up in {0}. Let's go and fetch our own back.",
        "The loan in {0} is over. I want every one of them home in one piece.",
        "Off to {0}. Somebody there has had the use of my slaves long enough.",
        "I'll count heads in {0}. If one's missing, someone pays for it.",
        "Back to {0} to collect what's ours.",
        "They had their days of work in {0}. Now they come home.",
        "I hope they fed them in {0}. I'm not paying for a starved slave.",
        "Walk on. The ones in {0} have earned a rest, and so have I.",
        "{0} again. Let's see how they treated my workers.",
        "Fetching day. {0} owes me a few tired slaves.",
        "I lent them to {0}, not gave them. Time to remind them of that.",
        "Keep pace. We pick up the rest in {0} and head home.",
        "The borrowers in {0} will want to keep them. They won't.",
        "Somewhere in {0} there's a slave waiting for me. Or hiding from me.",
        "We'll be in {0} soon. Then the caravan's whole again.",
        "Nobody keeps my slaves past their time, not even in {0}.",
        "Let's see what {0} made of them. Hopefully nothing broken.",
        "On to {0}. The loan's paid and the work's done.",
        "I'd rather be early in {0} than have them wander off.",
        "Into {0}, collect them, and out before the guards get ideas.",
        "Every day they stay in {0} is a day of work I'm not paid for.",
        "{0} has had its fill of my workers. Off we go.",
        "Stay close. In {0} we gather them up and nobody strays.",
        "The road to {0} is shorter coming back. It always is.",
    ];

    /// <summary>
    /// A law enforcement overseer calling out the town whose jail it walks its prisoners to, <c>{0}</c> the town's name.
    /// </summary>
    public static readonly string[] OverseerToJail =
    [
        "On your feet. The cells in {0} have your names on them.",
        "{0} it is. The guards there will know what to do with you.",
        "Walk. There's a bounty on some of you, and {0} pays it.",
        "I'll see every one of you behind bars in {0}.",
        "Keep moving. The law in {0} doesn't wait on thieves.",
        "No running. The guards in {0} hunt down runaways for the fun of it.",
        "You'll get a fair hearing in {0}. Or at least a dry cell.",
        "Eyes down and feet moving. We're bound for {0}.",
        "Anyone who stops walking gets dragged to {0}, and I won't be gentle about it.",
        "Your crimes caught up with you. Next stop, {0}.",
        "I want the cells in {0} full before dark.",
        "The jailers in {0} have seen worse than you. Don't try to impress them.",
        "Pick up your feet. {0} won't come to us.",
        "Every head here is worth something in {0}. Walk like you know it.",
        "Long road to {0}. Save your excuses for the guards.",
        "Keep in a line. The gate guards at {0} get twitchy around a crowd of convicts.",
        "Should have thought of {0} before you robbed honest folk.",
        "I've handed in worse than you at {0}. They all go quiet in the end.",
        "{0} has a cell for each of you, and a guard to watch it.",
        "March. The law in {0} keeps its prisoners fed, which is more than you deserve.",
        "Nobody wanders off. The road to {0} is full of things that eat stragglers.",
        "A few days in a cell in {0} might teach you some manners.",
        "Quiet in the line. Plead with the jailers in {0} if you must.",
        "We'll be in {0} soon. Then you're the guards' problem, not mine.",
    ];

    /// <summary>
    /// A law enforcement overseer handing its prisoners in at a jail.
    /// </summary>
    public static readonly string[] OverseerJailed =
    [
        "There. They're yours now. Lock them tight.",
        "Another lot for your cells. Count them if you like.",
        "Each one of these was caught fair. Do with them what the law says.",
        "I'll take the irons back, thanks. Your cells will hold them.",
        "Done. Feed them if you want, they're not my concern now.",
        "Those are the ones. Mind the quiet one. That one bites.",
        "All locked up. Back home we go.",
        "Into the cells with you. You had it coming.",
    ];

    /// <summary>
    /// A caravan slave's first words when talked to on a trip, by what it is being taken to do (condition 5233): the lines anyone says, and a
    /// Hiver's, who speaks of itself as "this one". <c>/OPENARMS_TOWN/</c> names the town the caravan heads for, or reads "town" without one.
    /// </summary>
    public static readonly IReadOnlyDictionary<Overseeing.Errand, (string[] Anyone, string[] Hive)> CaravanOpening =
        new Dictionary<Overseeing.Errand, (string[], string[])>
        {
            [Overseeing.Errand.Market] =
            (
                [
                    "So it's the slave market in /OPENARMS_TOWN/. At least tell me who's buying.",
                    "All this way to /OPENARMS_TOWN/ just to sell me on. You could have spared us both the walk.",
                    "I hear the slavers in /OPENARMS_TOWN/ look at your teeth before they pay. Is that true?",
                    "Another market, another master. What do you care what I think?",
                    "Whoever buys me in /OPENARMS_TOWN/, I hope they feed better than you do.",
                    "You'll get your cats for me. Don't expect me to smile for the buyer.",
                    "I won't beg. Sell me and be done with it.",
                    "/OPENARMS_TOWN/, is it? I knew a man who was sold there once. Nobody heard from him again.",
                    "Every step toward /OPENARMS_TOWN/ and my legs get heavier.",
                    "Talk all you like. By tomorrow I'll be somebody else's problem.",
                ],
                [
                    "This one is to be sold in /OPENARMS_TOWN/. This one will work for whoever pays.",
                    "The market in /OPENARMS_TOWN/. This one hopes the new master keeps a quiet house.",
                    "This one does not need to be told twice. This one walks.",
                    "A new master soon. This one has stopped counting them.",
                    "This one will stand straight for the buyers. A good price reflects well on you.",
                ]
            ),
            [Overseeing.Errand.Rent] =
            (
                [
                    "So I'm to sweat for strangers in /OPENARMS_TOWN/ while you count their cats.",
                    "Hired out like a pack beast. Who is it this time, the guards or some merchant?",
                    "Whoever borrows me in /OPENARMS_TOWN/ had better hand me back in one piece.",
                    "I'll work for them. I won't thank them for it.",
                    "Lent out and fetched back like a shovel. Is that all I am to you?",
                    "At least the work in /OPENARMS_TOWN/ will be different. Different is something.",
                    "Do I come back to the same cage after, or does that depend on how hard I work?",
                    "The guards in a place like /OPENARMS_TOWN/ don't go gentle on a borrowed slave. You know that.",
                    "Rented out. I've stopped counting how many masters I have.",
                ],
                [
                    "This one is lent to /OPENARMS_TOWN/. This one will work hard and come back.",
                    "Borrowed hands still work. This one understands.",
                    "Whoever takes this one in /OPENARMS_TOWN/, this one will obey them as it obeys you.",
                    "This one does not mind the work. This one minds the walking.",
                ]
            ),
            [Overseeing.Errand.Mine] =
            (
                [
                    "Down to the rocks again. My hands haven't healed from the last time.",
                    "Swinging a pick under this sun. You'd not last a morning at it yourself.",
                    "I'll dig your ore. Just keep the water coming.",
                    "Every load I haul out of that pit makes you richer and me older.",
                    "Digging again? I can still taste yesterday's dust.",
                    "Dig, haul, dig. At least the rocks don't shout at me.",
                    "If a beak thing wanders up while we're digging, I'm not standing still for it.",
                    "Fine. Show me the seam and get out of my light.",
                ],
                [
                    "Digging. This one is good at digging.",
                    "This one will carry ore until the sun goes down. Then it would like to eat.",
                    "Rocks are honest. This one likes rocks better than most masters.",
                    "This one's arms are tired, but this one will dig.",
                ]
            ),
            [Overseeing.Errand.Home] =
            (
                [
                    "Back to the cage, then. Funny how it starts to feel like home.",
                    "The road home always feels shorter. I don't know why.",
                    "Still yours, then. Nobody wanted me today, or you didn't want to let me go.",
                    "Home. If you can call it that.",
                    "My feet are raw. Tell me there's food waiting at the end of this.",
                    "Walking back the way we came. Did any of this go the way you wanted?",
                ],
                [
                    "Back to the cage. This one knows the way.",
                    "This one is glad to walk home. The road is long.",
                    "Still yours. This one does not mind.",
                ]
            ),
            [Overseeing.Errand.Law] =
            (
                [
                    "So it's the cells in /OPENARMS_TOWN/ for me. I've seen worse places to sleep.",
                    "Handing me to the law in /OPENARMS_TOWN/? You're no better than the guards.",
                    "Is there a bounty on my head? Tell me how much. I'd like to know what I'm worth.",
                    "The guards in /OPENARMS_TOWN/ won't be gentle. You know that.",
                    "Lock me up then. Cages don't last forever.",
                    "I never stole from anyone who didn't have it coming.",
                    "Fine. A cell in /OPENARMS_TOWN/ beats another night in your irons.",
                    "Whatever they pay you for me, it won't be enough.",
                    "You think a few days in a cell will change anything out here?",
                    "The law. Funny word for a pack of thugs with clubs.",
                ],
                [
                    "This one is to be handed to the guards in /OPENARMS_TOWN/. This one did what the others did.",
                    "A cell in /OPENARMS_TOWN/. This one has slept in smaller places.",
                    "This one will not run. The guards are many.",
                    "This one hopes the jailers feed their prisoners.",
                ]
            ),
        };

    /// <summary>
    /// An overseer treating a slave who can't walk differently: keeping it caged, carrying it, bandaging it, or leaving others behind.
    /// </summary>
    public static readonly string[] OverseerCrippled =
    [
        "You're no use at the bench if you can't even stand.",
        "Stay put. Nobody works a mine on one leg.",
        "Up on my shoulder, and don't wriggle.",
        "Hold still while this leg gets bound, then up you go.",
        "You can't walk, but you'll still fetch a price. Up you come.",
        "You'll stay in here until that leg mends.",
        "I've hauled sacks of grain heavier than you.",
        "Crawling won't get you far. The cage will do for now.",
        "Bleeding all over the road helps nobody. Let's bind that up.",
        "I can only carry one of you. The rest wait here.",
    ];

    /// <summary>
    /// An overseer putting leg irons on a captive in its cage.
    /// </summary>
    public static readonly string[] OverseerIrons =
    [
        "Hold still. These are coming with you wherever you go.",
        "Feet through the bars. I won't ask twice.",
        "There. Now you'll walk slow like the rest of them.",
        "I've locked better men than you in these.",
    ];

    /// <summary>
    /// An overseer dragging a body out of a cage.
    /// </summary>
    public static readonly string[] OverseerCorpse =
    [
        "This one's done. Someone come and take it away.",
        "Out you go. The cage is wanted.",
        "I'm not sleeping next to that smell. Out.",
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
    /// An overseer walking past a cage who catches its captive at its locks.
    /// </summary>
    public static readonly string[] OverseerCatchesPicking =
    [
        "I can hear you scratching at that lock. Get your hands off it.",
        "Caught you at it. That lock stays shut.",
        "Did you think nobody walks past here? Back away from the door.",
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
    public static string SlaverPaid(long cats) => ModText.Format("There. {1} cats, counted out.", cats);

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
                "I want out of this box. I'll tell you that much for free.",
                "My legs went numb an hour ago. Is that what you came to see?",
                "Another day in here and I'll start talking to the walls.",
                "You again. I was hoping it'd be someone with food.",
                "Go on, then. Say whatever you came to say.",
            ],
            Offer:
            [
                "We were enemies. That can end today if you take up our way.",
                "Our cause has room for one more. Swear to it and you walk out of here.",
                "You fought for the wrong people. Fight for us instead.",
                "There's a place for you with us if you want it. Think hard before you answer.",
                "I've seen how you fight. We could use that, if you'll take up our way.",
                "Leave your old loyalties in this cell and walk out with us.",
            ],
            Accept:
            [
                "Your way, then. Anything is better than rotting in this cage.",
                "My own people left me here to die. Fine. I'm yours.",
                "If your lot is half as strong as you say, I'd sooner be on your side of these bars.",
                "I've drifted long enough. I'll follow you for a while and see where it goes.",
                "Fine. You've fed me better than my last captain ever did.",
                "I'm tired of fighting the wrong people. Let me out and I'm with you.",
                "All right. But I want a proper blade back, not some rusted junk.",
                "Better your way than a slaver's leash. Count me in.",
                "You're all mad, the lot of you. I'll come anyway.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "Never. I'll die in this cage first.",
                "Your cause? /INSULT/. Ask me again and I'll spit in your face.",
                "Not today. Leave me be.",
                "I've heard that speech before. It got good people killed.",
                "No. I don't trust a word that comes out of your mouth.",
                "Keep me here till the roof rusts through. The answer stays no.",
                "Ask me when I can feel my legs again. Today it's no.",
                "I made my choices out there. I won't unmake them for you.",
                "Not a chance. I'd sooner take my luck with the beak things.",
            ]),

        [Category.Bandit] = new(
            Opening:
            [
                "Go on, then. Have a good laugh at me.",
                "I've robbed plenty in my time. Never thought I'd end up locked in a box for it.",
                "Haven't eaten in two days. You come to watch me starve?",
                "You can't keep me in here forever. Somebody always slips up.",
                "Got any food? No? Then what good are you?",
                "Look at you, strutting about. We'd have had your boots off in a heartbeat out there.",
                "If the boss saw me now he'd laugh himself sick.",
                "I want my knife back, and my boots, and a drink. In that order.",
                "What's it to be, then? Rope or the knife?",
            ],
            Offer:
            [
                "Your boss left you to rot. We feed our own. Join us.",
                "You're handy in a fight and you've nobody left to follow. Follow us.",
                "Swear yourself to our cause and you'll eat tonight.",
                "No more scraping the desert for scraps. Ride with us and you'll have a share.",
                "Your old gang won't come back for you. We would.",
                "You know how to survive out there. Put that to work for us.",
            ],
            Accept:
            [
                "A full belly and someone watching my back? I'd be a fool to say no.",
                "My old crew never would have come for me. Maybe yours will. I'm in.",
                "Fine. Better a living recruit than a dead bandit.",
                "I'll take a share over an empty gut any day. Deal.",
                "The boss never fed us like you've fed me in here. Alright, I'm yours.",
                "I'm sick of eating sand. Let me out and point me at something.",
                "Fair enough. Just don't expect me to stop swearing.",
                "You've got more cats than sense, taking me on. I like that.",
                "I knew I'd talk my way out of here one way or another.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I answer to my own crew, /INSULT/. They'll come for me.",
                "I don't take orders from the likes of you.",
                "I'd rather starve in here than crawl to you.",
                "Join you? You'd have me cleaning boots by morning.",
                "I've cut throats for less than what you just said to me.",
                "No. A bandit with a master is just a slave with a knife.",
                "Keep your speeches. Bring me food or bring me nothing.",
                "My crew would gut me if they heard I'd turned. No thanks.",
                "I'll get out of here my own way, and you won't like it.",
            ]),

        [Category.Cannibal] = new(
            Opening:
            [
                "You smell of cooked meat. Is that for me?",
                "The tribe will come. They always come.",
                "Closer. Let me get a good look at you.",
                "So hungry. You don't know what hungry is.",
                "The fires are burning on the plains tonight. I can feel them.",
                "Soft hands, soft belly. You've never gone a week without eating.",
                "I want meat. Real meat. Not this gruel.",
                "Why do you keep coming back? Are you fattening me up?",
                "The wizard said we'd eat the whole world one day. I'm still waiting.",
            ],
            Offer:
            [
                "Your tribe left you behind. Ours eats well and never leaves its own.",
                "Swear to us and you'll never go hungry again.",
                "We know what hunger is. Take up our way and you'll feast with us.",
                "Out there you fight the paladins for every scrap. With us there's always food.",
                "Be part of our tribe now. We look after our own.",
                "Leave the plains behind. You'll eat at our fire every night.",
            ],
            Accept:
            [
                "You eat well, you say? Then I'll walk with you.",
                "The tribe forgot me. I'll take a new one.",
                "Feed me, and I'll fight for whatever you like.",
                "A new tribe. Yes. I like the sound of that.",
                "The plains were always hungry. Maybe your land isn't.",
                "I'll come. Just keep the meat coming.",
                "You didn't eat me when you could have. That means something.",
                "Alright. Your fire, your tribe. I'll guard it with my teeth.",
                "I'm done starving. Take me with you.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I'd sooner eat you than kneel to you.",
                "The tribe is all I have. Go away, meat.",
                "No. Keep your scraps.",
                "You talk like a paladin. I hate paladins.",
                "My tribe will come and pick your bones clean.",
                "I won't eat your way. I eat my own way.",
                "No tribe but mine. Never.",
                "Go away. You make my stomach growl.",
                "Ask me again when I'm less hungry. You'll be sorry if you do it now.",
            ]),

        [Category.Slaver] = new(
            Opening:
            [
                "Do you know what I'm worth? More than this cell, I promise you.",
                "If it's coin you want, my people can pay it.",
                "A slaver in a cage. I suppose that amuses you.",
                "I've put hundreds in cages like this. I never thought much about the view.",
                "These shackles are cheap. Whoever sold them to you robbed you.",
                "You can't keep me here. People in Heng know my name.",
                "Let's talk like traders, shall we? Everyone has a price.",
                "I suppose you want to gloat. Get it over with.",
                "My guild pays well for its people. Think about that before you do anything rash.",
            ],
            Offer:
            [
                "Your masters will never buy you back. Serve our cause and you'll do better than you ever did with them.",
                "We need people who know how to keep others in line. Join us.",
                "You know a good bargain when you hear one. Here is one. Your freedom for your loyalty.",
                "Nobody at the Slave Markets is coming for you. We're the only offer you'll get.",
                "You know the trade routes and the people on them. That makes you useful to us.",
                "Swear to our cause and you'll never wear a collar. Refuse and you might.",
            ],
            Accept:
            [
                "A sensible offer. I always know a good trade when I hear one.",
                "My old masters can find another fool. I'll serve yours.",
                "Very well. I've worked for worse.",
                "I know when the market has turned. Very well, I'm yours.",
                "Better to hold the leash than wear it. I'll come.",
                "You drive a hard bargain. I respect that. Agreed.",
                "My guild wrote me off the moment I was taken. Their loss.",
                "I'll serve you as long as you keep paying. That's honest, at least.",
                "I want out more than I want my pride. Deal.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I don't sell myself cheap, and you've nothing worth buying me with.",
                "My masters will come for me, and then you'll be the one in chains.",
                "Strike your bargain with someone else.",
                "I don't work for amateurs. Look at these locks.",
                "You'd sell me the moment it paid. I know because I would.",
                "I've broken stronger people than you. I won't be bought by you.",
                "I'll be back in Heng within the month. You'll still be here.",
                "No deal. The terms are an insult.",
                "Ask me again after my guild sends its answer. You won't like it.",
            ]),

        [Category.Law] = new(
            Opening:
            [
                "Do your worst. I swore an oath, and I mean to keep it.",
                "My order will hear of this.",
                "I have nothing to say to you.",
                "You can't keep me here. Holding one of us is a crime in itself.",
                "I'll remember your face for the bounty board.",
                "My captain will be looking for me. You'd be wise to let me go.",
                "I've locked up worse than you. Funny how it turns around.",
                "I won't beg. Don't waste your time waiting for it.",
                "So this is what the inside of a cell looks like. I always wondered.",
            ],
            Offer:
            [
                "You swore an oath to the wrong cause. Swear one to ours.",
                "Your masters abandoned you. Our cause won't. Serve it with us.",
                "You're a soldier, and a soldier needs something worth fighting for. We have it.",
                "Your lords sent you to die and forgot your name. We won't forget it.",
                "Keep your sense of duty. Just give it to people who deserve it.",
                "You kept order for them. Keep it for us now.",
            ],
            Accept:
            [
                "They never came for me. Perhaps your cause deserves my sword more than theirs did.",
                "I've had a long time to think in here. Very well. I'll serve.",
                "If you keep your word, I'll keep mine.",
                "My oath was to people who've forgotten me. I'll make a new one.",
                "I watched my lords do things no law could excuse. I'll follow you instead.",
                "Very well. But I'll keep my own sense of right, and you'll hear about it.",
                "You've treated me with more honour than my own captain did. I'm with you.",
                "I want to do some good with this sword before I die. Show me how.",
                "So be it. Unlock the door and I'll swear it properly.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I'll not betray my oath for the likes of you.",
                "Hang me if you must. I won't turn.",
                "You'll have to break me first, and you won't.",
                "An oath means nothing if you trade it away in a cell.",
                "I took a vow. I keep my vows.",
                "My people would hang me as a traitor, and they'd be right to.",
                "No. Every day I sit here is a day I keep faith.",
                "I won't serve outlaws. Not now, not ever.",
                "Save your breath. My answer was decided the day I took the oath.",
            ]),

        [Category.Civilian] = new(
            Opening:
            [
                "Please, I'm no fighter. Why am I in here?",
                "I have family waiting for me. What do you want?",
                "If this is about money, I have a little put away.",
                "I was only passing through. I didn't do anything to you.",
                "I want to go home. Please, just let me go home.",
                "Is it day or night out there? I've lost track.",
                "I'm cold and I'm frightened and I don't know what you want from me.",
                "You're not going to sell me, are you? Please tell me you're not.",
                "I'll do whatever you say. Just don't hurt me.",
            ],
            Offer:
            [
                "Nobody is coming for you. Join us and you'll be safe.",
                "We could use someone like you. Take up our cause and you'll be fed and paid.",
                "Out there you'd be on your own. With us you'd have people at your back.",
                "We need more than fighters. Someone who can cook, or count, or mend is worth a lot to us.",
                "Join us and you'll never travel those roads alone again.",
                "You've nothing to go back to that we can't give you. Come with us.",
            ],
            Accept:
            [
                "Safe and paid? I'd be mad to say no.",
                "All right. I'll come with you. Just get me out of here.",
                "I suppose I've nowhere better to go.",
                "I can cook a bit, and I can count. If that's useful, I'll come.",
                "The road isn't safe for a body alone. I'd rather be with you.",
                "You've been kinder to me than the guild ever was. Yes.",
                "I'm scared of you, but I'm more scared of being out there alone. I'll come.",
                "My shop burned. My family left. Fine. You're what I have now.",
                "If you'll keep the bandits off me, I'll work hard for you.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "I want to go home, not join your war.",
                "I'm no soldier. Leave me be.",
                "Thank you, but no. I'll take my chances in here.",
                "I've children. I can't go running off with the likes of you.",
                "I'm a trader, not a fighter. I'd only get myself killed.",
                "Please, no. I just want my old life back.",
                "I won't. I'm sorry. I can't.",
                "You took me from my caravan. Why would I ever follow you?",
                "I'm frightened enough already. Don't ask me that.",
            ]),

        [Category.Hive] = new(
            Opening:
            [
                "This one is far from the hive.",
                "The queen is silent. This one cannot hear her.",
                "Why do you look at this one?",
                "This one wants out. Please.",
                "The cage is very small. The hive was very large.",
                "This one has done nothing wrong. This one only did its work.",
                "Is the prince angry? Does the prince know where this one is?",
                "This one is hungry. Hivers need very little, but this one needs some.",
                "You are not hive. You smell wrong. But you came back.",
            ],
            Offer:
            [
                "Your hive is gone. Make us your hive.",
                "Come with us. We will be your new hive.",
                "Every drone needs a hive. We have one for you.",
                "You don't have to be deadhive. Join us and you belong somewhere again.",
                "We have work for you, and food, and others beside you.",
                "The queen can't hear you now. We can.",
            ],
            Accept:
            [
                "Yes. This one will follow you.",
                "A new hive. This one is glad.",
                "This one will work hard. This one promises.",
                "This one was deadhive. Now this one has a hive again.",
                "You are strange, but you are kind. This one will come.",
                "This one will carry, and mine, and fight. Whatever the hive needs.",
                "The queen is quiet. Your voice is not. This one will listen to your voice.",
                "Yes. Yes. This one does not want to be alone.",
                "This one will be a good drone for you.",
            ],
            Welcome: Welcome,
            Refuse:
            [
                "No. This one waits for the queen.",
                "You are not hive. Go away.",
                "This one is afraid of you.",
                "The prince would not allow it.",
                "This one belongs to the hive. Always.",
                "No. No. This one cannot.",
                "The queen will call. This one must be here when she calls.",
                "This one does not trust you. You smell of iron and blood.",
                "This one is tired. Ask later. Maybe.",
            ]),
    };

    /// <summary>
    /// A captive that would join turning the offer down because it outclasses the player's fighters (docs/open-arms.md "Strength"), by category.
    /// </summary>
    public static readonly IReadOnlyDictionary<Category, string[]> TooStrong = new Dictionary<Category, string[]>
    {
        [Category.Neutral] =
        [
            "Follow you? I've seen your fighters. I could take any two of them with my hands tied.",
            "I'd be the strongest blade in your crew. That's not a crew worth joining.",
            "Come back when your people can stand up to someone like me.",
            "I don't kneel to folk I could beat in a fair fight.",
        ],

        [Category.Bandit] =
        [
            "You lot? I've robbed tougher caravans than your whole band.",
            "My old boss would laugh himself sick. Me, taking orders from weaklings like yours.",
            "Get some real fighters first. Then maybe we talk.",
            "I'd end up carrying your sorry crew through every scrap. No thanks.",
        ],

        [Category.Cannibal] =
        [
            "Your warriors are soft meat. I do not follow meat.",
            "The strong eat the weak. Look at you. Now look at me.",
            "I would be feasting on your people inside a week. Find stronger ones.",
            "Bring me a fighter who can make me bleed. Then I listen.",
        ],

        [Category.Slaver] =
        [
            "I've put collars on people tougher than your best. Why would I follow you?",
            "Weak masters get their throats cut. I won't be standing next to you when it happens.",
            "Your crew wouldn't last a day on the slave roads.",
            "I know what your fighters are worth. Not much, and not me.",
        ],

        [Category.Law] =
        [
            "I've cut down bandit lords stronger than anyone you've got. I won't serve beneath them.",
            "A soldier follows strength. You haven't any to show me.",
            "Your people couldn't hold a gate against a handful of Dust Bandits. I'll stay in here.",
            "Train your rabble first. Then ask me again.",
        ],

        [Category.Civilian] =
        [
            "I've seen your fighters. I'd be safer in this cage than out there with them.",
            "No offence, but I could knock your best one down myself.",
            "If I join you, who keeps me alive? Not that lot.",
            "Find some proper guards first. I'm not dying for a weak crew.",
        ],

        [Category.Hive] =
        [
            "This one has seen your warriors. They are weak. This one serves the strong.",
            "The Queen chose soldiers who could win. Your drones would lose.",
            "This one would be your strongest. That is wrong. Ask again when it is not.",
            "Weak hive, weak drones. This one stays.",
        ],
    };

    /// <summary>
    /// The captive's answer to a talk (<see cref="Talk"/>), by category: its life before, what it misses, how it feels about the player now. A robot
    /// that has not woken answers as a skeleton whose mind is still fogged.
    /// </summary>
    public static readonly IReadOnlyDictionary<Category, string[]> TalkReplies = new Dictionary<Category, string[]>
    {
        [Category.Neutral] =
        [
            "There was a farm once. Dust and hard work and not much else. I don't know why I'm telling you this.",
            "I had people. Most of them are dead now. At least in here nobody comes for me in the night.",
            "I've not eaten this regular in years. I hate that it matters to me.",
            "You're the first one who has asked. Strange that it would be you.",
            "I hauled copper near Squin for a while. Broke my back for a handful of cats a week.",
            "My mother kept a stall in the Hub, back when it still had people in it. I used to steal her dried meat and blame the dogs.",
            "I signed on as a caravan guard once. Three weeks out, the beak things came. I was the only one who walked home.",
            "I miss rain that doesn't burn. Isn't that a strange thing to miss?",
            "I was good with a crossbow. Sold it for food one bad season and never got another.",
            "Honestly? I was going nowhere. Fighting for whoever paid, drinking whatever they poured.",
            "There was a girl in Stack who said she'd wait for me. I doubt she did. I wouldn't have.",
            "Sake. That's what I miss most. Warm sake and a roof that doesn't leak.",
            "I grew up thinking the whole world was sand and rust. Then I saw the swamp and wished it was.",
            "You want to know who I was? A fool with a sword. Now I'm a fool in a cage.",
            "I don't hate you, if that's what you're wondering. I'm too tired to hate anyone.",
        ],

        [Category.Bandit] =
        [
            "I wasn't always a bandit. I was a farmer, till a drought took the crop and the tax man took the rest.",
            "The Dust King's lot took me in when I was half dead. Gave me a sword and a rag for my face. That was family, of a sort.",
            "You know what hungry does to a person? Makes you do things. I did things.",
            "We had a fire every night out there. Someone always had a story. I miss the stories more than the loot.",
            "I'll tell you a secret. I never once killed a man who wasn't trying to kill me. Robbed a few, sure.",
            "My brother rode with us. Samurai cut him down outside Stoat. I was too slow to help.",
            "First thing I ever stole was a loaf of bread. Got caught, got beaten, stole another one the next day.",
            "You're alright, for a jailer. Don't let it go to your head.",
            "The bounty hunters have my face on every board from here to the Hub. I'm almost proud of that.",
            "I always meant to save up and buy a little shack somewhere. Never got past the first bag of cats.",
            "I can't remember the last time someone talked to me without wanting something. Do you want something?",
            "I had a dog once. Bonedog pup. Followed me everywhere till the bounty hunters shot it.",
            "Out there, everybody's trying to rob everybody. At least we were honest about it.",
            "You keep coming back. Most folk would've just let me rot.",
            "Truth is, I'm tired. Running and fighting and running again. Maybe this cage is the first rest I've had.",
        ],

        [Category.Cannibal] =
        [
            "On the plains we eat what we catch. Sometimes we catch nothing for days. You learn to wait.",
            "The old wizard taught me to carve. Bone, wood, anything. I was good at it.",
            "My mother sang to the fires at night. I can still hear it if I close my eyes.",
            "The paladins came and burned our huts. We ran into the long grass. Not all of us came out.",
            "You give me food and ask for nothing. I don't understand you.",
            "We don't think of it as evil, eating the dead. Why waste good meat? The dead don't mind.",
            "I had a little sister. She was faster than me. She's probably still out there running.",
            "In the tribe, the strong eat first. I was never the strong one.",
            "This gruel is terrible. But it comes every day. On the plains nothing comes every day.",
            "I used to sit on the rocks and watch the sun go down over the plains. I want to see that again.",
            "The others say outsiders are only meat. You talk too much to be only meat.",
            "We are not born cannibals, you know. We are born hungry, like everyone.",
            "Sometimes I dream of a full belly and a place to sleep where nobody wants to eat me back.",
            "You're the first outsider who hasn't screamed at the sight of my teeth.",
            "I am not so hungry today. That's because of you. I don't know how to feel about that.",
        ],

        [Category.Slaver] =
        [
            "I started out keeping the books for a slave camp. Numbers don't scream, you see. It was easier that way.",
            "My father sold slaves at the Slave Markets, and his father before him. Nobody ever asked me what I wanted.",
            "Every slaver tells himself they're better off with us. Fed, housed, worked. Funny how it sounds different from in here.",
            "I had a house in Heng with a garden on the roof. Imagine that. A garden, in the desert.",
            "I once bought a hiver for two hundred cats and sold him for nine hundred. Proudest day of my career. It doesn't feel so grand now.",
            "You treat me better than I treated any of mine. I don't know if that's mercy or a lesson.",
            "The guild is all contracts and favours. Nobody there would cross the street for me.",
            "I used to drink with the nobles. They called me a friend. None of them will spend a cat to get me out.",
            "There was a boy at Eyesocket who wouldn't stop singing. I had him beaten for it. I keep hearing that song in here.",
            "You want honesty? I liked the money. I liked the power more.",
            "Funny thing about chains. They feel heavier from this side.",
            "I always told myself the Holy Nation was worse. Rebirth, the mines. Maybe we were all the same.",
            "I can read, you know. Most of my lot can't. I used to read to the slaves sometimes, when nobody was watching.",
            "If you're expecting me to cry about my sins, you'll be waiting a while. But I do think about them.",
            "I never asked any of them who they were before. Strange that you'd ask me.",
        ],

        [Category.Law] =
        [
            "I joined the guard because my father did. He died in a cannibal raid when I was twelve.",
            "I've hanged men for less than what you've done. I've started to wonder if they deserved it.",
            "Every morning in the barracks started the same. Drills, inspection, rice. I miss the rice, honestly.",
            "We were told the outlaws were animals. You don't talk like an animal.",
            "My captain was a good man. The lords above him were not. They're the ones who sent us out here.",
            "I took a bribe once. Small one. A trader's boy who'd stolen bread. I let him go. I've never regretted it.",
            "I had a wife in the city. She'll have been told I'm dead by now. Maybe it's better that way.",
            "The law protects the people who write it. I knew that long before you caught me.",
            "When I was a recruit I thought the uniform made me someone. Now look at me.",
            "My mother hoped I'd be a merchant. Said soldiers always end up in a cage or a grave. She was half right.",
            "I've stood watch on walls so long I can tell the hour by the light on the stones.",
            "You keep your word about the food. That's more than some officers I served under.",
            "I once carried a wounded outlaw three miles to a doctor. My sergeant called me a fool. I'd do it again.",
            "There are good people on both sides of these bars. I used to think that was a weakness. I'm not so sure now.",
            "I won't pretend I like you. But I'll admit I respect you.",
        ],

        [Category.Civilian] =
        [
            "I ran a little food stall. Nothing grand, but people came back. That was enough for me.",
            "I grew greenfruit and riceweed with my father. The soil was poor, but we got by.",
            "I've three children. The eldest will be looking after the others now. She's very brave.",
            "I was with a Traders Guild caravan. We were supposed to be safe. They told us the road was safe.",
            "I used to haggle at the market every morning. I miss the noise of it.",
            "My husband mends armour. He'll be worried sick. Will you tell him I'm alive, if you pass that way?",
            "I never wanted adventure. I wanted a roof and a full pot and a quiet evening.",
            "We saved for years to buy a cart. The bandits took it in an afternoon.",
            "I can sew, and cook, and keep accounts. Nobody's ever asked me about any of it before.",
            "My mother used to say that out here you either have walls or you have nothing. She was right.",
            "I'm not as frightened today. I think it's because you keep coming back to talk.",
            "I taught children their letters for a while. Most of them are grown now, if they lived.",
            "There's a smell when the hemp is drying in the sun. You wouldn't think you'd miss a thing like that.",
            "I kept a ledger of every cat I ever earned. Silly, isn't it? Now it's all gone.",
            "Thank you for asking. Truly. I'd started to feel like nobody would ever ask me anything again.",
        ],

        [Category.Hive] =
        [
            "This one worked in the hive's farm. The cactus was tall. The work was good.",
            "In the hive, nobody asks who you are. You are what you do. This one carried stone.",
            "The queen's voice is warm. Like the sun on your back. This one misses it very much.",
            "This one was a soldier drone once. This one was not very good at it.",
            "The prince was strict but fair. This one was afraid of him. All of us were afraid of him.",
            "Why does your kind want to know about this one? Your kind is curious. Hivers are not curious.",
            "This one had sisters in the hive. Many, many sisters. This one does not know where they are now.",
            "When the queen goes quiet, a hiver becomes deadhive. This one does not want to be deadhive.",
            "This one likes the food you bring. It is better than hive food. Do not tell the prince.",
            "The hive is loud. Clicking, digging, talking. Here it is too quiet. This one does not like quiet.",
            "Your kind thinks hivers are all the same. This one likes to sing while working. Not all hivers sing.",
            "This one remembers the first time leaving the hive. The sky was very big. This one was afraid.",
            "You talk to this one like a person. This one does not know what to do with that.",
            "Western hive, southern hive. Your kind thinks it matters. To this one, a hive is a hive.",
            "This one feels calmer when you visit. This one does not know why.",
        ],

        [Category.Robot] =
        [
            "MEMORY DAMAGED. I remember a city of iron. Tall towers. A great many of us.",
            "I do not eat. I do not sleep. I only wait. Waiting is all I know how to do now.",
            "There was an empire once. I served it. I cannot remember its name. That troubles me.",
            "My joints are stiff. Do you have a repair kit? No? I thought not.",
            "I have watched the sand bury cities. You will not believe how long I have watched.",
            "ERROR. ERROR. Apologies. I do not mean to do that. The words come on their own.",
            "Someone once gave me orders. The voice is gone now. Your voice is the only one left.",
            "I think I liked music, once. I am not sure what music is anymore.",
            "You flesh things live such short lives. And yet you spend so much of it talking to me.",
            "I remember the sound of rain on metal. It was peaceful. There is very little rain now.",
            "Why do you speak with me? I am only a machine in a cage.",
            "My last master put me in the mines. Ten thousand days. Maybe more. I lost count.",
        ],
    };

    #endregion

    #region Robot reboot

    /// <summary>
    /// A secured robot whose panel waits for its code.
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
    /// The player opens the panel, and the robot shows its code.
    /// </summary>
    public static readonly string[] RebootOpen = ["Watch the lights on the panel."];

    /// <summary>
    /// The robot shows the first round of its code (<c>/OPENARMS_CODE/</c>).
    /// </summary>
    public static readonly string[] RebootSequence =
    [
        "RESTART SEQUENCE: /OPENARMS_CODE/. ENTER SEQUENCE.",
        "MANUAL RESTART. INPUT REQUIRED: /OPENARMS_CODE/.",
    ];

    /// <summary>
    /// A right press in the middle of a round.
    /// </summary>
    public static readonly string[] RebootAccepted =
    [
        "INPUT ACCEPTED.",
        "INPUT LOGGED. CONTINUE.",
    ];

    /// <summary>
    /// A round done: the robot shows the next, one symbol longer (<c>/OPENARMS_CODE/</c>).
    /// </summary>
    public static readonly string[] RebootNextRound =
    [
        "SEQUENCE VALID. NEXT SEQUENCE: /OPENARMS_CODE/.",
        "STAGE CLEARED. ENTER: /OPENARMS_CODE/.",
    ];

    /// <summary>
    /// The robot's bark after a wrong press, before its coma.
    /// </summary>
    public static readonly string[] RebootWrong =
    [
        "INCORRECT ENTRY. REBOOTING.",
        "INVALID INPUT. FORCED RESTART.",
    ];

    /// <summary>
    /// The robot's bark when the whole code is in; talked to again, it is itself.
    /// </summary>
    public static readonly string[] RebootComplete =
    [
        "SEQUENCE COMPLETE. CORE RESTORED.",
        "RESTART SUCCESSFUL. CONTROL RETURNING.",
    ];

    /// <summary>
    /// The reply that presses a symbol.
    /// </summary>
    public static string PressSymbol(string symbol) => ModText.Format("Press the {1}.", ModText.Get(symbol));

    #endregion
}
