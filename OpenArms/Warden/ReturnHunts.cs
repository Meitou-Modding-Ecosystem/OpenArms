using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace OpenArms.Warden;

/// <summary>
/// Where a return hunt stands (<see cref="Hunt.Phase"/>).
/// </summary>
public enum HuntPhase : byte
{
    /// <summary>
    /// On the road from the leader's home; spawns at <see cref="Hunt.Due"/>.
    /// </summary>
    Travel,

    /// <summary>
    /// In the world, running down its quarry until <see cref="Hunt.Due"/>.
    /// </summary>
    Chase,
}

/// <summary>
/// A beaten leader's named men coming back for the standing that beat them (<see cref="ReturnHunts"/>), kept in the warden book.
/// </summary>
public sealed class Hunt
{
    /// <summary>
    /// The standing's holder (the played faction) and the raiders' faction.
    /// </summary>
    public required int Holder { get; init; }

    /// <inheritdoc cref="Holder"/>
    public required int Faction { get; init; }

    /// <summary>
    /// The leader's <see cref="RaidLeader.Key"/>.
    /// </summary>
    public required string Leader { get; init; }

    /// <summary>
    /// The name of the character they hunt (a character's id changes on load).
    /// </summary>
    public required string Quarry { get; init; }

    /// <summary>
    /// Where the hunt stands.
    /// </summary>
    public HuntPhase Phase { get; set; }

    /// <summary>
    /// The game hour its phase ends.
    /// </summary>
    public double Due { get; set; }

    /// <summary>
    /// Its platoon while in the world; -1 before it spawns or after a load (found again by its men, <see cref="ReturnHunts"/>).
    /// </summary>
    public int Platoon { get; set; } = -1;

    /// <summary>
    /// The game hour of the last order to its men.
    /// </summary>
    public double Ordered { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The key of its party slot in Rivalry Core.
    /// </summary>
    public string Key => KeyOf(Leader, Holder);

    /// <summary>
    /// The party slot key of <paramref name="leader"/>'s hunt of <paramref name="holder"/>.
    /// </summary>
    public static string KeyOf(string leader, int holder) => $"{leader}@{holder}";
}

/// <summary>
/// Return hunts (docs/open-arms.md "Return hunts"): a leader's named men who got away from a reckoning their standing beat come back, with their
/// band, for the holder's character their faction holds the largest grudge against. Only with Rivalry Core loaded: its grudge ledger picks the
/// quarry, and a hunt waits for and holds its one hostile party slot, so it never comes with another hostile party. A hunt travels from the
/// leader's home, spawns out of sight round its quarry, runs it down and attacks it. It ends when its men are all down, its quarry is down or
/// gone, or its time is up; those still free come again once Rivalry Core's rest between hostile parties is over, until none is free.
/// </summary>
/// <param name="mod">The mod's id, in whose name hunts hold their bands.</param>
/// <param name="population">The population's data.</param>
/// <param name="rivalry">Rivalry Core, or null without it (no hunts).</param>
/// <param name="tell">Tells a played faction something.</param>
public sealed class ReturnHunts(string mod, Func<PopulationData?> population, RivalryLink? rivalry, Action<World, int, string> tell)
{
    #region Rules

    /// <summary>
    /// The spawn ring round the quarry, its hours to run it down, and how close it strikes (Rivalry Core's hit squad figures).
    /// </summary>
    public const float MinRadius = 2200, MaxRadius = 3400, StrikeRange = 150;

    /// <inheritdoc cref="MinRadius"/>
    public const double ChaseHours = 24;

    /// <summary>
    /// The longest a hunt is on the road (Rivalry Core's <c>HuntTravelMaxHours</c>); a spawn that fails keeps trying this long.
    /// </summary>
    public const double TravelMaxHours = 48;

    /// <summary>
    /// Game seconds between orders to a hunt's men.
    /// </summary>
    public const double OrderSeconds = 8;

    /// <summary>
    /// Whether a named man can come on a hunt: alive, not imprisoned, and not in the world (the game makes a unique only while no squad holds him,
    /// so one still walking home, recruited or carried waits).
    /// </summary>
    public static bool CanCome(bool alive, bool claimed) => alive && !claimed;

    /// <summary>
    /// The quarry among the holder's characters: the standing one with the largest grudge, ties by name; none when nobody has any grudge.
    /// </summary>
    public static string? QuarryOf(IEnumerable<(string Name, bool Down, float Grudge)> characters) => characters
        .Where(c => !c.Down && c.Grudge > 0)
        .OrderByDescending(c => c.Grudge)
        .ThenBy(c => c.Name, StringComparer.Ordinal)
        .Select(c => c.Name)
        .FirstOrDefault();

    /// <summary>
    /// What a hunt does at <paramref name="now"/> in the chase: end, or go on (and strike when a man is in range).
    /// </summary>
    public static bool Over(int able, bool quarryStanding, double now, double due) => able == 0 || !quarryStanding || now >= due;

    #endregion

    #region Offers

    /// <summary>
    /// Once a game hour: keeps the slots of the hunts out, and puts each beaten leader whose men can come in Rivalry Core's queue; one that wins
    /// its slot sets out.
    /// </summary>
    public void Hourly(World world, WardenBook book)
    {
        if (rivalry is null) return;

        foreach (var hunt in book.Hunts) rivalry.Renew(world, hunt.Key, hunt.Faction);
        foreach (var (key, standing) in book.Standings)
            foreach (string leaderKey in standing.Beaten)
                if (RaidLeaders.All.FirstOrDefault(l => l.Key == leaderKey) is { } leader) Offer(world, book, key.Holder, key.Faction, leader);
    }

    /// <summary>
    /// Proposes <paramref name="leader"/>'s hunt of <paramref name="holder"/> when none is out, one of his men can come and a character is hated.
    /// </summary>
    void Offer(World world, WardenBook book, int holder, int faction, RaidLeader leader)
    {
        string key = Hunt.KeyOf(leader.Key, holder);
        if (rivalry is null || book.Hunts.Any(h => h.Key == key) || !Comes(world, leader)) return;
        if (Hated(world, holder, faction) is not { } quarry) return;

        float grudge = rivalry.Grudge(world, faction, quarry);
        double travel = Math.Clamp(rivalry.TravelHours(world, faction, quarry), 0, TravelMaxHours);
        if (!rivalry.Propose(world, key, faction, grudge, travel)) return;

        string name = world.Characters.NameOf(quarry);
        book.Hunts.Add(new Hunt { Holder = holder, Faction = faction, Leader = leader.Key, Quarry = name, Due = world.GameHours + travel });
    }

    /// <summary>
    /// Whether any of <paramref name="leader"/>'s named men can come.
    /// </summary>
    static bool Comes(World world, RaidLeader leader) =>
        leader.Voices.Length > 0
        && RaidLeaders.Men.Where(m => m.Leader == leader).Any(m => CanCome(world.Uniques.IsAlive(m.Id), world.Uniques.IsClaimed(m.Id)));

    /// <summary>
    /// The holder's character <paramref name="faction"/> hates most (<see cref="QuarryOf"/>), or null.
    /// </summary>
    CharacterId? Hated(World world, int holder, int faction)
    {
        var people = Holders(world, holder).Select(p => (p.Id, p.Name, p.Down, Grudge: rivalry!.Grudge(world, faction, p.Id))).ToList();
        string? name = QuarryOf(people.Select(p => (p.Name, p.Down, p.Grudge)));
        return name is null ? null : people.First(p => p.Name == name).Id;
    }

    /// <summary>
    /// The holder's living characters in the world, in slot order.
    /// </summary>
    static IEnumerable<(CharacterId Id, string Name, bool Down)> Holders(World world, int holder)
    {
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
            if (table.Next[s].Alive && table.Cold(s) is { } c && c.Faction == holder && c.IsPlayer)
                yield return (table.IdOf(s), c.Name, Captivity.CaptiveWorld.Down(c) || c.IsImprisoned);
    }

    #endregion

    #region Hunting

    /// <summary>
    /// Moves the hunts on; one that ends gives back its slot.
    /// </summary>
    public void Step(World world, WardenBook book)
    {
        if (book.Hunts.Count == 0) return;

        foreach (var hunt in book.Hunts.ToList())
        {
            if (hunt.Phase == HuntPhase.Travel ? Travel(world, hunt) : Chase(world, hunt)) continue;

            End(world, hunt);
            book.Hunts.Remove(hunt);
        }
    }

    /// <summary>
    /// On the road: once it is due the band spawns in the ring round the quarry, homed at the leader's home, held, and the holder is told. A quarry
    /// gone, a leader unknown, or a spawn that keeps failing ends it.
    /// </summary>
    bool Travel(World world, Hunt hunt)
    {
        if (world.GameHours < hunt.Due) return true;
        if (Leader(hunt) is not { } leader || Quarry(world, hunt) is not { } quarry) return false;
        if (population() is not { } data || Population(world) is not { } system) return false;

        var at = Flat(world.Characters.Next[quarry.Slot].Position);
        int home = (leader.Home is { } id ? data.Sites.FirstOrDefault(s => s.Record.Id == id)?.Index : null) ?? -1;
        int platoon = system.SpawnPlatoon(world, hunt.Faction, leader.Band, home, at, MinRadius, MaxRadius);
        if (platoon < 0) return world.GameHours < hunt.Due + TravelMaxHours;

        PopulationSystem.HoldPlatoon(world, platoon, mod, true);
        hunt.Platoon = platoon;
        hunt.Phase = HuntPhase.Chase;
        hunt.Due = world.GameHours + ChaseHours;
        tell(world, hunt.Holder, ModText.Format(leader.Returning ?? "", hunt.Quarry));
        return true;
    }

    /// <summary>
    /// In the chase: its able men run to the quarry, and within <see cref="StrikeRange"/> those not yet fighting are ordered to attack it.
    /// </summary>
    bool Chase(World world, Hunt hunt)
    {
        var men = Members(world, hunt);
        var able = men.Where(m => world.Characters.TryResolveNext(m, out int s) && world.Characters.Cold(s) is { } c && !Captivity.CaptiveWorld.Down(c))
            .ToList();
        var quarry = Quarry(world, hunt);
        if (Over(able.Count, quarry is not null, world.GameHours, hunt.Due)) return false;
        if ((world.GameHours - hunt.Ordered) * World.SecondsPerGameHour < OrderSeconds) return true;

        hunt.Ordered = world.GameHours;
        var target = quarry!.Value;
        var at = world.Characters.Next[target.Slot].Position;
        if (able.Any(m => Distance(world, m, Flat(at)) <= StrikeRange)) Strike(world, hunt, able, target);
        else foreach (var man in able) world.GiveOrder(man, TaskType.MoveCusOrdered, point: at);
        return true;
    }

    /// <summary>
    /// Orders the men not fighting yet to attack the quarry, whom their squad now holds as an enemy.
    /// </summary>
    static void Strike(World world, Hunt hunt, List<CharacterId> able, CharacterId quarry)
    {
        if (world.Platoons.Find(hunt.Platoon) is { SquadId: >= 0 } p) world.SystemOf<DialogueSystem>()?.Memory.Flag(world, p.SquadId, quarry, MemoryTag.TempEnemy);

        var idle = able.Where(m => world.Characters.TryResolveNext(m, out int s) && world.Characters.Cold(s) is { InCombat: false }).ToList();
        if (idle.Count > 0) world.Defer(new AttackOrder(idle, quarry) { Tick = world.Tick + 1, Source = TaskSource.Npc });
    }

    /// <summary>
    /// Lets the band go back to the game and gives back the party slot.
    /// </summary>
    void End(World world, Hunt hunt)
    {
        if (hunt.Platoon >= 0) PopulationSystem.HoldPlatoon(world, hunt.Platoon, mod, false);
        rivalry?.Release(world, hunt.Key);
    }

    /// <summary>
    /// The living members of a hunt's band. After a load its platoon is found again by any of its named men in the world.
    /// </summary>
    static List<CharacterId> Members(World world, Hunt hunt)
    {
        if (world.Platoons.Find(hunt.Platoon) is null && Leader(hunt) is { } leader)
        {
            foreach (var man in RaidLeaders.Men.Where(m => m.Leader == leader))
                if (world.Uniques.Find(man.Id) is { Handle.IsNone: false } e && world.Characters.TryResolveNext(e.Handle, out int slot)
                    && world.Characters.Cold(slot) is { SquadId: >= 0 } c && world.Platoons.All.FirstOrDefault(p => p.SquadId == c.SquadId) is { } found)
                {
                    hunt.Platoon = found.Id;
                    break;
                }
        }

        if (hunt.Platoon < 0 || world.Platoons.Find(hunt.Platoon) is not { State: PlatoonState.Loaded, SquadId: >= 0 } p) return [];
        return world.Squads.Find(p.SquadId) is { } squad ? [.. squad.Members.Where(world.Characters.IsAlive)] : [];
    }

    /// <summary>
    /// The quarry, standing in the world; null when it is down, held or gone.
    /// </summary>
    static CharacterId? Quarry(World world, Hunt hunt)
    {
        foreach (var (id, name, down) in Holders(world, hunt.Holder))
            if (name == hunt.Quarry) return down ? null : id;

        return null;
    }

    /// <summary>
    /// The leader a hunt was sent for.
    /// </summary>
    static RaidLeader? Leader(Hunt hunt) => RaidLeaders.All.FirstOrDefault(l => l.Key == hunt.Leader);

    /// <summary>
    /// How far a character stands from a point on the ground; infinity when it is not in the world.
    /// </summary>
    static float Distance(World world, CharacterId who, Vector2 at) =>
        world.Characters.TryResolveNext(who, out int slot) ? Vector2.Distance(Flat(world.Characters.Next[slot].Position), at) : float.PositiveInfinity;

    /// <summary>
    /// A point on the ground.
    /// </summary>
    static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    /// <summary>
    /// The population system of <paramref name="world"/>.
    /// </summary>
    static PopulationSystem? Population(World world) => world.SystemOf<PopulationSystem>();

    #endregion
}
