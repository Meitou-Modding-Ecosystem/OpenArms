using GutenStructure.Localisation;

namespace OpenArms.Warden;

/// <summary>
/// A named raid leader (docs/open-arms.md "Raid leaders"): a unique character of a faction's own, made in the late data pass from one of its
/// records, who leads the last warden reckoning with that faction at the head of his own band, and comes once to a save that finished the faction
/// before he existed (<see cref="WardenSystem"/>).
/// </summary>
/// <param name="Key">A short name for logs and tests.</param>
/// <param name="Faction">The FACTION whose raids he leads.</param>
/// <param name="Block">The first number of his block of record ids: his character, then his band, his package, his raid and his announcement, and
/// his lines from <see cref="LineStart"/> on.</param>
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
    /// The record id <paramref name="offset"/> into his block.
    /// </summary>
    public string Id(int offset) => $"{Block + offset}-{PrisonerDialogue.FileName}";

    /// <summary>
    /// Every text he says.
    /// </summary>
    public IEnumerable<string> Lines() =>
        [.. Announce.SelectMany(l => l), .. Crowd, .. Retexts.Values.SelectMany(d => d.Values).SelectMany(t => t)];
}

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
        DustKingPackage = "45185-Dialogue.mod", DustBanditSquad = "1302-gamedata.base";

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
    /// Every leader, in block order.
    /// </summary>
    public static readonly RaidLeader[] All = [DustPrince];

    /// <summary>
    /// The leader of the faction with record id <paramref name="faction"/>, or null.
    /// </summary>
    public static RaidLeader? Of(string? faction) => faction is null ? null : All.FirstOrDefault(l => l.Faction == faction);

    /// <summary>
    /// Every text the leaders say.
    /// </summary>
    public static IEnumerable<string> Lines() => All.SelectMany(l => l.Lines());
}
