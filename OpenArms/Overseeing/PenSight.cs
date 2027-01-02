using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// A pen as the world has it now: its cage, the slave inside or let out, the lock, the irons, whether it is work time and whether the slave is
/// hungry.
/// </summary>
/// <param name="Desk">The desk running it.</param>
/// <param name="Pen">The pen.</param>
/// <param name="Cage">The cage's or pole's fixture.</param>
/// <param name="Inside">The player's slave inside, or none.</param>
/// <param name="Out">The pen's slave let out (alive, still the player's slave, not caged anywhere), or none.</param>
/// <param name="LockedIrons">Whether the slave (inside or out) wears locked shackles.</param>
/// <param name="Working">Whether its slave is let out: the pen's work time with a workplace that stands, or its caravan going.</param>
/// <param name="Hungry">Whether the slave needs feeding by its ration (<see cref="OverseerBoard.Hungry"/>).</param>
/// <param name="Unironed">The captive in the cage (prisoner or slave) the overseer is to auto-shackle now (<see cref="OverseerBoard.IronsDue"/>,
/// <see cref="OverseerBoard.ShackleNow"/>), or null.</param>
/// <param name="Crippled">Whether the slave can't walk on its own (<see cref="Cripples.Crippled(Meitou.Simulation.Bodies.MedicalState)"/>).</param>
/// <param name="Carried">Whether the slave who can't walk is the one the desk's market or rental trip carries (<see cref="PenSight.CarriedCage"/>).</param>
/// <param name="HeldBack">Whether a slave who can't walk is kept in its cage when it would have been let out (work hours or the caravan).</param>
/// <param name="NoFood">Whether the slave is hungry but there is no food to be had: none on the desk's overseer and none in a storage of the
/// player's in the base (<see cref="FoodAtHand"/>). Then it is not fed first, so it is still let out (<see cref="OverseerBoard.FeedsFirst"/>).</param>
/// <param name="Inspect">Whether the cage holds a captive and the overseer's hourly walk past it is due (<see cref="Pen.InspectionDue"/>).</param>
public sealed record PenSight(Desk Desk, Pen Pen, Fixture Cage, CharacterId Inside, CharacterId Out, bool LockedIrons, bool Working,
    bool Hungry = false, CharacterId? Unironed = null, bool Crippled = false, bool Carried = false, bool HeldBack = false, bool NoFood = false,
    bool Inspect = false)
{
    /// <summary>
    /// Whether the cage's lock holds.
    /// </summary>
    public bool Locked => Cage.Lock is { Locked: true, Broken: false };

    /// <summary>
    /// What the overseer does here next.
    /// </summary>
    public PenAction Action => OverseerBoard.ActionAt(!Inside.IsNone, Locked, LockedIrons, Working, OverseerBoard.FeedsFirst(Hungry, !NoFood),
        Unironed is not null, Inspect);

    /// <summary>
    /// The slave, inside or out, or none.
    /// </summary>
    public CharacterId Slave => Inside.IsNone ? Out : Inside;

    /// <summary>
    /// Where the cage stands.
    /// </summary>
    public Vector3 At => Cage.Position;

    /// <summary>
    /// Where the overseer stands to tend a cage: its door side, the use node nearest its middle (<see cref="FixtureRegistry.ExitSpot"/>, where the
    /// game stands one let out; a Prisoner Cage's is local +Z), on the floor there; the middle of one with no use node (a pole). Walking to the
    /// middle led the overseer to whatever floor lay nearest it, which can be a gap between the cage's back and a wall.
    /// </summary>
    public static Vector3 Front(World world, Fixture cage) =>
        Front(cage, at => world.Walkability.FloorNear(at.X, at.Z, at.Y, MovementSystem.FloorSlack));

    /// <summary>
    /// <see cref="Front(World, Fixture)"/> with the floor under a point from <paramref name="floor"/> (null: none near, the node itself).
    /// </summary>
    public static Vector3 Front(Fixture cage, Func<Vector3, Vector3?> floor) =>
        FixtureRegistry.ExitSpot(cage) is { } door ? floor(door) ?? door : cage.Position;

    /// <summary>
    /// Reads every pen of a desk whose cage still stands.
    /// </summary>
    public static List<PenSight> Of(World world, Desk desk) =>
        [.. desk.Pens.Select(pen => Of(world, desk, pen)).OfType<PenSight>()];

    /// <summary>
    /// Reads one pen, or null when its cage is gone.
    /// </summary>
    public static PenSight? Of(World world, Desk desk, Pen pen)
    {
        if (world.Fixtures.Find(pen.Cage) is not { Kind: FixtureKind.Cage } cage) return null;

        var inside = InsideOf(world, cage);
        var outside = inside.IsNone ? OutsideOf(world, pen) : CharacterId.None;
        var slave = inside.IsNone ? outside : inside;
        var cold = world.Characters.TryResolveNext(slave, out int slot) ? world.Characters.Cold(slot) : null;
        bool irons = cold is not null && LockSystem.WornShackles(cold) is not null;
        bool hungry = cold is { Medical: { } medical } && OverseerBoard.Hungry(pen.Ration, medical.Hunger, Food.Carries(cold));
        bool crippled = cold?.Medical is { } body && Cripples.Crippled(body);
        bool carried = crippled && Cripples.Carries(desk.Mission, cold?.Medical is { MissingLeg: true }) && CarriedCage(world, desk) == pen.Cage;
        bool hours = pen.Working(world.GameHours) && Workplaces.Has(world, pen), goes = desk.Goes(pen);
        bool working = Cripples.LetsOut(hours, goes, crippled, carried);
        bool heldBack = crippled && !working && (hours || goes);
        bool noFood = hungry && !FoodAtHand(world, desk);
        var unironed = pen.Irons ? UnironedIn(world, pen, cage, working ? inside : CharacterId.None) : null;
        bool inspect = pen.InspectionDue(world.GameHours) && !HeldIn(world, cage).IsNone;
        return new PenSight(desk, pen, cage, inside, outside, irons, working, hungry, unironed, crippled, carried, heldBack, noFood, inspect);
    }

    /// <summary>
    /// Whether the desk's overseer can feed a slave: it carries food, or a storage of the player's in the base holds some for it to fetch (the
    /// same search its rounds make, <see cref="OverseerJob"/>).
    /// </summary>
    public static bool FoodAtHand(World world, Desk desk)
    {
        if (OverseerJob.HoldersAt(world, desk.Site).Any(slot => world.Characters.Cold(slot) is { } c && Food.Carries(c))) return true;
        if (world.Buildings.Find(desk.Site) is not { } site) return false;

        return Food.Store(world, site.Position, OverseerSystem.BaseReach(world, site.Position), Missions.FactionOf(world, desk)) is not null;
    }

    /// <summary>
    /// The caravan pen whose slave who can't walk a market or rental trip carries: one already out with the caravan, else the first in the desk's
    /// order still in its cage; null when no caravan slave is crippled. The others stay in their cages.
    /// </summary>
    public static string? CarriedCage(World world, Desk desk)
    {
        string? first = null;
        foreach (var pen in desk.Pens.Where(p => desk.OnDuty(p) && !p.OnLoan))
        {
            if (world.Fixtures.Find(pen.Cage) is not { Kind: FixtureKind.Cage } cage) continue;

            var inside = InsideOf(world, cage);
            var slave = inside.IsNone ? OutsideOf(world, pen) : inside;
            if (slave.IsNone || !Cripples.Crippled(world, slave) || !Cripples.Carries(desk.Mission, Cripples.Legless(world, slave))) continue;
            if (inside.IsNone) return pen.Cage;

            first ??= pen.Cage;
        }

        return first;
    }

    /// <summary>
    /// The captives the cage holds alive (<see cref="Held"/>), animals too, with their ids.
    /// </summary>
    public static IEnumerable<(CharacterId Id, CharacterCold Cold)> HeldWithIds(World world, Fixture cage) =>
        cage.Occupants.Select(who => (who, Held(world, cage, who))).Where(h => h.Item2 is not null).Select(h => (h.who, h.Item2!));

    /// <summary>
    /// The first captive the cage holds alive (<see cref="Held"/>), not an animal, that the overseer is to shackle now: it wears no locked shackles,
    /// or is an NPC not yet the player's slave (a player character is shackled, never enslaved), and it is new to the cage or it is
    /// <paramref name="leaving"/> (the slave about to be let out) (<see cref="OverseerBoard.ShackleNow"/>); or null. A captive with no lasting id yet
    /// counts as new until the overseer's first shackling or walk past gives it one.
    /// </summary>
    static CharacterId? UnironedIn(World world, Pen pen, Fixture cage, CharacterId leaving)
    {
        foreach (var who in cage.Occupants)
        {
            if (Held(world, cage, who) is not { } c || SquadRegistry.IsAnimal(c)) continue;
            if (!OverseerBoard.IronsDue(true, true, LockSystem.WornShackles(c) is not null, c.IsPlayer || IsPlayersSlave(world, c))) continue;

            if (OverseerBoard.ShackleNow(LastingOf(c) is var id && (id == 0 || id != pen.Checked), who == leaving)) return who;
        }

        return null;
    }

    /// <summary>
    /// A character's lasting id, 0 for none.
    /// </summary>
    public static ulong LastingOf(CharacterCold c) => c.LastingId.IsNone ? 0 : c.LastingId.Value;

    /// <summary>
    /// The captives the cage holds alive (<see cref="Held"/>), animals too.
    /// </summary>
    public static IEnumerable<CharacterCold> HeldAll(World world, Fixture cage) =>
        cage.Occupants.Select(who => Held(world, cage, who)).OfType<CharacterCold>();

    /// <summary>
    /// The first captive the cage holds alive (<see cref="Held"/>), prisoner or slave, or none: whoever the desk's tile shows.
    /// </summary>
    public static CharacterId HeldIn(World world, Fixture cage) =>
        cage.Occupants.FirstOrDefault(who => Held(world, cage, who) is not null, CharacterId.None);

    /// <summary>
    /// A captive the cage holds alive, NPC or player character, but not one of the cage owner's own player characters; or null.
    /// </summary>
    static CharacterCold? Held(World world, Fixture cage, CharacterId who)
    {
        var table = world.Characters;
        if (!FixtureRegistry.Holds(table, cage, who) || !table.TryResolveNext(who, out int slot) || !table.Next[slot].Alive) return null;

        return table.Cold(slot) is { Medical.Dead: false } c && !(c.IsPlayer && c.Faction == cage.Owner) ? c : null;
    }

    /// <summary>
    /// The player's slave in the cage, or none.
    /// </summary>
    static CharacterId InsideOf(World world, Fixture cage)
    {
        var table = world.Characters;
        var who = cage.Occupant;
        if (who.IsNone || !FixtureRegistry.Holds(table, cage, who) || !table.TryResolveNext(who, out int slot)) return CharacterId.None;

        return IsPlayersSlave(world, table.Cold(slot)) ? who : CharacterId.None;
    }

    /// <summary>
    /// The pen's slave out of any cage, or none.
    /// </summary>
    static CharacterId OutsideOf(World world, Pen pen)
    {
        if (pen.Slave == 0) return CharacterId.None;

        var who = world.LastingIds.Find(new LastingId(pen.Slave));
        var table = world.Characters;
        if (who.IsNone || !table.TryResolveNext(who, out int slot) || !table.Next[slot].Alive) return CharacterId.None;

        return table.Cold(slot) is { IsImprisoned: false } c && IsPlayersSlave(world, c) ? who : CharacterId.None;
    }

    /// <summary>
    /// Whether a character is a living slave (state 1) of a faction a human plays (<see cref="Played"/>).
    /// </summary>
    public static bool IsPlayersSlave(World world, CharacterCold? c) =>
        c is { SlaveState: 1, IsPlayer: false, Medical.Dead: false } && Played.Faction(world, c.SlaveOwner);

    /// <summary>
    /// Whether a character is a living slave (state 1) of <paramref name="faction"/>.
    /// </summary>
    public static bool IsSlaveOf(World world, CharacterCold? c, int faction) =>
        c is { SlaveState: 1, IsPlayer: false, Medical.Dead: false } && faction >= 0 && c.SlaveOwner == faction;

    /// <summary>
    /// A building's shown name: the player's name for it, else its record's.
    /// </summary>
    public static string SiteName(World world, GameDatabase data, string site) => world.Buildings.Find(site) is { } b
        ? b.CustomName is { Length: > 0 } custom ? custom : data.Find(b.Record)?.Name ?? b.Record
        : "";

    /// <summary>
    /// A pen's shown name: the player's, else its cage's.
    /// </summary>
    public static string PenName(World world, GameDatabase data, Pen pen, Fixture cage) =>
        pen.Name.Length > 0 ? pen.Name : SiteName(world, data, cage.Building) is { Length: > 0 } name ? name : ModText.Get("Cage");
}

/// <summary>
/// Reads which buildings can be a slave's workplace: a finished building of the player's faction with a mine, farm, research bench, refinery, crafting
/// bench or furnace (<c>BuildingFunction</c> 1, 3, 4, 10, 14), the machines a character operates.
/// </summary>
public static class Workplaces
{
    /// <summary>
    /// The functions a slave can work at.
    /// </summary>
    static readonly int[] Functions = [1, 3, 4, 10, 14];

    /// <summary>
    /// Whether a site can be a workplace now.
    /// </summary>
    public static bool Is(World world, GameDatabase data, string site) =>
        Stands(world, site) && Operable(data, world.Buildings.Find(site)!.Record);

    /// <summary>
    /// Whether a site stands as a workplace can: built, whole and of a faction a human plays.
    /// </summary>
    public static bool Stands(World world, string site) =>
        world.Buildings.Find(site) is { Complete: true, Destroyed: false, Ruined: false, Dismantling: false } b && Played.Faction(world, b.Owner);

    /// <summary>
    /// Whether a pen has a workplace that stands (<see cref="Stands"/>), so its slave is let out in its work hours; one without stays caged.
    /// </summary>
    public static bool Has(World world, Pen pen) => pen.AllWork.Any(w => Stands(world, w));

    /// <summary>
    /// Whether a building record has a function a character operates.
    /// </summary>
    public static bool Operable(GameDatabase data, string record) => data.Find(record) is { } building && building.GetReferences("functionality")
        .Any(r => data.Find(r.TargetStringId) is { } f && Functions.Contains(f.GetInt("function")));

    /// <summary>
    /// The skill a building's work trains and uses: the <c>stat used</c> of its first function a character operates, none without one.
    /// </summary>
    public static StatsEnumerated Skill(GameDatabase data, string record)
    {
        if (data.Find(record) is not { } building) return StatsEnumerated.None;

        var functions = building.GetReferences("functionality")
            .Select(r => data.Find(r.TargetStringId))
            .OfType<GameRecord>()
            .Where(f => Functions.Contains(f.GetInt("function")));
        return functions.Select(f => (StatsEnumerated)f.GetInt("stat used")).FirstOrDefault(s => s != StatsEnumerated.None);
    }

    /// <summary>
    /// The workplaces of <paramref name="faction"/> (-1: of any faction a human plays) within <paramref name="reach"/> of <paramref name="at"/>,
    /// nearest first.
    /// </summary>
    public static List<string> Near(World world, GameDatabase data, Vector3 at, float reach, int faction = -1) =>
        Within(world.Buildings.All
            .Where(b => (faction < 0 || b.Owner == faction) && Is(world, data, b.Id))
            .Select(b => (b.Id, b.Position)), at, reach);

    /// <summary>
    /// The <paramref name="sites"/> within <paramref name="reach"/> of <paramref name="at"/>, nearest first (then by id).
    /// </summary>
    public static List<string> Within(IEnumerable<(string Id, Vector3 At)> sites, Vector3 at, float reach) => [.. sites
        .Where(s => Vector3.Distance(s.At, at) <= reach)
        .OrderBy(s => Vector3.DistanceSquared(s.At, at))
        .ThenBy(s => s.Id, StringComparer.Ordinal)
        .Select(s => s.Id)];
}

/// <summary>
/// Reads the bodies left in the player's cages and poles, which the overseer takes out (docs/open-arms.md "Overseer desk").
/// </summary>
public static class Corpses
{
    /// <summary>
    /// The nearest cage or pole of <paramref name="faction"/> (-1: of any faction a human plays) within <paramref name="reach"/> of
    /// <paramref name="at"/> that holds a body, or null.
    /// </summary>
    public static Fixture? Near(World world, Vector3 at, float reach, int faction = -1) => Cages.Near(world, at, reach, faction)
        .Select(world.Fixtures.Find)
        .FirstOrDefault(f => f is not null && In(world, f) is not null);

    /// <summary>
    /// The dead character a cage or pole holds, or null.
    /// </summary>
    public static CharacterId? In(World world, Fixture cage)
    {
        var table = world.Characters;
        foreach (var who in cage.Occupants)
        {
            if (!table.TryResolveNext(who, out int slot)) continue;
            if (TakesOut(FixtureRegistry.Holds(table, cage, who), table.Cold(slot)?.Medical is { Dead: true })) return who;
        }

        return null;
    }

    /// <summary>
    /// Whether the overseer takes a cage's occupant out: one the cage still holds that is dead.
    /// </summary>
    public static bool TakesOut(bool held, bool dead) => held && dead;
}

/// <summary>
/// Reads the hungry captives in the player's cages and poles, prisoners and slaves alike, which the overseer feeds (docs/open-arms.md "Overseer
/// desk"). A pen's own slave goes by its pen's ration instead.
/// </summary>
public static class Captives
{
    /// <summary>
    /// The hunger a captive outside a pen's ration is fed below: 1.5 (150 on the character panel).
    /// </summary>
    public const float FeedBelow = 1.5f;

    /// <summary>
    /// The nearest cage or pole of <paramref name="faction"/> (-1: of any faction a human plays) within <paramref name="reach"/> of
    /// <paramref name="at"/> holding a hungry captive, or null. <paramref name="isPen"/> names the cages that are some desk's pens.
    /// </summary>
    public static Fixture? Near(World world, Vector3 at, float reach, Func<string, bool> isPen, int faction = -1) =>
        Cages.Near(world, at, reach, faction)
        .Select(world.Fixtures.Find)
        .FirstOrDefault(f => f is not null && In(world, f, isPen(f.Id)) is not null);

    /// <summary>
    /// The hungry captive a cage or pole holds, or null; in a pen, a slave of the player's is left to the pen's ration.
    /// </summary>
    public static CharacterId? In(World world, Fixture cage, bool pen)
    {
        var table = world.Characters;
        foreach (var who in cage.Occupants)
        {
            if (!table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { Medical: { } medical } c) continue;

            bool held = FixtureRegistry.Holds(table, cage, who) && table.Next[slot].Alive && !medical.Dead;
            bool rationed = pen && PenSight.IsPlayersSlave(world, c);
            if (Feeds(held, rationed, medical.Hunger, Food.Carries(c))) return who;
        }

        return null;
    }

    /// <summary>
    /// Whether the overseer feeds a cage's occupant: held there alive, not a pen's slave on its ration, hunger below <see cref="FeedBelow"/> and
    /// nothing to eat on it (a captive eats what it carries by itself).
    /// </summary>
    public static bool Feeds(bool held, bool rationed, float hunger, bool carriesFood) => held && !rationed && hunger < FeedBelow && !carriesFood;
}

/// <summary>
/// Reads which cages and poles a desk can take: the player's faction's within reach of the desk.
/// </summary>
public static class Cages
{
    /// <summary>
    /// The cages and poles of <paramref name="faction"/> (-1: of any faction a human plays) within <paramref name="reach"/> of <paramref name="at"/>,
    /// nearest first.
    /// </summary>
    public static List<string> Near(World world, Vector3 at, float reach, int faction = -1) => [.. world.Fixtures.CageSpots(world.Characters)
        .Where(c => (faction >= 0 ? c.Owner == faction : Played.Faction(world, c.Owner)) && Vector3.Distance(c.Position, at) <= reach)
        .OrderBy(c => Vector3.DistanceSquared(c.Position, at))
        .ThenBy(c => c.Id, StringComparer.Ordinal)
        .Select(c => c.Id)];
}
