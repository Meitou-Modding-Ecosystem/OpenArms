using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Carrying;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// The law enforcement mission (docs/open-arms.md "Missions"): which jails take the caravan's prisoners, and what handing one in does.
/// </summary>
public sealed class JailTests
{
    #region Which jails

    [Theory]
    [InlineData(Jails.Barracks, true)]
    [InlineData(Jails.PoliceStation, true)]
    [InlineData(0, false)]
    [InlineData(3, false)]
    [InlineData(10, false)]
    public void Only_police_stations_and_barracks_are_jails(int designation, bool jail) =>
        Assert.Equal(jail, Jails.IsJailDesignation(designation));

    [Fact]
    public void Only_a_real_faction_that_takes_bounties_and_is_neither_bandits_nor_slavers_keeps_the_law()
    {
        var relations = FactionRelations.Build(
        [
            Faction("police", FundamentalType.LawEnforcement),
            Faction("guild", FundamentalType.Trader, legal: "police"),
            Faction("bandits", FundamentalType.Bandit, legal: "police"),
            Faction("slavers", FundamentalType.Slaver, legal: "police"),
            Faction("ghosts", FundamentalType.LawEnforcement, notReal: true),
            Faction("drifters", FundamentalType.Civilian),
        ]);

        Assert.Equal([true, true, false, false, false, false], Enumerable.Range(0, 6).Select(f => Jails.Polices(relations, f)));
        Assert.False(Jails.Polices(relations, 9));
        Assert.False(Jails.Polices(relations, -1));
    }

    [Theory]
    [InlineData(0, 2, 0, false, true)]
    [InlineData(0, 2, -80, false, false)]
    [InlineData(0, 2, 0, true, false)]
    [InlineData(2, 2, 0, false, false)]
    [InlineData(1, 2, 0, false, false)]
    public void Prisoners_go_to_a_lawful_faction_not_hostile_to_the_player_and_not_after_the_overseer(int faction, int player, int relation,
        bool wanted, bool open)
    {
        var relations = FactionRelations.Build(
        [
            Faction("police", FundamentalType.LawEnforcement, ("player", relation)),
            Faction("drifters", FundamentalType.Civilian),
            Faction("player", FundamentalType.Civilian, ("police", relation)),
        ]);

        Assert.Equal(open, Jails.Open(relations, faction, player, wanted));
    }

    [Fact]
    public void A_towns_jail_squads_are_its_own_and_its_factions_residents_unless_it_overrides_them()
    {
        var faction = new FactionData { Id = "uc", Name = "United Cities", Residents = [new("police", 0, 0, 0), new("shop", 0, 0, 0)] };
        var town = new TownData { Id = "stoat", Name = "Stoat", Residents = [new("barracks", 0, 0, 0)], BarSquads = [new("shop", 0, 0, 0)] };

        Assert.Equal(["barracks", "shop", "police"], Jails.Squads(faction, town));
        Assert.Equal(["barracks", "shop"], Jails.Squads(faction, town with { ResidentsOverride = true }));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, true)]
    [InlineData(12, false)]
    public void A_prisoner_with_no_bounty_there_serves_a_hundred_hours_and_one_with_a_bounty_the_games_sentence(float sentence, bool hundred)
    {
        Assert.Equal(hundred, Jails.Sentences(sentence));
        Assert.Equal(100, Jails.PrisonHours);
    }

    #endregion

    #region Handing in

    [Fact]
    public void A_prisoner_handed_in_is_caged_freed_from_slavery_and_serves_a_hundred_hours_and_its_irons_go_to_the_overseer()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = 2;
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100 },
            new CharacterCold { Name = "Taban", Faction = 2, IsPlayer = true, Inventory = new Inventory() }, 0);
        var irons = new ItemInstance
        {
            Record = "irons", Section = "boots", Type = FcsRecordType.Armour, IsLocked = true, Lock = new LockState { Level = 10, Locked = true },
        };
        var bandit = new CharacterCold { Name = "Dust Bandit", Faction = 0, SlaveState = 1, SlaveOwner = 2, Inventory = new Inventory() };
        bandit.Inventory.Items.Add(irons);
        var prisoner = world.Characters.Spawn(new CharacterHot { Health = 100 }, bandit, 0);
        var cage = new Fixture { Id = "cell", Building = "police", Kind = FixtureKind.Cage, Owner = 0, Position = new Vector3(10, 0, 10) };
        world.Characters.TryResolveNext(overseer, out int slot);

        int paid = Jails.Jail(world, null, slot, prisoner, cage);

        Assert.Equal(0, paid);
        Assert.True(bandit.IsImprisoned);
        Assert.Equal("cell", bandit.InWhat);
        Assert.Equal((0, -1), (bandit.SlaveState, bandit.SlaveOwner));
        Assert.Equal(world.GameHours, bandit.SentenceStart);
        Assert.Equal(Jails.PrisonHours, bandit.SentenceLength);
        Assert.DoesNotContain(irons, bandit.Inventory.Items);
        Assert.Contains(irons, world.Characters.Cold(slot)!.Inventory!.Items);
        Assert.Equal(("main", false), (irons.Section, irons.Lock!.Locked));
    }

    [Fact]
    public void A_prisoner_on_the_overseers_shoulder_is_let_go_of_and_caged()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.AddSystem(new CarrySystem(GameConstants.Default, BodyOptions.Default));
        world.Player.Faction = 2;
        var taban = new CharacterCold { Name = "Taban", Faction = 2, IsPlayer = true };
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100 }, taban, 0);
        var samurai = new CharacterCold { Name = "Samurai Police", Faction = 0, SlaveState = 1, SlaveOwner = 2, CarriedBy = overseer };
        var prisoner = world.Characters.Spawn(new CharacterHot { Health = 100 }, samurai, 0);
        taban.Carrying = prisoner;
        var cage = new Fixture { Id = "cell", Building = "police", Kind = FixtureKind.Cage, Owner = 0, Position = new Vector3(10, 0, 10) };
        world.Characters.TryResolveNext(overseer, out int slot);

        Assert.Equal(0, Jails.Jail(world, null, slot, prisoner, cage));
        Assert.True(samurai.IsImprisoned);
        Assert.Equal((CharacterId.None, CharacterId.None), (samurai.CarriedBy, taban.Carrying));
    }

    [Fact]
    public void A_cage_already_taken_takes_nobody()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = 2;
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Taban", Faction = 2, IsPlayer = true }, 0);
        var first = new CharacterCold { Name = "First", Faction = 0, SlaveState = 1, SlaveOwner = 2 };
        var second = new CharacterCold { Name = "Second", Faction = 0, SlaveState = 1, SlaveOwner = 2 };
        var a = world.Characters.Spawn(new CharacterHot { Health = 100 }, first, 0);
        var b = world.Characters.Spawn(new CharacterHot { Health = 100 }, second, 0);
        var cage = new Fixture { Id = "cell", Building = "police", Kind = FixtureKind.Cage, Owner = 0 };
        world.Characters.TryResolveNext(overseer, out int slot);

        Assert.Equal(0, Jails.Jail(world, null, slot, a, cage));
        Assert.Equal(-1, Jails.Jail(world, null, slot, b, cage));
        Assert.False(second.IsImprisoned);
        Assert.Equal((1, 2), (second.SlaveState, second.SlaveOwner));
    }

    #endregion

    /// <summary>
    /// A faction of a fundamental type, with a legal system and relations by id.
    /// </summary>
    static FactionData Faction(string id, FundamentalType type, string? legal = null, bool notReal = false) =>
        new() { Id = id, Name = id, FundamentalType = type, LegalSystem = legal, NotReal = notReal };

    /// <summary>
    /// A faction of a fundamental type with its relations to others by id.
    /// </summary>
    static FactionData Faction(string id, FundamentalType type, params (string, int)[] relations) =>
        new() { Id = id, Name = id, FundamentalType = type, Relations = relations.ToDictionary(r => r.Item1, r => r.Item2) };
}
