using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation.Bodies;
using OpenArms.Strength;

namespace OpenArms.Warden;

/// <summary>
/// The hunt captains (docs/open-arms.md "Hunt captains"): the first reckoning of every faction with no named leader of its own at tier 0. Each
/// faction with squads to send gets three unique copies of its strongest character (<see cref="Source"/>), a Hunt Captain with his Tracker and
/// his Enforcer, worth 300 points each, with six to ten of its weakest at 100. They come on stage as Moe's band does: a runner cries
/// them at the gate, they say at their stand-off spot that they will find out who has been locking up their people, then attack.
/// </summary>
public static class Captains
{
    /// <summary>
    /// The first block of record ids, the number of blocks and each block's size: a faction's block is fixed by its record id
    /// (<see cref="Slot"/>), so saves keep their captains whatever other mods come and go.
    /// </summary>
    public const int FirstBlock = 100000, Slots = 90000, BlockSize = 10;

    /// <summary>
    /// The start of a captain's <see cref="RaidLeader.Key"/>; the faction's record id follows.
    /// </summary>
    public const string KeyPrefix = "captains@";

    /// <summary>
    /// The captains' names and their band's.
    /// </summary>
    public static readonly string CaptainName = ModText.Mark("Hunt Captain"), TrackerName = ModText.Mark("Tracker"),
        EnforcerName = ModText.Mark("Enforcer"), BandName = ModText.Mark("The Hunt Captain's Band");

    /// <summary>
    /// What the holder hears when they set out; {1} is the faction.
    /// </summary>
    public static readonly string Coming =
        ModText.Mark("{1} have heard how many of their people you hold. Three of their best are coming to find out who locked them up.");

    /// <summary>
    /// What the runner cries and what the captains say at their spot.
    /// </summary>
    public static readonly Arrival Arrival = new(
        [
            ModText.Mark("Hear me in there! Three of their best are right behind me!"),
            ModText.Mark("They want to know who has been locking up their people. I was paid to cry it at your gate."),
            ModText.Mark("Watch the road! I'm not staying to see what they do!"),
        ],
        [
            new(0, ModText.Mark("This is the place. Look at all those cages.")),
            new(1, ModText.Mark("Our people went missing on this road. The tracks all end here.")),
            new(2, ModText.Mark("Somebody in there put them in irons and sold them on.")),
            new(0, ModText.Mark("Then we find out who. We ask nicely once.")),
            new(1, ModText.Mark("And if they won't talk?")),
            new(0, ModText.Mark("Then we take whoever can still walk and ask them at home.")),
            new(2, ModText.Mark("Leave the asking to me.")),
            new(0, ModText.Mark("Spread out. Nobody leaves until we know who did it.")),
        ]);

    /// <summary>
    /// The captains of the last data pass, one leader per faction (<see cref="RaidLeaders.Every"/>).
    /// </summary>
    public static IReadOnlyList<RaidLeader> Made { get; private set; } = [];

    /// <summary>
    /// Makes the captains of every faction in <paramref name="db"/> that has a town assault with a squad to copy and no named leader at tier 0,
    /// in the order of their record ids, and keeps them in <see cref="Made"/>.
    /// </summary>
    public static IReadOnlyList<RaidLeader> Make(GameDatabase db)
    {
        var taken = new HashSet<int>();
        var made = new List<RaidLeader>();
        foreach (var faction in db.OfType(FcsRecordType.Faction).OrderBy(f => f.StringId, StringComparer.Ordinal))
        {
            if (faction.StringId == Heralds.Faction || RaidLeaders.All.Any(l => l.Faction == faction.StringId && l.Tier == 0)) continue;
            if (Source(db, faction) is not { } source) continue;

            int slot = Slot(faction.StringId);
            while (!taken.Add(slot)) slot = (slot + 1) % Slots;
            made.Add(For(faction.StringId, FirstBlock + slot * BlockSize, source));
        }

        Made = made;
        return made;
    }

    /// <summary>
    /// One log line per faction's captains: "hunt captains, {faction}: captains {elite} from {squad}, recruits {recruit}", each name with its
    /// record id (a name the game makes up as it spawns, such as <c>/GENNAME/</c>, shows as such).
    /// </summary>
    public static IEnumerable<string> Picks(GameDatabase db, IEnumerable<RaidLeader> made) => made.Select(c =>
        $"hunt captains, {Label(db, c.Faction)}: captains {Label(db, c.From)} from {Label(db, c.FromBand)}, recruits {Label(db, c.Recruits![0].Character)}");

    /// <summary>
    /// A record's name and id.
    /// </summary>
    static string Label(GameDatabase db, string id) => $"{db.Find(id)?.Name ?? "?"} ({id})";

    /// <summary>
    /// Forgets the captains (for tests).
    /// </summary>
    public static void Clear() => Made = [];

    /// <summary>
    /// A faction's captains, in block <paramref name="block"/>, made from <paramref name="source"/>.
    /// </summary>
    public static RaidLeader For(string faction, int block, CaptainSource source) => new(
        KeyPrefix + faction,
        faction,
        block,
        CaptainName,
        BandName,
        source.Elite,
        source.Squad,
        "",
        8,
        [],
        Coming,
        [],
        [],
        new Dictionary<string, IReadOnlyDictionary<string, string[]>>(),
        [])
    {
        Tier = 0,
        Fellows = [new("tracker", TrackerName), new("enforcer", EnforcerName)],
        Recruits = [new(source.Recruit, 6, 10)],
        Arrival = Arrival,
    };

    /// <summary>
    /// The factions whose raid on the player is no town assault but which send a reckoning all the same, from all their campaigns' squads, else
    /// from the squad templates that name them (the Hungry Bandits have no campaign squads at all): the Hungry Bandits. Every other faction with no town assault (guild branches, realtors, slaves, traders) sends none: taking any campaign's
    /// squads gave 83 of them receptionists, bartenders and slaves for captains.
    /// </summary>
    public static readonly IReadOnlySet<string> RaidsWithoutAssault = new HashSet<string>(StringComparer.Ordinal) { "1305-gamedata.base" };

    /// <summary>
    /// What a faction's captains are made from: the characters of its town assaults' squads (those in <see cref="RaidsWithoutAssault"/>: of all
    /// its campaigns' squads), the strongest for the captains, in that character's squad, and the weakest for the recruits (<see cref="Rank"/>).
    /// Characters of another faction (a mod's squad lent to many factions' campaigns) and named (unique) ones are passed over while any other is
    /// left. Null with no character at all. Taking only the first assault's first squad gave the United Cities elites for recruits and the Hives
    /// drones for captains over Praetorian recruits; taking every squad's weakest without the faction check gave eleven factions the same
    /// Pacifier for recruits.
    /// </summary>
    public static CaptainSource? Source(GameDatabase db, GameRecord faction)
    {
        bool exception = RaidsWithoutAssault.Contains(faction.StringId);
        var found = Assaults(db, faction, !exception).ToList();
        if (found.Count == 0 && exception) found = [.. OwnSquads(db, faction)];
        found = Prefer(found, f => db.Find(f.Character) is not { } c || Of(c, faction));
        found = Prefer(found, f => db.Find(f.Character) is not { } c || !c.GetBool("unique"));
        if (found.Count == 0) return null;

        var ranked = found.Select((f, i) => (f.Squad, f.Character, Rank: Rank(db, f.Character), f.Leads, Order: i)).ToList();
        var elite = ranked.OrderByDescending(f => f.Rank).ThenByDescending(f => f.Leads).ThenBy(f => f.Order).First();
        var recruit = ranked.OrderBy(f => f.Rank).ThenBy(f => f.Leads).ThenBy(f => f.Order).First();
        return new CaptainSource(elite.Squad, elite.Character, recruit.Character);
    }

    /// <summary>
    /// The characters of the squads <paramref name="faction"/>'s campaigns send, with their squad and whether they lead it: its town assaults'
    /// only when <paramref name="assaults"/>, else every campaign's. On a tie in <see cref="Rank"/> a squad's leader makes the captains and a
    /// member the recruits.
    /// </summary>
    static IEnumerable<(string Squad, string Character, bool Leads)> Assaults(GameDatabase db, GameRecord faction, bool assaults)
    {
        foreach (var link in faction.GetReferences("campaigns"))
        {
            if (db.Find(link.TargetStringId) is not { Type: FcsRecordType.FactionCampaign } record) continue;

            var campaign = CampaignData.From(db, record, false);
            if (assaults && campaign.Key != CampaignKey.AssaultTown) continue;

            foreach (var squad in campaign.SquadsToUse)
            {
                if (squad.V0 <= 0 || db.Find(squad.Id) is not { Type: FcsRecordType.SquadTemplate } template) continue;

                foreach (var c in Members(db, template)) yield return (template.StringId, c.Character, c.Leads);
            }
        }
    }

    /// <summary>
    /// The characters of the squad templates whose <c>faction</c> is <paramref name="faction"/>, as <see cref="Assaults"/> gives them.
    /// </summary>
    static IEnumerable<(string Squad, string Character, bool Leads)> OwnSquads(GameDatabase db, GameRecord faction)
    {
        foreach (var template in db.OfType(FcsRecordType.SquadTemplate).OrderBy(t => t.StringId, StringComparer.Ordinal))
        {
            if (!template.GetReferences("faction").Any(r => r.TargetStringId == faction.StringId)) continue;

            foreach (var c in Members(db, template)) yield return (template.StringId, c.Character, c.Leads);
        }
    }

    /// <summary>
    /// The items that pass <paramref name="test"/>, or all of them when none does.
    /// </summary>
    static List<T> Prefer<T>(List<T> items, Func<T, bool> test) => items.Where(test).ToList() is { Count: > 0 } kept ? kept : items;

    /// <summary>
    /// Whether a CHARACTER record is <paramref name="faction"/>'s: it names that faction, or none.
    /// </summary>
    static bool Of(GameRecord character, GameRecord faction) =>
        character.GetReferences("faction").ToList() is not { Count: > 0 } named || named.Any(r => r.TargetStringId == faction.StringId);

    /// <summary>
    /// How strong a CHARACTER record is as made: the mean of the stats a fighter is priced by (<see cref="CharacterScore.Priced"/>), read as the
    /// engine's <c>BodyFactory</c> reads them, from the STATS record it names, else from its stat groups. 0 for a record that is not there.
    /// </summary>
    public static double Rank(GameDatabase db, string character)
    {
        if (db.Find(character) is not { } record) return 0;

        var values = record.GetReferences("stats").Select(r => db.Find(r.TargetStringId)).FirstOrDefault(r => r is not null) is { } stats
            ? StatsData.Read(stats)
            : CharacterStats.FromGroups(record.GetInt("combat stats"), record.GetInt("unarmed stats"), record.GetInt("stealth stats"),
                record.GetInt("ranged stats"), record.GetInt("strength"));
        return CharacterScore.Priced.Average(stat => values[(int)stat]);
    }

    /// <summary>
    /// A squad template's CHARACTER records, its leaders first.
    /// </summary>
    static IEnumerable<(string Character, bool Leads)> Members(GameDatabase db, GameRecord template) =>
        Characters(db, template, "leader").Select(c => (c, true)).Concat(Characters(db, template, "squad").Select(c => (c, false)));

    /// <summary>
    /// The CHARACTER records a squad template's <paramref name="list"/> names, in order.
    /// </summary>
    static IEnumerable<string> Characters(GameDatabase db, GameRecord template, string list) =>
        template.GetReferences(list).Where(r => db.Find(r.TargetStringId) is { Type: FcsRecordType.Character }).Select(r => r.TargetStringId);

    /// <summary>
    /// A faction record id's block slot: its FNV-1a hash, so it never depends on which other factions are loaded.
    /// </summary>
    public static int Slot(string faction)
    {
        uint hash = 2166136261;
        foreach (char c in faction) hash = (hash ^ c) * 16777619;
        return (int)(hash % Slots);
    }

    /// <summary>
    /// Whether <paramref name="leader"/> is a faction's captains rather than a named leader.
    /// </summary>
    public static bool Are(RaidLeader leader) => leader.Key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Every text the captains say.
    /// </summary>
    public static IEnumerable<string> Lines() => [CaptainName, TrackerName, EnforcerName, BandName, Coming, .. Arrival.Lines()];
}

/// <summary>
/// What a faction's captains are made from (<see cref="Captains.Source"/>).
/// </summary>
/// <param name="Squad">The SQUAD_TEMPLATE their band is copied from: the captains' own squad.</param>
/// <param name="Elite">The CHARACTER the three captains are copies of.</param>
/// <param name="Recruit">The CHARACTER their recruits are.</param>
public sealed record CaptainSource(string Squad, string Elite, string Recruit);
