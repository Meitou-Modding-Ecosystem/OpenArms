using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Warden;

/// <summary>
/// The first reckoning of every faction without a named leader for it (docs/open-arms.md "Generic reckonings"): a war captain and two fellows,
/// made from the faction's own first town assault, with six to ten of its fighters. Made in the data phase from whatever factions the load
/// order has; each faction's records sit in a block of 100 found from its record id, so they keep their ids whatever else is loaded.
/// </summary>
public static class GenericLeaders
{
    #region Blocks

    /// <summary>
    /// The first block of the generic leaders, past every named leader's and every other record of the file.
    /// </summary>
    public const int FirstBlock = 1_000_000;

    /// <summary>
    /// How many blocks of 100 there are to pick from.
    /// </summary>
    public const int Slots = 90_000;

    /// <summary>
    /// The block of the faction with record id <paramref name="faction"/>: its FNV-1a hash picks one of <see cref="Slots"/>.
    /// </summary>
    public static int BlockOf(string faction)
    {
        uint hash = 2166136261;
        foreach (char ch in faction) hash = (hash ^ ch) * 16777619;
        return FirstBlock + (int)(hash % Slots) * 100;
    }

    #endregion

    #region Made

    /// <summary>
    /// The generic leaders of the running load order, made in the data phase; empty before it.
    /// </summary>
    public static IReadOnlyList<RaidLeader> Made { get; private set; } = [];

    /// <summary>
    /// Finds and keeps the generic leaders of <paramref name="db"/>: one for each faction with a town assault, no named leader at the first
    /// tier and a squad to copy. Of two factions whose blocks meet, the first by record id keeps it.
    /// </summary>
    public static IReadOnlyList<RaidLeader> Find(GameDatabase db)
    {
        var taken = new HashSet<int>();
        var made = new List<RaidLeader>();
        foreach (var faction in db.OfType(FcsRecordType.Faction).OrderBy(f => f.StringId, StringComparer.Ordinal))
        {
            if (RaidLeaders.All.Any(l => l.Faction == faction.StringId && l.Tier == 0) || faction.StringId == Heralds.Faction) continue;
            if (Base(db, faction) is not { } from || !taken.Add(BlockOf(faction.StringId))) continue;

            made.Add(For(faction.StringId, from.Leader, from.Band, from.Fighter));
        }

        return Made = made;
    }

    /// <summary>
    /// The squad a faction's generic leader is made from: the first squad of its first town assault, its leader and its first fighter (the
    /// leader again where it has none); null when the faction has no such assault or squad.
    /// </summary>
    static (string Leader, string Band, string Fighter)? Base(GameDatabase db, GameRecord faction)
    {
        foreach (var link in faction.GetReferences("campaigns"))
        {
            if (db.Find(link.TargetStringId) is not { Type: FcsRecordType.FactionCampaign } campaign || Key(db, campaign) != 0) continue;

            foreach (var squad in Squads(db, campaign))
            {
                if (db.Find(squad) is not { Type: FcsRecordType.SquadTemplate } band) continue;

                string? leader = Character(db, band, "leader");
                string? fighter = Character(db, band, "squad") ?? leader;
                if (leader is not null && fighter is not null) return (leader, band.StringId, fighter);
            }
            return null;
        }
        return null;
    }

    /// <summary>
    /// A campaign's key, its own or the first ancestor's that sets one; -1 with none.
    /// </summary>
    static int Key(GameDatabase db, GameRecord campaign, int depth = 0)
    {
        if (campaign.Ints.TryGetValue("key", out int key)) return key;
        if (depth > 8) return -1;

        foreach (var parent in campaign.GetReferences("inherits from"))
            if (db.Find(parent.TargetStringId) is { Type: FcsRecordType.FactionCampaign } p && Key(db, p, depth + 1) is >= 0 and var k) return k;

        return -1;
    }

    /// <summary>
    /// A campaign's squads to use, its ancestors' first.
    /// </summary>
    static IEnumerable<string> Squads(GameDatabase db, GameRecord campaign, int depth = 0)
    {
        if (depth <= 8)
        {
            foreach (var parent in campaign.GetReferences("inherits from"))
                if (db.Find(parent.TargetStringId) is { Type: FcsRecordType.FactionCampaign } p)
                    foreach (string s in Squads(db, p, depth + 1)) yield return s;
        }

        foreach (var squad in campaign.GetReferences("squads to use")) yield return squad.TargetStringId;
    }

    /// <summary>
    /// The first character of a squad's <paramref name="list"/>, or null.
    /// </summary>
    static string? Character(GameDatabase db, GameRecord squad, string list) =>
        squad.GetReferences(list).Select(r => r.TargetStringId).FirstOrDefault(id => db.Find(id) is { Type: FcsRecordType.Character });

    #endregion

    #region Leader

    /// <summary>
    /// The generic leader of the faction with record id <paramref name="faction"/>, made from <paramref name="from"/> and its squad
    /// <paramref name="band"/>, with six to ten of <paramref name="fighter"/>.
    /// </summary>
    public static RaidLeader For(string faction, string from, string band, string fighter)
    {
        int block = BlockOf(faction);
        return new RaidLeader("war" + block, faction, block, CaptainName, BandName, from, band, "", 8, [], Coming, [], [],
            new Dictionary<string, IReadOnlyDictionary<string, string[]>>(), [])
        {
            Tier = 0,
            Unique = false,
            Fellows = [new("tracker", TrackerName), new("enforcer", EnforcerName)],
            Recruits = [new(fighter, 6, 10)],
            Arrival = new(Herald, Talk),
        };
    }

    /// <summary>
    /// The war captain's name.
    /// </summary>
    public static readonly string CaptainName = ModText.Mark("War Captain");

    /// <summary>
    /// His fellows' names.
    /// </summary>
    public static readonly string TrackerName = ModText.Mark("Tracker"), EnforcerName = ModText.Mark("Enforcer");

    /// <summary>
    /// His band's name.
    /// </summary>
    public static readonly string BandName = ModText.Mark("Reckoning War Band");

    /// <summary>
    /// The notice of his coming, the faction's name for {1}.
    /// </summary>
    public static readonly string Coming =
        ModText.Mark("Word of how many of the {1} you hold has spread. A war band is coming to find out who has been imprisoning their people.");

    /// <summary>
    /// What the runner cries at the gate.
    /// </summary>
    public static readonly string[] Herald =
    [
        ModText.Mark("Hear me in there! A war band is right behind me!"),
        ModText.Mark("They're asking every road who has been caging their people. They were told it was you."),
        ModText.Mark("I've said what I was paid to say. Watch the road, because I'm not staying!"),
    ];

    /// <summary>
    /// The three's talk at the stand-off spot: the captain 0, the tracker 1, the enforcer 2.
    /// </summary>
    public static readonly StageTurn[] Talk =
    [
        new(0, ModText.Mark("This is the place. Look at those walls.")),
        new(1, ModText.Mark("Every trail I followed ended here. Our people went missing on these roads and never came home.")),
        new(2, ModText.Mark("I counted the cages from the ridge. That's no accident.")),
        new(0, ModText.Mark("Somebody in there has been selling our own like meat at the market.")),
        new(1, ModText.Mark("We could ask them first. Give them a chance to open the gate.")),
        new(2, ModText.Mark("I didn't walk all this way to knock politely.")),
        new(0, ModText.Mark("We find out who has been imprisoning our people, and anyone we find in a cage comes home with us.")),
        new(1, ModText.Mark("And whoever put them there?")),
        new(0, ModText.Mark("They answer for it. Move in!")),
    ];

    /// <summary>
    /// Every text a generic leader says.
    /// </summary>
    public static IEnumerable<string> Lines() => For("0-none", "", "", "").Lines();

    #endregion
}
