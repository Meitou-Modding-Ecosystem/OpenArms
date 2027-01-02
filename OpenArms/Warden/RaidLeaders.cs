using GutenStructure.Localisation;

namespace OpenArms.Warden;

/// <summary>
/// A named raid leader (docs/open-arms.md "Raid leaders"): a unique character of a faction's own, made in the late data pass from one of its
/// records, who leads one warden reckoning with that faction (<see cref="Tier"/>) at the head of his own band, with his named fellows. The leader of
/// the last reckoning also comes once to a save that finished the faction before he existed (<see cref="WardenSystem"/>).
/// </summary>
/// <param name="Key">A short name for logs and tests.</param>
/// <param name="Faction">The FACTION whose raids he leads.</param>
/// <param name="Block">The first number of his block of record ids: his character, then his band, his package, his raid and his announcement, his
/// fellows from 5 and his lines from <see cref="LineStart"/> on.</param>
/// <param name="Name">His name.</param>
/// <param name="BandName">His band's name.</param>
/// <param name="From">The CHARACTER he is copied from: his training, gear and bounty.</param>
/// <param name="FromBand">The SQUAD_TEMPLATE his band is copied from, with him as its leader.</param>
/// <param name="FromPackage">The DIALOGUE_PACKAGE of <paramref name="From"/> that <see cref="Retexts"/> replaces with his own.</param>
/// <param name="Forces">The raid's <c>num forces</c>: the fighters it gathers, his band first.</param>
/// <param name="Squads">The SQUAD_TEMPLATEs the raid fills up with after his band.</param>
/// <param name="Coming">What the holder hears when he sets out; {1} is the faction.</param>
/// <param name="Announce">His speech on arrival, line after line; a line of <see cref="Crowd"/> answers after the first.</param>
/// <param name="Crowd">What his band shouts back.</param>
/// <param name="Retexts">The dialogues of <paramref name="FromPackage"/> he says in his own words: by dialogue, each of its lines by id and the texts it
/// says instead. A dialogue whose lines are not all here is dropped, as is one in <see cref="Drops"/>.</param>
/// <param name="Drops">The dialogues of <paramref name="FromPackage"/> that don't fit him.</param>
public sealed record RaidLeader(
    string Key,
    string Faction,
    int Block,
    string Name,
    string BandName,
    string From,
    string FromBand,
    string FromPackage,
    int Forces,
    string[] Squads,
    string Coming,
    string[][] Announce,
    string[] Crowd,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string[]>> Retexts,
    string[] Drops)
{
    /// <summary>
    /// The first id of his lines in <see cref="Block"/>.
    /// </summary>
    public const int LineStart = 10;

    /// <summary>
    /// The first id of his fellows in <see cref="Block"/>; there is room for them up to <see cref="ScaledBandAt"/>.
    /// </summary>
    public const int FellowStart = 5;

    /// <summary>
    /// The id in <see cref="Block"/> of his scaled band (<see cref="ScaledBand"/>), after the room for his fellows.
    /// </summary>
    public const int ScaledBandAt = 9;

    /// <summary>
    /// The warden tier whose reckoning he leads: the faction's raid on a standing at this tier is his. The last (the default) also sends him once to
    /// a save that finished the faction before he existed.
    /// </summary>
    public int Tier { get; init; } = WardenRules.TopTier - 1;

    /// <summary>
    /// Whether he and his fellows are unique characters, made once and never again: a named leader is, a generic one is made for every
    /// reckoning.
    /// </summary>
    public bool Unique { get; init; } = true;

    /// <summary>
    /// The named men of his band beside him, copies of <see cref="From"/> under their own names, one each in his band.
    /// </summary>
    public Fellow[] Fellows { get; init; } = [];

    /// <summary>
    /// The <c>combat stats</c> he and his fellows have in place of <see cref="From"/>'s; null keeps them.
    /// </summary>
    public int? Combat { get; init; }

    /// <summary>
    /// The rest of his band, in place of <see cref="FromBand"/>'s members; null keeps them.
    /// </summary>
    public BandMember[]? Recruits { get; init; }

    /// <summary>
    /// How his raid comes on stage (<see cref="RaidStage"/>): a runner crying it at the gate, then his band's talk out of the turrets' reach; null
    /// sends the raid straight in.
    /// </summary>
    public Arrival? Arrival { get; init; }

    /// <summary>
    /// The TOWN his band comes from and goes back to: its staged arrival (<see cref="Arrival"/>) is homed there and comes from its side.
    /// </summary>
    public string? Home { get; init; }

    /// <summary>
    /// What each of his men says in his own words once the raid is over (<see cref="LeaderVoices"/>): his own first, then his fellows'; none for a
    /// leader with no lines of his own yet.
    /// </summary>
    public Voice[] Voices { get; init; } = [];

    /// <summary>
    /// What the holder hears when those of his men who got away come back for one of its characters (<see cref="ReturnHunts"/>); {1} is that
    /// character. Null: they never come back.
    /// </summary>
    public string? Returning { get; init; }

    /// <summary>
    /// What his faction's prisoners say now and then in the cages of a holder who beat his raid; {1} is nothing.
    /// </summary>
    public string[] Chatter { get; init; } = [];

    /// <summary>
    /// The name of man <paramref name="index"/> of his band: 0 himself, then his fellows.
    /// </summary>
    public string NameOf(int index) => index == 0 ? Name : Fellows[index - 1].Name;

    /// <summary>
    /// The record id of man <paramref name="index"/> of his band: 0 himself, then his fellows.
    /// </summary>
    public string ManId(int index) => index == 0 ? Character : FellowId(index - 1);

    /// <summary>
    /// The record id of fellow <paramref name="index"/>.
    /// </summary>
    public string FellowId(int index) => Id(FellowStart + index);

    /// <summary>
    /// Whether he leads the last reckoning.
    /// </summary>
    public bool Last => Tier == WardenRules.TopTier - 1;

    /// <summary>
    /// The ids of his block (docs/open-arms.md "Raid leaders"); saves hold the character, band and raid, so these never change.
    /// </summary>
    public string Character => Id(0);

    /// <inheritdoc cref="Character"/>
    public string Band => Id(1);

    /// <inheritdoc cref="Character"/>
    public string Package => Id(2);

    /// <inheritdoc cref="Character"/>
    public string Raid => Id(3);

    /// <inheritdoc cref="Character"/>
    public string Announcement => Id(4);

    /// <summary>
    /// His band made to grow (<see cref="ReckoningSize"/>): as <see cref="Band"/>, with as many recruits as anyone could need, always spawned with
    /// a member cap; made only for a leader with <see cref="Recruits"/>, and in no raid's squads, so nothing spawns it uncapped.
    /// </summary>
    public string ScaledBand => Id(ScaledBandAt);

    /// <summary>
    /// The record id <paramref name="offset"/> into his block.
    /// </summary>
    public string Id(int offset) => $"{Block + offset}-{PrisonerDialogue.FileName}";

    /// <summary>
    /// Every text he says.
    /// </summary>
    public IEnumerable<string> Lines() =>
    [
        Name, BandName, Coming, .. Fellows.Select(f => f.Name), .. Announce.SelectMany(l => l), .. Crowd,
        .. Retexts.Values.SelectMany(d => d.Values).SelectMany(t => t), .. Arrival?.Lines() ?? [],
        .. Voices.SelectMany(v => v.Lines()), .. Chatter, .. (Returning is null ? [] : (string[])[Returning]),
    ];
}

/// <summary>
/// A named man of a raid leader's band (<see cref="RaidLeader.Fellows"/>).
/// </summary>
/// <param name="Key">A short name for logs and tests.</param>
/// <param name="Name">His name.</param>
public sealed record Fellow(string Key, string Name);

/// <summary>
/// One named man's own words (<see cref="RaidLeader.Voices"/>), six or so a state. {1} in a reaction is the man reacted to.
/// </summary>
/// <param name="Caged">Held in a cage or on a pole: now and then, and to open a talk.</param>
/// <param name="Accept">Taking a place that was offered.</param>
/// <param name="Refuse">Turning one down.</param>
/// <param name="Slave">Working as a slave of the player's.</param>
/// <param name="Squad">In a player's squad, now and then.</param>
/// <param name="OtherCaged">On hearing that another man of his band is caged.</param>
/// <param name="OtherDead">On hearing that one is dead.</param>
/// <param name="OtherJoined">On hearing that one joined a player's squad.</param>
/// <param name="Combat">Fighting in a player's squad.</param>
/// <param name="Brethren">Fighting his own old faction in a player's squad.</param>
public sealed record Voice(
    string[] Caged,
    string[] Accept,
    string[] Refuse,
    string[] Slave,
    string[] Squad,
    string[] OtherCaged,
    string[] OtherDead,
    string[] OtherJoined,
    string[] Combat,
    string[] Brethren)
{
    /// <summary>
    /// Every text he says.
    /// </summary>
    public IEnumerable<string> Lines() =>
        [.. Caged, .. Accept, .. Refuse, .. Slave, .. Squad, .. OtherCaged, .. OtherDead, .. OtherJoined, .. Combat, .. Brethren];
}

/// <summary>
/// One named man of a raid leader's band with lines of his own (<see cref="RaidLeaders.Men"/>).
/// </summary>
/// <param name="Leader">His leader.</param>
/// <param name="Index">His place in the band: 0 the leader, then the fellows.</param>
/// <param name="Voice">His words.</param>
public sealed record RaidMan(RaidLeader Leader, int Index, Voice Voice)
{
    /// <summary>
    /// His CHARACTER record id.
    /// </summary>
    public string Id => Leader.ManId(Index);

    /// <summary>
    /// His name.
    /// </summary>
    public string Name => Leader.NameOf(Index);
}

/// <summary>
/// One kind of a band's unnamed members: <paramref name="Character"/>, between <paramref name="Min"/> and <paramref name="Max"/> of them.
/// </summary>
public sealed record BandMember(string Character, int Min, int Max);

/// <summary>
/// How a leader's raid comes on stage (<see cref="RaidStage"/>).
/// </summary>
/// <param name="Herald">What the runner cries at the gate, line after line.</param>
/// <param name="Talk">What the band says out of the turrets' reach before it attacks, turn after turn.</param>
public sealed record Arrival(string[] Herald, StageTurn[] Talk)
{
    /// <summary>
    /// Every text said.
    /// </summary>
    public IEnumerable<string> Lines() => [.. Herald, .. Talk.Select(t => t.Text)];
}

/// <summary>
/// One turn of a band's talk: <paramref name="Speaker"/> (0 the leader, then his fellows from 1) says <paramref name="Text"/>.
/// </summary>
public sealed record StageTurn(int Speaker, string Text);

/// <summary>
/// The named raid leaders (docs/open-arms.md "Raid leaders"). Each has a block of 100 record ids from <see cref="FirstBlock"/>.
/// </summary>
public static class RaidLeaders
{
    /// <summary>
    /// The first leader's block of record ids.
    /// </summary>
    public const int FirstBlock = 6000;

    /// <summary>
    /// The Dust Bandits, the Dust King, his raiding party, his package, the Dust Bandit squad and the game's standard assault.
    /// </summary>
    public const string DustBandits = "200-gamedata.base", DustKing = "2849-gamedata.base", DustKingRaiders = "2486-gamedata.base",
        DustKingPackage = "45185-Dialogue.mod", DustBanditSquad = "1302-gamedata.base", DustKingTower = "44853-rebirth.mod";

    /// <summary>
    /// The plain Dust Bandit and his package: the recruits of the first reckoning, and what Moe, Larry and Curly are made from.
    /// </summary>
    public const string DustBandit = "510-gamedata.base", DustBanditPackage = "3185-gamedata.base";

    /// <summary>
    /// The FACTION_CAMPAIGN every leader's raid inherits its AI from: the game's <c>BASE- standard assault AI</c>.
    /// </summary>
    public const string StandardAssault = "18932-gamedata.base";

    /// <summary>
    /// The Dust Prince: the Dust King's son, raised on his father's name and out to make his own.
    /// </summary>
    public static readonly RaidLeader DustPrince = new(
        "dust-prince",
        DustBandits,
        FirstBlock,
        ModText.Mark("Dust Prince"),
        ModText.Mark("The Dust Prince's Band"),
        DustKing,
        DustKingRaiders,
        DustKingPackage,
        30,
        [DustBanditSquad],
        ModText.Mark("The Dust Prince, son of the Dust King, has heard how many {1} you hold. He is coming to take them back himself."),
        [
            ["Oi! You in there! You've got my father's people in your cages!"],
            ["I'm the Dust Prince, son of the Dust King, and I've come to take them home.", "Know my name? You will. I'm the Dust Prince!"],
            ["Open up, or I'll cut my way in!", "Every bandit you sold, I'll take out of your hide!"],
        ],
        ["The Prince! The Prince!", "For the Dust King!", "Bleed 'em!"],
        new Dictionary<string, IReadOnlyDictionary<string, string[]>>
        {
            // Interrupted.
            ["45194-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45195-Dialogue.mod"] = ["You lay a hand on the Dust Prince?", "My father will hear about this!"],
                ["45196-Dialogue.mod"] = ["I'll /SLITYOURTHROAT/!", "/THREAT/!", "I'll stab you like he taught me!"],
            },
            // Interrupted by someone else.
            ["45198-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45199-Dialogue.mod"] = ["Nobody touches the Dust Prince!"],
                ["45200-Dialogue.mod"] = ["You're dead meat!", "I'll /SLITYOURTHROAT/!", "I'll gut you in front of my men!"],
            },
            // Loots a sword.
            ["45205-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45206-Dialogue.mod"] = ["Nice blade. It's mine now.", "Father always said take the sword first!"],
            },
            // Loots everything.
            ["45207-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45208-Dialogue.mod"] = ["/QUICKLAUGH/! The Prince gets first pick!", "/QUICKLAUGH/!"],
            },
            // Joins a fight.
            ["45209-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45210-Dialogue.mod"] = ["Watch me, lads! Watch how a prince fights!"],
                ["45211-Dialogue.mod"] = ["Come 'ere!", "My turn!", "Out of my way, this one's mine!", "For the Dust King!", "I'll show you whose son I am!"],
            },
            // Beats a squad.
            ["45219-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45220-Dialogue.mod"] =
                [
                    "/QUICKLAUGH/! Tell my father the Prince did this!", "The whole Border Zone will know my name now!",
                    "Nobody beats the Dust King's blood!",
                ],
            },
            // Let out of a cage by his captor.
            ["45288-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45289-Dialogue.mod"] = ["This is war! You hear me? WAR!"],
                ["45290-Dialogue.mod"] = ["I'll come back for you! And I'm bringing my father's army!"],
                ["45291-Dialogue.mod"] = ["I'll come back for you, the lot of ya! Every last one!"],
                ["45300-Dialogue.mod"] = ["BIG MISTAKE!"],
                ["45302-Dialogue.mod"] = ["You're dead! I'm gonna /SLITYOURTHROAT/!"],
                ["45303-Dialogue.mod"] = ["You caged the Dust Prince! I'm gonna make you suffer for that!"],
            },
            // Freed from a cage.
            ["45306-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["58062-Dialogue.mod"] = ["I'm free! Wait till my father hears!"],
            },
            // Meets an old enemy.
            ["45238-Dialogue.mod"] = new Dictionary<string, string[]>
            {
                ["45239-Dialogue.mod"] = ["You again!? My father told me all about you!"],
                ["45244-Dialogue.mod"] = ["I'll wipe those smirks off your faces!", "I'll cut the lot of you into jerky!", "You're dead meat! The lot of you!"],
                ["45247-Dialogue.mod"] = ["You should never have caged my father's bandits!", "Nobody cages the Dust Bandits!"],
                ["45245-Dialogue.mod"] = ["I'll wipe that smirk off your face!", "I'll cut you into jerky!", "You're dead meat! I'll /SLITYOURTHROAT/!"],
                ["45262-Dialogue.mod"] = ["This is Dust Bandit land, meatbag!"],
                ["45268-Dialogue.mod"] = ["You won't beat me this time, meatbag!"],
                ["45273-Dialogue.mod"] = ["Still alive, eh? I'll finish what my father started!"],
                ["45278-Dialogue.mod"] = ["This time I'll do it myself! Come 'ere!"],
            },
        },
        [
            // His father's tower lines: he has no tower of his own.
            "45497-Dialogue.mod", "45222-Dialogue.mod",
        ]);

    /// <summary>
    /// Moe, with Larry and Curly: the Dust Prince's servants, who lead the first Dust Bandit reckoning with six new recruits, sent to bring back the
    /// tower's lost men. Each is as strong as three plain Dust Bandits.
    /// </summary>
    public static readonly RaidLeader DustKingsServants = new(
        "moe",
        DustBandits,
        FirstBlock + 100,
        ModText.Mark("Moe"),
        ModText.Mark("The Dust Prince's Servants"),
        DustBandit,
        DustKingRaiders,
        DustBanditPackage,
        8,
        [],
        ModText.Mark("Word of how many {1} you hold has reached Dust King Tower. The Dust Prince has sent his servants."),
        [],
        [],
        new Dictionary<string, IReadOnlyDictionary<string, string[]>>(),
        [])
    {
        Tier = 0,
        Fellows = [new("larry", ModText.Mark("Larry")), new("curly", ModText.Mark("Curly"))],
        Combat = 38,
        Recruits = [new(DustBandit, 6, 10)],
        Home = DustKingTower,
        Voices = [ServantLines.Moe, ServantLines.Larry, ServantLines.Curly],
        Chatter = ServantLines.Chatter,
        Returning = ModText.Mark("The Dust Prince's servants are back from Dust King Tower, and they're looking for {1}."),
        Arrival = new(
            [
                ModText.Mark("Hear me in there! The servants of the Dust Prince are right behind me!"),
                ModText.Mark("They want what's in your cages. I was told to cry it at your gate so you'd know who came for you."),
                ModText.Mark("Pay attention and watch the road! I'm not staying to see what they do!"),
            ],
            [
                new(0, ModText.Mark("Alright, this is the place. Big walls, lots of cages. Just like the Prince said.")),
                new(1, ModText.Mark("The Prince said left at the big rock, Moe. We went right at the big rock.")),
                new(2, ModText.Mark("I went left! I always go left! Nyuk nyuk nyuk!")),
                new(0, ModText.Mark("You went in a circle, you knucklehead. I watched you do it twice.")),
                new(1, ModText.Mark("That slave knew the way. We should've followed him.")),
                new(2, ModText.Mark("He gave me a map! I think I ate it.")),
                new(0, ModText.Mark("Why I oughta...")),
                new(1, ModText.Mark("Ow! What'd you hit me for? He ate it!")),
                new(0, ModText.Mark("You were standing closer.")),
                new(2, ModText.Mark("Hey Moe, what if our boys ain't even in there?")),
                new(1, ModText.Mark("Then I walked all this way for nothing. My feet are killing me.")),
                new(0, ModText.Mark("Recruits or no recruits, somebody in there has food, coin and a good pair of legs. We take it all back to the tower, and whoever can't run, we take them too.")),
                new(1, ModText.Mark("And if they fight back?")),
                new(0, ModText.Mark("Then we give 'em a terrific headache. Spread out!")),
                new(2, ModText.Mark("Nyuk nyuk nyuk! Headaches for everybody!")),
            ]),
    };

    /// <summary>
    /// Every leader, in block order.
    /// </summary>
    public static readonly RaidLeader[] All = [DustPrince, DustKingsServants];

    /// <summary>
    /// Every named man with lines of his own, in block order: the condition's numbers (<see cref="PrisonerChecks.RaidManIs"/>) count from 1 here.
    /// </summary>
    public static readonly RaidMan[] Men = [.. All.SelectMany(l => l.Voices.Select((v, i) => new RaidMan(l, i, v)))];

    /// <summary>
    /// The number of the named man with record id <paramref name="record"/> (1 the first of <see cref="Men"/>), or 0 for anyone else.
    /// </summary>
    public static int ManNumber(string? record) => record is null ? 0 : Array.FindIndex(Men, m => m.Id == record) + 1;

    /// <summary>
    /// The leader of the last reckoning of the faction with record id <paramref name="faction"/>, or null.
    /// </summary>
    public static RaidLeader? Of(string? faction) => faction is null ? null : Every.FirstOrDefault(l => l.Faction == faction && l.Last);

    /// <summary>
    /// Every leader: the named ones, then the generic ones of the running load order (<see cref="GenericLeaders.Made"/>).
    /// </summary>
    public static IEnumerable<RaidLeader> Every => [.. All, .. GenericLeaders.Made];

    /// <summary>
    /// The leader with key <paramref name="key"/>, or null.
    /// </summary>
    public static RaidLeader? ByKey(string? key) => Every.FirstOrDefault(l => l.Key == key);

    /// <summary>
    /// The leader of the reckoning at <paramref name="tier"/> of the faction with record id <paramref name="faction"/>, or null.
    /// </summary>
    public static RaidLeader? Of(string? faction, int tier) =>
        faction is null ? null : Every.FirstOrDefault(l => l.Faction == faction && l.Tier == tier);

    /// <summary>
    /// Every text the leaders say.
    /// </summary>
    public static IEnumerable<string> Lines() => [.. All.SelectMany(l => l.Lines()), .. GenericLeaders.Lines()];
}
