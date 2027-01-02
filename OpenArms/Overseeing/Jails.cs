using System.Numerics;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// The jails a law enforcement overseer hands its caravan's prisoners in at (docs/open-arms.md "Missions"): the cages of a police station or
/// barracks of a faction that is not hostile to the player's and takes bounties. A prisoner with that faction's bounty earns it, as the game pays for
/// putting a wanted captive in that faction's cage; one without serves <see cref="PrisonHours"/> there, unpaid.
/// </summary>
public sealed class Jails
{
    #region Rules

    /// <summary>
    /// The building designations of a jail (the editor's BuildingDesignation, the residents' template's <c>building designation</c>): barracks
    /// (the gate guards, garrisons and town guards) and police stations.
    /// </summary>
    public const int Barracks = 2, PoliceStation = 7;

    /// <summary>
    /// How long a prisoner with no bounty from the jail's faction stays in, in game hours.
    /// </summary>
    public const float PrisonHours = 100;

    /// <summary>
    /// How near the jail's cage, on the ground, the overseer must be to hand its prisoners in: 30 m, so a cell on an upper floor of a police
    /// tower counts.
    /// </summary>
    public const float Reach = 300;

    /// <summary>
    /// How near the overseer a prisoner of its caravan must be to be handed in: 50 m, as for a sale or a loan.
    /// </summary>
    public const float HandReach = 500;

    /// <summary>
    /// How far from the cage the overseer walked to the jail's other cells may stand: 60 m, the same compound.
    /// </summary>
    public const float CellReach = 600;

    /// <summary>
    /// Whether a building of this designation is a jail.
    /// </summary>
    public static bool IsJailDesignation(int designation) => designation is Barracks or PoliceStation;

    /// <summary>
    /// Whether a faction keeps the law: a real faction, no bandits and no slavers, that books bounties itself or under its <c>legal system</c>
    /// (MeitouClient <c>CrimeFactions.BookingKey</c>), so a bounty can be handed in to it.
    /// </summary>
    public static bool Polices(FactionRelations relations, int faction)
    {
        if (!relations.Contains(faction)) return false;

        var data = relations.Factions[faction];
        if (data.NotReal || data.FundamentalType is FundamentalType.Bandit or FundamentalType.Slaver) return false;

        return CrimeFactions.BookingKey(relations, faction) >= 0;
    }

    /// <summary>
    /// Whether the overseer may hand prisoners in to <paramref name="faction"/>: not the player's, not hostile to it, keeping the law, and not
    /// after the overseer for a bounty of its own (<paramref name="wanted"/>), who would be locked up beside them.
    /// </summary>
    public static bool Open(FactionRelations relations, int faction, int player, bool wanted) =>
        !wanted && DealerTowns.Open(faction, player, relations.IsHostile) && Polices(relations, faction);

    /// <summary>
    /// Whether a prisoner caged with no bounty from the jail's faction (no sentence, <paramref name="sentence"/> 0) gets
    /// <see cref="PrisonHours"/>; one with a bounty keeps the game's sentence.
    /// </summary>
    public static bool Sentences(float sentence) => sentence <= 0;

    #endregion

    #region Cages

    /// <summary>
    /// Whether a cage is a jail's: a cage in a police station or barracks (its building record's designation, which a housed squad gives it) of a
    /// faction the overseer may hand prisoners in to.
    /// </summary>
    public static bool IsJail(World world, FactionRelations relations, Fixture cage, CharacterCold? overseer)
    {
        if (cage.Kind != FixtureKind.Cage || cage.Owner < 0) return false;
        if (world.Fixtures.RecordOf(cage.Building) is not { } record || !IsJailDesignation(record.Designation)) return false;

        int side = overseer is not null && Played.Faction(world, overseer.Faction) ? overseer.Faction : world.Player.Faction;
        return Open(relations, cage.Owner, side, Wanted(world, overseer, cage.Owner));
    }

    /// <summary>
    /// Whether the faction has a bounty on the overseer.
    /// </summary>
    static bool Wanted(World world, CharacterCold? overseer, int faction) =>
        overseer is not null && world.SystemOf<CrimeSystem>() is { } law && law.IsWantedBy(overseer, faction);

    /// <summary>
    /// The free jail cage nearest to <paramref name="from"/>; null with none in the world.
    /// </summary>
    public static Fixture? Nearest(World world, FactionRelations relations, Vector3 from, CharacterCold? overseer) => world.Fixtures.All
        .Where(f => FixtureRegistry.IsFree(world.Characters, f) && IsJail(world, relations, f, overseer))
        .OrderBy(f => Vector3.Distance(f.Position, from))
        .FirstOrDefault();

    /// <summary>
    /// The free cells of the jail <paramref name="first"/> belongs to: it first, then the free jail cages of its faction within
    /// <see cref="CellReach"/> of it, nearest first.
    /// </summary>
    static List<Fixture> Cells(World world, FactionRelations relations, Fixture first, CharacterCold? overseer) => world.Fixtures.All
        .Where(f => f.Owner == first.Owner && Vector3.Distance(f.Position, first.Position) <= CellReach)
        .Where(f => FixtureRegistry.IsFree(world.Characters, f) && IsJail(world, relations, f, overseer))
        .OrderBy(f => f == first ? -1 : Vector3.Distance(f.Position, first.Position))
        .ToList();

    #endregion

    #region Handing in

    /// <summary>
    /// Hands the overseer's prisoners in at the jail of <paramref name="first"/>, one to each free cell (<see cref="Jail"/>), while cells last.
    /// Answers how many went in and the bounties paid for them.
    /// </summary>
    public static (int Jailed, int Paid) HandOver(World world, PopulationData? pop, FactionRelations relations, int overseer, Fixture first,
        IEnumerable<CharacterId> prisoners)
    {
        var cold = world.Characters.Cold(overseer);
        var cells = new Queue<Fixture>(Cells(world, relations, first, cold));
        var from = world.Characters.Next[overseer].Position;
        int jailed = 0, paid = 0;
        foreach (var prisoner in prisoners)
        {
            if (cells.Count == 0) break;
            if (!Near(world, prisoner, from)) continue;

            int bounty = Jail(world, pop, overseer, prisoner, cells.Peek());
            if (bounty < 0) continue;

            cells.Dequeue();
            jailed++;
            paid += bounty;
        }

        if (cold is not null) Prisoners.Earnings.Add(world, cold.Faction, Prisoners.Income.Bounty, paid);
        return (jailed, paid);
    }

    /// <summary>
    /// Whether a prisoner stands alive within <see cref="HandReach"/> of <paramref name="from"/>.
    /// </summary>
    static bool Near(World world, CharacterId prisoner, Vector3 from) =>
        world.Characters.TryResolveNext(prisoner, out int slot) && world.Characters.Next[slot].Alive
        && Vector3.Distance(world.Characters.Next[slot].Position, from) <= HandReach;

    /// <summary>
    /// Hands one prisoner in: let go of when carried (<see cref="SlaveCarry.Free"/>), the game cages it (MeitouClient <c>FixtureRegistry.Imprison</c>, which sentences a prisoner with the cage owner's
    /// bounty), it is nobody's slave any more, its irons come off into the overseer's pack (left on, unlocked, when the pack is full), the bounty is
    /// claimed as the game claims one put in that faction's cage (<c>ArrestSystem.Claim</c>), and one with no bounty serves
    /// <see cref="PrisonHours"/>. Answers the bounty paid, or -1 when the cage took nobody.
    /// </summary>
    public static int Jail(World world, PopulationData? pop, int overseer, CharacterId prisoner, Fixture cage)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(prisoner, out int slot) || table.Cold(slot) is not { } c) return -1;

        float prisonTime = pop?.Bodies.Constants.PrisonTime ?? 1;
        double points = Strength.CharacterScore.Value(c);
        int faction = c.Faction;
        SlaveCarry.Free(world, c);
        if (!world.Fixtures.Imprison(world, prisoner, cage, prisonTime, table.IdOf(overseer))) return -1;

        if (table.Cold(overseer) is { } handler) Warden.WardenNotes.Add(world, handler.Faction, faction, points);
        FixtureRegistry.ClearSlave(world, c);
        if (table.Cold(overseer) is { } worker) Shackling.TakeOff(pop, worker, c);

        int bounty = world.SystemOf<ArrestSystem>()?.Claim(world, overseer, prisoner, cage) ?? 0;
        if (Sentences(c.SentenceLength))
        {
            c.SentenceStart = world.GameHours;
            c.SentenceLength = PrisonHours;
        }

        return bounty;
    }

    #endregion

    #region Towns

    /// <summary>
    /// Whether a town keeps a jail, by town record.
    /// </summary>
    readonly Dictionary<string, bool> _keeps = [];

    /// <summary>
    /// The placed towns a trip walks to when no jail is loaded near enough: a town of a faction the overseer may hand prisoners in to, whose people
    /// (<see cref="Squads"/>) include a police station's or barracks' squad.
    /// </summary>
    public List<DealerTown> Of(GameDatabase data, PopulationData pop, int player, Func<int, bool> wanted)
    {
        var towns = new List<DealerTown>();
        foreach (var site in pop.Sites)
        {
            int faction = pop.FactionOfSite(site.Index);
            if (!Open(pop.Relations, faction, player, wanted(faction)) || !Keeps(data, pop.Relations.Factions[faction], site.Town)) continue;

            towns.Add(new DealerTown(site.Town.ShownName(), site.Position, Math.Max(DealerTowns.MinReach, site.Town.Radius), DealerTowns.KeyOf(site)));
        }

        return towns;
    }

    /// <summary>
    /// Whether some squad of the town lives in a jail, remembered per town.
    /// </summary>
    bool Keeps(GameDatabase data, FactionData faction, TownData town)
    {
        if (_keeps.TryGetValue(town.Id, out bool known)) return known;

        bool keeps = Squads(faction, town)
            .Select(data.Find)
            .OfType<GameRecord>()
            .Any(r => IsJailDesignation(SquadTemplate.From(r).BuildingDesignation));
        return _keeps[town.Id] = keeps;
    }

    /// <summary>
    /// The squads a town houses (<see cref="DealerTowns.Squads"/>), with its faction's <c>residents</c> unless the town's <c>residents
    /// override</c> is set: the faction's police and guards live there.
    /// </summary>
    public static IEnumerable<string> Squads(FactionData faction, TownData town)
    {
        var own = DealerTowns.Squads(town);
        return town.ResidentsOverride ? own : own.Concat(faction.Residents.Select(l => l.Id)).Distinct(StringComparer.Ordinal);
    }

    #endregion
}
