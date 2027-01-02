using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;

namespace OpenArms.Warden;

/// <summary>
/// The hunt captains (docs/open-arms.md "Hunt captains"): the first reckoning of every faction with no named leader of its own at tier 0. Each
/// faction with a town assault gets three unique copies of the leader of that assault's first squad, a Hunt Captain with his Tracker and his
/// Enforcer, worth 300 points each, with six to ten of the squad's first fighters at 100. They come on stage as Moe's band does: a runner cries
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
    /// What a faction's captains are made from: the first squad of its first town assault, that squad's leader (else its first fighter) for the
    /// captains and its first fighter for the recruits; null when it has no such squad or no character in it.
    /// </summary>
    public static CaptainSource? Source(GameDatabase db, GameRecord faction)
    {
        foreach (var link in faction.GetReferences("campaigns"))
        {
            if (db.Find(link.TargetStringId) is not { Type: FcsRecordType.FactionCampaign } record) continue;

            var campaign = CampaignData.From(db, record, false);
            if (campaign.Key != CampaignKey.AssaultTown) continue;

            foreach (var squad in campaign.SquadsToUse)
            {
                if (squad.V0 <= 0 || db.Find(squad.Id) is not { Type: FcsRecordType.SquadTemplate } template) continue;

                string? recruit = Characters(db, template, "squad").FirstOrDefault();
                string? elite = Characters(db, template, "leader").FirstOrDefault() ?? recruit;
                if (recruit is not null && elite is not null) return new CaptainSource(template.StringId, elite, recruit);
            }
            return null;
        }
        return null;
    }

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
/// <param name="Squad">The SQUAD_TEMPLATE their band is copied from.</param>
/// <param name="Elite">The CHARACTER the three captains are copies of.</param>
/// <param name="Recruit">The CHARACTER their recruits are.</param>
public sealed record CaptainSource(string Squad, string Elite, string Recruit);
