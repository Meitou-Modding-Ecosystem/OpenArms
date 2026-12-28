using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;

namespace OpenArms.Captivity;

/// <summary>
/// One living character found in the world.
/// </summary>
/// <param name="Id">Its id.</param>
/// <param name="Slot">Its slot.</param>
/// <param name="Cold">Its state.</param>
/// <param name="At">Where it stands.</param>
public readonly record struct Found(CharacterId Id, int Slot, CharacterCold Cold, Vector3 At);

/// <summary>
/// The world as playing as a slave reads and moves it: characters by lasting id, the owner's guards and slaves round a place, cages,
/// containers, towns, orders and barks. Serial phases only.
/// </summary>
/// <param name="world">The world.</param>
/// <param name="population">The population data (factions, relations, towns, items).</param>
/// <param name="modId">The mod's id, for platoon tags.</param>
public sealed class CaptiveWorld(World world, PopulationData population, string modId)
{
    #region Fields

    /// <summary>
    /// The game's slave states: 1 slave, 2 escaping.
    /// </summary>
    public const byte SlaveState = 1, Escaping = 2;

    /// <summary>
    /// How near a cage or container a character must be to use it: 4 m.
    /// </summary>
    public const float UseReach = 40;

    /// <summary>
    /// The player's cages kept for a pen's slave who is out (<see cref="Overseeing.Reservations"/>): never handed out as free.
    /// </summary>
    public IReadOnlySet<string> Reserved { get; init; } = new HashSet<string>();

    /// <summary>
    /// The orders playing as a slave gave, kept between steps.
    /// </summary>
    public CaptivityOrders Orders { get; init; } = new();

    /// <summary>
    /// The world.
    /// </summary>
    public World World { get; } = world;

    /// <summary>
    /// The population data.
    /// </summary>
    public PopulationData Population { get; } = population;

    /// <summary>
    /// The mod's id.
    /// </summary>
    public string ModId { get; } = modId;

    /// <summary>
    /// The game hour now.
    /// </summary>
    public double Now => World.GameHours;

    /// <summary>
    /// The game day now.
    /// </summary>
    public long Today => CaptivityRules.Day(World.GameHours);

    /// <summary>
    /// The hour of the day now, 0 to 24.
    /// </summary>
    public double HourOfDay => World.GameHours - Today * 24;

    #endregion

    #region Characters

    /// <summary>
    /// The living character with a lasting id, or null.
    /// </summary>
    public Found? ByLasting(ulong id)
    {
        if (id == 0) return null;

        return Resolve(World.LastingIds.Find(new LastingId(id)));
    }

    /// <summary>
    /// The living character, or null.
    /// </summary>
    public Found? Resolve(CharacterId id)
    {
        var table = World.Characters;
        if (id.IsNone || !table.TryResolveNext(id, out int slot) || !table.Next[slot].Alive) return null;
        if (table.Cold(slot) is not { Medical.Dead: false } c) return null;

        return new Found(id, slot, c, table.Next[slot].Position);
    }

    /// <summary>
    /// A character's lasting id, given the first time.
    /// </summary>
    public ulong Lasting(CharacterId id) => World.LastingIds.GetOrGive(id).Value;

    /// <summary>
    /// Every living character.
    /// </summary>
    public IEnumerable<Found> All()
    {
        var table = World.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { Medical.Dead: false } c) continue;

            yield return new Found(table.IdOf(slot), slot, c, table.Next[slot].Position);
        }
    }

    /// <summary>
    /// The owner's free, standing people within <paramref name="reach"/> of a point: its guards there.
    /// </summary>
    public List<Found> Guards(int owner, Vector3 at, float reach = CaptivityRules.GuardReach) =>
    [
        .. All().Where(f => f.Cold is { IsPlayer: false, SlaveState: 0, IsImprisoned: false } c && c.Faction == owner && c.Animal is null
            && Vector3.Distance(f.At, at) <= reach && !Down(c)),
    ];

    /// <summary>
    /// The nearest of some guards who sees a character (the engine's own sight at its last look: view, light, walls and the character's stealth),
    /// or null. A guard yet to take its first look counts as seeing. Caught by whoever stood nearest, a slave was caught through walls, in the dark
    /// and behind a guard's back.
    /// </summary>
    public Found? Witness(IEnumerable<Found> guards, Found who) =>
        Nearest(guards.Where(g => Spots(Meitou.Simulation.Bodies.CharacterFacts.Senses(World, g.Slot)?.Sees(who.Id))), who.At);

    /// <summary>
    /// Whether a guard spots a character, from whether its last look saw it (null: it has not looked yet).
    /// </summary>
    public static bool Spots(bool? sees) => sees ?? true;

    /// <summary>
    /// The owner's NPC slaves within <paramref name="reach"/> of a point.
    /// </summary>
    public List<Found> Slaves(int owner, Vector3 at, float reach) =>
    [
        .. All().Where(f => f.Cold is { IsPlayer: false, SlaveState: SlaveState } c && c.SlaveOwner == owner && c.Animal is null
            && Vector3.Distance(f.At, at) <= reach),
    ];

    /// <summary>
    /// The nearest of some characters to a point, or null.
    /// </summary>
    public static Found? Nearest(IEnumerable<Found> among, Vector3 at) =>
        among.OrderBy(f => Vector3.DistanceSquared(f.At, at)).Cast<Found?>().FirstOrDefault();

    /// <summary>
    /// Knocked out, crawling or worse.
    /// </summary>
    public static bool Down(CharacterCold c) => c.Medical is { Unconscious: true } or { Crawling: true } or { Dead: true };

    /// <summary>
    /// The leader of a squad, or none.
    /// </summary>
    public CharacterId LeaderOf(int squad) => squad >= 0 && World.Squads.Find(squad) is { } s ? s.Leader : CharacterId.None;

    #endregion

    #region Orders and lines

    /// <summary>
    /// Orders a character to walk to a point.
    /// </summary>
    public void Walk(CharacterId who, Vector3 to) => Ordered(who, TaskType.MoveCusOrdered, World.GiveOrder(who, TaskType.MoveCusOrdered, point: to));

    /// <summary>
    /// Orders a character to stay close to another (row 31 Staying close, the game's follow); false when it can't.
    /// </summary>
    public bool Follow(CharacterId who, CharacterId target) => Ordered(who, TaskType.StayCloseToTarget, World.GiveOrder(who, TaskType.StayCloseToTarget, target)).CanRun;

    /// <summary>
    /// Orders a character to work a machine.
    /// </summary>
    public void Work(CharacterId who, string site) => Ordered(who, TaskType.OperateMachinery, World.GiveOrder(who, TaskType.OperateMachinery, site: site));

    /// <summary>
    /// Notes the task an order of ours started (<see cref="Orders"/>): an order of its row running now, not one that waits queued behind another.
    /// Passes the order's check on.
    /// </summary>
    T Ordered<T>(CharacterId who, TaskType row, T check)
    {
        if (Resolve(who)?.Cold.Running is { Source: TaskSource.Order } running && running.Row == row) Orders.Gave(who, running);
        return check;
    }

    /// <summary>
    /// Stops a character on an order of ours where it stands; one on its own or the player's order goes on.
    /// </summary>
    public void Halt(Found who)
    {
        if (OurOrder(who.Id, who.Cold)) World.GiveOrder(who.Id, TaskType.MoveCusOrdered, point: who.At);
    }

    /// <summary>
    /// Whether a character's running task is one an order of ours started.
    /// </summary>
    public bool OurOrder(CharacterId who, CharacterCold c) => Orders.Ours(who, c.Running);

    /// <summary>
    /// Orders a character to attack another until it is down.
    /// </summary>
    public void Attack(CharacterId who, CharacterId target) => World.GiveOrder(who, TaskType.UnprovokedFocusedMeleeAttack, target);

    /// <summary>
    /// A line over a character's head.
    /// </summary>
    public void Bark(CharacterId who, string text) => World.Bark(who, ModText.Get(text));

    /// <summary>
    /// One of a few lines, picked by a number.
    /// </summary>
    public static string Pick(string[] lines, ulong by) => lines[(int)(by % (ulong)lines.Length)];

    /// <summary>
    /// A draw in 0 to 1 from the world seed, a key and the tick.
    /// </summary>
    public double Draw(ulong key) => Rng.Float(Rng.Mix(World.Seed ^ Rng.Mix(key) ^ (ulong)World.Tick));

    /// <summary>
    /// A notice on the message line.
    /// </summary>
    public void Notice(string text) => World.Post(ModText.Get(text));

    #endregion

    #region Cages and containers

    /// <summary>
    /// The cage a character is in, or null.
    /// </summary>
    public Fixture? CageOf(CharacterCold c) => c.IsImprisoned && c.InWhat is { } id ? World.Fixtures.Find(id) : null;

    /// <summary>
    /// Puts a character in a cage and locks it.
    /// </summary>
    public bool Cage(CharacterId who, Fixture cage)
    {
        if (!FixtureRegistry.IsFreeFor(World.Characters, cage, who) || !World.Fixtures.Imprison(World, who, cage)) return false;

        World.Fixtures.SetLocked(cage, true);
        return true;
    }

    /// <summary>
    /// Orders <paramref name="carrier"/> to pick a downed character up and carry it to a cage, as the game's caging does; false when the lift
    /// cannot start.
    /// </summary>
    public bool Carry(CharacterId carrier, CharacterId who, Fixture cage)
    {
        if (!World.GiveOrder(carrier, TaskType.LiftPersonPlayerOrder, who).CanRun) return false;

        World.GiveOrder(carrier, TaskType.PutInCage, site: cage.Id, queued: true);
        return true;
    }

    /// <summary>
    /// Lets a character out of its cage.
    /// </summary>
    public void LetOut(CharacterId who) => World.Fixtures.Release(World, who, jailer: true);

    /// <summary>
    /// A free cage within <paramref name="reach"/> of a point, nearest first, or null; with <paramref name="owner"/> 0 or more, only that faction's.
    /// </summary>
    public Fixture? FreeCage(Vector3 at, float reach, CharacterId who, int owner = -1)
    {
        var spot = World.Fixtures.CageSpots(World.Characters)
            .Where(c => c.Occupant.IsNone && !Reserved.Contains(c.Id) && Vector3.Distance(c.Position, at) <= reach && (owner < 0 || c.Owner == owner))
            .OrderBy(c => Vector3.DistanceSquared(c.Position, at))
            .FirstOrDefault();
        return spot is null ? null : World.Fixtures.Find(spot.Id) is { } cage && FixtureRegistry.IsFreeFor(World.Characters, cage, who) ? cage : null;
    }

    /// <summary>
    /// The town site of a cage, or -1.
    /// </summary>
    public int TownOf(Fixture cage) => cage.Site;

    /// <summary>
    /// The owner's nearest container within <paramref name="reach"/> of a point, or null.
    /// </summary>
    public Fixture? Container(int owner, Vector3 at, float reach)
    {
        var spot = World.Fixtures.ContainerSpots
            .Where(c => c.Owner == owner && Vector3.Distance(c.Position, at) <= reach)
            .OrderBy(c => Vector3.DistanceSquared(c.Position, at))
            .FirstOrDefault();
        return spot is null ? null : World.Fixtures.Find(spot.Id);
    }

    /// <summary>
    /// Anyone's nearest container within <paramref name="reach"/> of a point, or null.
    /// </summary>
    public Fixture? AnyContainer(Vector3 at, float reach)
    {
        var spot = World.Fixtures.ContainerSpots
            .Where(c => Vector3.Distance(c.Position, at) <= reach)
            .OrderBy(c => Vector3.DistanceSquared(c.Position, at))
            .FirstOrDefault();
        return spot is null ? null : World.Fixtures.Find(spot.Id);
    }

    #endregion

    #region Items

    /// <summary>
    /// Makes an item of a record, or null.
    /// </summary>
    public ItemInstance? Make(string? record) => record is null ? null : Population.Items.Create(record);

    /// <summary>
    /// The items in an inventory (and its backpack) with a mod tag.
    /// </summary>
    public static List<ItemInstance> Tagged(Inventory? inventory, string tag) => [.. inventory?.Searched(false).Where(i => i.ModTag == tag) ?? []];

    /// <summary>
    /// Moves items from one inventory to another; those that don't fit stay.
    /// </summary>
    public static int Move(Inventory from, Inventory to, IEnumerable<ItemInstance> items)
    {
        int moved = 0;
        foreach (var item in items.ToList())
        {
            if (!from.Remove(item)) continue;

            item.Section = "main";
            if (to.Add(item)) moved++;
            else from.Add(item);
        }

        return moved;
    }

    #endregion

    #region Towns and factions

    /// <summary>
    /// The town site nearest a point, or -1.
    /// </summary>
    public int NearestTown(Vector3 at) => Population.Sites.Count == 0 ? -1
        : Population.Sites.OrderBy(s => Vector3.DistanceSquared(s.Position, at)).First().Index;

    /// <summary>
    /// A town site's centre, or null.
    /// </summary>
    public Vector3? TownAt(int site) => site >= 0 && site < Population.Sites.Count ? Population.Sites[site].Position : null;

    /// <summary>
    /// A faction's index by string id, or -1.
    /// </summary>
    public int Faction(string id) => Population.Relations.IndexOf(id);

    /// <summary>
    /// A faction's string id, or empty.
    /// </summary>
    public string FactionId(int index) => index >= 0 && index < Population.Factions.Count ? Population.Factions[index].Id : "";

    /// <summary>
    /// A faction's name, or empty.
    /// </summary>
    public string FactionName(int index) => index >= 0 && index < Population.Factions.Count ? Population.Factions[index].Name : "";

    /// <summary>
    /// Whether a faction keeps slaves for trade: its kind is slaver.
    /// </summary>
    public bool TradesSlaves(int index) => index >= 0 && index < Population.Factions.Count
        && Population.Factions[index].FundamentalType == Meitou.Data.Gameplay.FundamentalType.Slaver;

    /// <summary>
    /// The faction a town belongs to, or -1.
    /// </summary>
    public int TownFaction(int site) => site >= 0 && site < Population.Sites.Count && Population.Sites[site].Town.Faction is { } id ? Faction(id) : -1;

    /// <summary>
    /// The towns as the road reads them: site, name, centre and whether its faction trades slaves.
    /// </summary>
    public List<(int Site, string Name, Vector2 At, bool Trades)> Towns() =>
    [
        .. Population.Sites.Select(s => (s.Index, s.Town.Name, new Vector2(s.Position.X, s.Position.Z), TradesSlaves(TownFaction(s.Index)))),
    ];

    /// <summary>
    /// Whether a faction is the Holy Nation.
    /// </summary>
    public bool IsHolyNation(int index) => FactionName(index).Contains("Holy Nation", StringComparison.OrdinalIgnoreCase);

    #endregion
}
