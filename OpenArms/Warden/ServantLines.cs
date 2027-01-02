namespace OpenArms.Warden;

/// <summary>
/// The own words of Moe, Larry and Curly, the Dust Prince's servants (<see cref="RaidLeaders.DustKingsServants"/>): what each says caged, offered
/// a place, as a slave, in a player's squad, when one of the others is caged, dies or joins, and in a fight (docs/open-arms.md "Raid leaders").
/// </summary>
public static class ServantLines
{
    /// <summary>
    /// Moe's.
    /// </summary>
    public static readonly Voice Moe = new(
        [
            "Open this cage before I lose my temper. You won't like me when I lose my temper.",
            "I've been in tighter spots than this. Not many, but some.",
            "When the Prince hears where I am, he'll tear these bars out with his teeth.",
            "You think a cage scares me? I share a bunk with those two knuckleheads.",
            "Go ahead and stare. Moe don't break for nobody.",
            "I want my knife back, and I want it sharpened.",
        ],
        [
            "Alright, alright. A man's gotta eat, and the Prince never fed us this good.",
            "Fine. But I give the orders to those two, not you.",
            "You drive a hard bargain. I like that. I'm in.",
            "The tower never paid us a single cat. You've got yourself a Moe.",
            "I'll join. Just keep Curly away from the food.",
            "You beat me fair. I follow whoever beats me fair.",
        ],
        [
            "Why I oughta... No. Moe don't switch sides for a bowl of gruel.",
            "I serve the Prince. Ask me again and I'll give you a terrific headache.",
            "Forget it. I'd rather rot in here than take orders from you.",
            "No deal, lumpy.",
            "You think I'm that easy? I've heard better lies in the Hub.",
            "Not today. Maybe not ever. Leave me be.",
        ],
        [
            "I used to give the orders. Now look at me, hauling rocks like a bonedog.",
            "I'm keeping count of every lash. Every single one.",
            "Work, work, work. Even the Dust King gave us a nap.",
            "If Larry was here, I'd make him carry this.",
            "These shackles chafe. Somebody's gonna pay for these shackles.",
            "Alright, I'm working! Quit looking at me like that.",
        ],
        [
            "Eyes front, everybody. Moe's in charge of the looking.",
            "I spent years serving a prince. This lot ain't so bad.",
            "Anybody got a knife I can borrow? I left mine in somebody.",
            "If we see any Dust Bandits, leave the talking to me. And the hitting.",
            "I could use a drink. Rum, not that swamp water.",
            "Keep walking, keep quiet, and nobody gets slapped.",
        ],
        [
            "They got {1} in a cage. Well, at least he's quiet for once.",
            "Hang in there, {1}! I'll think of something. Eventually.",
            "That's my numbskull in there! Only I get to lock him up.",
            "{1} caged. Just like old times, except he's on the wrong side of the bars.",
            "Don't cry, {1}. It makes you look even dumber.",
            "I told {1} not to pick a fight. He never listens.",
        ],
        [
            "{1}... You stupid, stupid knucklehead. Who am I gonna hit now?",
            "They killed {1}. Somebody's gonna get a terrific headache for this.",
            "I always said you'd get yourself killed, {1}. I hate being right.",
            "Rest easy, {1}. I'll slap a few of them for you.",
            "No more {1}. The tower's gonna be awful quiet.",
            "I want the one who did this to {1}. I want him in front of me.",
        ],
        [
            "{1} signed on? Good. Now I can keep an eye on him.",
            "Welcome aboard, {1}. Stand behind me and don't touch nothing.",
            "Figures {1} would follow me. He can't find his own feet without me.",
            "{1}'s with us now. Okran help the rest of you.",
            "Well, look who came crawling. Alright, {1}, fall in.",
            "I knew you'd come around, {1}. Nobody else puts up with you.",
        ],
        [
            "Spread out! Spread out, I said!",
            "Why I oughta... Hold still so I can hit you!",
            "Here's your headache, pal!",
            "I want that one! Nobody touch that one!",
            "Come on, come on! Moe's waiting!",
            "Take that! And that! And a little of that!",
        ],
        [
            "Hey, I know you! You still owe me twenty cats!",
            "Tell the Prince Moe says hello!",
            "I've been waiting years to do this to you!",
            "Dust Bandits! Finally, somebody I know how to hit!",
            "You call that a raid? I taught you better than that!",
            "Go crying back to the tower! Go on!",
        ]);

    /// <summary>
    /// Larry's.
    /// </summary>
    public static readonly Voice Larry = new(
        [
            "My feet hurt, my head hurts, and now I'm in a cage. What a week.",
            "I should've stayed home. I could've been a musician, you know.",
            "Could I get a blanket? These bars get awful cold at night.",
            "Moe's gonna blame me for this. He always blames me.",
            "Hello? Anybody? I'd like to complain about the food.",
            "I didn't even want to come. They made me.",
        ],
        [
            "Really? Well, I guess anything beats getting slapped every day.",
            "Sure, I'll join. Do you hit people? Please say you don't hit people.",
            "Okay! Okay, I'm in. Can I have a new pair of boots?",
            "I'll come. Moe never asked me what I wanted anyway.",
            "That's the nicest thing anybody's said to me in years.",
            "Count me in. Just don't put me on watch at night. I get scared.",
        ],
        [
            "I'd like to, I really would, but Moe would kill me.",
            "No thanks. The last time I changed jobs I lost half my hair.",
            "Ask me again when my feet stop hurting.",
            "I can't. The Prince has my name written down somewhere.",
            "No. I know how this goes, and it always ends with me getting hit.",
            "Sorry, pal. I'm loyal. Mostly. Today anyway.",
        ],
        [
            "I carried this yesterday. Why am I carrying it again?",
            "My back's giving out. I can hear it giving out.",
            "Even the tower didn't work me this hard, and that place was terrible.",
            "I'm working, I'm working! Look, I'm working!",
            "If Moe could see me now, he'd laugh. Then he'd hit me.",
            "Can a fella get some water around here? Just a little?",
        ],
        [
            "This is nice. Nobody's poked me in the eyes all day.",
            "Are we walking again? We're always walking.",
            "I'm starting to like you people. Don't tell Moe.",
            "You know, I used to play the fiddle before all this.",
            "Anybody else hear that? No? Just me? Great.",
            "I'll watch your back. From a little ways behind, if that's alright.",
        ],
        [
            "Oh no, they got {1}! Who's gonna keep me company now?",
            "Don't worry, {1}! Well, worry a little. I would.",
            "Look at {1} in there. That used to be me.",
            "They put {1} in a cage? Good. Now he knows how it feels.",
            "Hey, {1}! Is the food any better in that one?",
            "I'd help you out, {1}, but I don't know how locks work.",
        ],
        [
            "{1}? Oh no. No, no, no. This is bad.",
            "Poor {1}. He never hurt anybody. Well, he hurt a lot of people, but still.",
            "I can't believe {1}'s gone. Who's gonna take the slaps now? Me, that's who.",
            "We should bury {1} somewhere nice. Somewhere with shade.",
            "I never even said goodbye to {1}. He owed me cats, too.",
            "This is a terrible day. The worst. I want to go home.",
        ],
        [
            "{1}'s joining? Oh good, I was getting lonely.",
            "Hey, {1}! They feed you here and everything!",
            "Welcome, {1}. Don't worry, nobody here pokes you in the eyes.",
            "{1} too? Well, there goes the peace and quiet.",
            "Look at that, {1} came around. I knew he would.",
            "I'm glad you're here, {1}. I really am. Don't tell anybody.",
        ],
        [
            "Ow! Hey! That hurt!",
            "Why me? It's always me!",
            "Somebody help! Anybody! Moe!",
            "I'm fighting! Look, I'm fighting!",
            "Take that, you big ape!",
            "Watch the hair! Watch the hair!",
        ],
        [
            "Remember me? You stole my boots!",
            "This is for every bowl of gruel you made me eat!",
            "Hey, it's the night watch! I hated the night watch!",
            "I'm a free man now, and free men hit back!",
            "You guys never let me sit by the fire!",
            "Look, Moe! I'm hitting them for a change!",
        ]);

    /// <summary>
    /// Curly's.
    /// </summary>
    public static readonly Voice Curly = new(
        [
            "Nyuk nyuk nyuk! It's like a little house with no walls!",
            "I'm hungry. Is there food? I'd eat a beak thing. Raw.",
            "Soitenly I'm comfortable! I'm just stuck.",
            "Moe? Larry? Anybody wanna play a game? I spy something iron.",
            "I counted the bars. Then I lost count. Then I counted again.",
            "I don't like it in here. It smells like Larry's feet.",
        ],
        [
            "Nyuk nyuk nyuk! I got a new job!",
            "Do you got food? If you got food, I'm in!",
            "Soitenly! When do we eat?",
            "Oh boy, oh boy! Can I bring my rock?",
            "Sure! Moe always said I'd follow anybody with a sandwich.",
            "I like you. You've got a nice face. Kinda.",
        ],
        [
            "Moe said don't talk to strangers. You're awful strange.",
            "Nope! Not without Moe and Larry. We're a set!",
            "I gotta think about it. Thinking hurts, so it might take a while.",
            "Nyuk nyuk nyuk! No.",
            "Do you got food? No? Then no.",
            "I'm loyal! Loyal like a bonedog! A hungry bonedog.",
        ],
        [
            "I'm a busy little bee! Bzzz!",
            "This rock is heavy. I'm gonna name him Moe.",
            "Nyuk nyuk nyuk! Work is fun when you sing! La la la!",
            "Is it lunch yet? It feels like lunch.",
            "I dropped it. I picked it up. I dropped it again.",
            "My arms are tired, but my belly's more tired.",
        ],
        [
            "Nyuk nyuk nyuk! Where are we going? Is there food there?",
            "I found a bug! I'm gonna keep him. His name is Larry.",
            "I like this gang. Nobody hits me on the head. Yet.",
            "Woo woo woo woo! Just warming up my voice.",
            "I'm not lost. I'm just walking where nobody's been.",
            "Are we there yet? How about now?",
        ],
        [
            "Hey, {1}'s in a box! Can I go in the box too?",
            "Don't worry, {1}! I'll bring you a bone. I'll only bite it a little.",
            "Nyuk nyuk nyuk! {1} looks funny behind bars!",
            "{1}! Knock twice if you're sad!",
            "They took {1}. I'm gonna miss him. Who's gonna slap me now?",
            "I'll break you out, {1}! Soon as I figure out which end of a key goes in.",
        ],
        [
            "{1}? Wake up, {1}. Please wake up.",
            "I don't wanna play anymore. I want {1} back.",
            "{1} was my best friend. Well, one of my two best friends.",
            "Who did this to {1}? I'm gonna bonk them good!",
            "I'm gonna keep {1}'s hat. He'd want me to have it.",
            "I'm sad. I'm too sad to eat. Well, maybe a little.",
        ],
        [
            "{1}'s here! Nyuk nyuk nyuk! The gang's back together!",
            "Hiya, {1}! They got food here! Real food!",
            "Oh boy! {1} can carry my stuff now!",
            "{1}! I saved you a spot. It's right next to me.",
            "Welcome, {1}! Don't worry, I'll show you where the soup is.",
            "Soitenly glad to see you, {1}!",
        ],
        [
            "Nyuk nyuk nyuk! Take that!",
            "Woo woo woo woo!",
            "Bonk! Bonk! Bonk!",
            "Here comes a terrific headache!",
            "Ow! Hey, that's my head! I need that!",
            "Soitenly! Soitenly! Soitenly!",
        ],
        [
            "Hiya, fellas! Remember me? Bonk!",
            "Nyuk nyuk nyuk! I always wanted to do that!",
            "You never shared your dried meat! Take that!",
            "It's the boys from the tower! Hi, boys! Bonk!",
            "I'm on the other team now! Woo woo woo!",
            "That's for making me sleep by the latrine!",
        ]);

    /// <summary>
    /// What Dust Bandit prisoners say now and then in the cages of a holder who beat the three.
    /// </summary>
    public static readonly string[] Chatter =
    [
        "I can't believe you beat up Moe. Nobody beats up Moe.",
        "You beat Larry, Curly and Moe all at once? The tower's gonna talk about this for years.",
        "They say Curly cried like a baby when you got him. I'd pay to see that.",
        "I always said those three couldn't fight their way out of a sack.",
        "Larry, Curly and Moe, beaten by the likes of you. What's the Border Zone coming to?",
        "You beat the Prince's own servants. He won't forget that, and neither will I.",
        "I never liked Moe. He slapped me once for breathing too loud.",
        "If you could beat those three, maybe I'm better off in here.",
    ];
}
