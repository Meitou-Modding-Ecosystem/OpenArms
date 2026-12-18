using System.Numerics;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// A shared game's clans (docs/open-arms.md "Multiplayer"): every faction a human plays counts as "the player's", not only the host's.
/// </summary>
public sealed class ClanTests
{
    /// <summary>
    /// The host's faction and a clan's.
    /// </summary>
    const int Host = 2, Clan = 5, Stranger = 0;

    [Fact]
    public void The_host_and_every_clan_play_and_no_one_else()
    {
        using var world = World();

        Assert.True(Played.Faction(world, Host));
        Assert.True(Played.Faction(world, Clan));
        Assert.False(Played.Faction(world, Stranger));
        Assert.False(Played.Faction(world, -1));
        Assert.Equal([Host, Clan], Played.All(world));
    }

    [Fact]
    public void A_clans_slave_and_its_prisoner_are_a_players_captives()
    {
        using var world = World();
        var cage = Cage(world, "cell", Clan);
        var slave = new CharacterCold { Name = "Slave", Faction = Stranger, SlaveState = 1, SlaveOwner = Clan };
        var prisoner = new CharacterCold { Name = "Prisoner", Faction = Stranger };
        world.Characters.Spawn(new CharacterHot { Health = 100 }, slave, 0);
        var held = world.Characters.Spawn(new CharacterHot { Health = 100 }, prisoner, 0);
        Assert.True(world.Fixtures.Imprison(world, held, cage));

        Assert.Equal(Bond.OwnedByPlayer, CaptiveSystem.BondOf(world, slave));
        Assert.Equal(Bond.HeldByPlayer, CaptiveSystem.BondOf(world, prisoner));
        Assert.True(CaptiveChecks.HeldNow(world, held));
    }

    [Fact]
    public void A_prisoner_in_a_cage_no_human_owns_is_nobodys_captive()
    {
        using var world = World();
        var cage = Cage(world, "cell", Stranger);
        var prisoner = new CharacterCold { Name = "Prisoner", Faction = Stranger };
        var held = world.Characters.Spawn(new CharacterHot { Health = 100 }, prisoner, 0);
        Assert.True(world.Fixtures.Imprison(world, held, cage));

        Assert.Null(CaptiveSystem.BondOf(world, prisoner));
    }

    [Fact]
    public void Money_goes_to_the_clan_that_earned_it()
    {
        using var world = World();
        world.Player.Money = 100;

        Played.Pay(world, Clan, 400);
        Played.Pay(world, Stranger, 400);

        Assert.Equal(100, world.Player.Money);
        Assert.Equal(400, Played.Money(world, Clan));
        Played.Pay(world, Host, 50);
        Assert.Equal(150, world.Player.Money);
    }

    [Fact]
    public void The_played_side_of_a_conversation_is_whichever_character_a_human_plays()
    {
        using var world = World();
        var clansman = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Clansman", Faction = Clan, IsPlayer = true }, 0);
        var slaver = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Slaver", Faction = Stranger }, 0);

        Assert.Equal(Clan, Played.SideOf(world, slaver, clansman));
        Assert.Equal(Clan, Played.SideOf(world, clansman, slaver));
        Assert.Equal(-1, Played.SideOf(world, slaver, slaver));
        Assert.Equal(Host, Played.Of(world, slaver));
    }

    /// <summary>
    /// A world the host plays at <see cref="Host"/> with a clan at <see cref="Clan"/> (the roster's clans are added by the server only, so the
    /// test reaches its internal member).
    /// </summary>
    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        var add = typeof(PlayerRoster).GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        add.Invoke(world.Players, [Clan]);
        return world;
    }

    /// <summary>
    /// A cage of <paramref name="owner"/> indexed in the world's fixtures (as a building's are when it loads).
    /// </summary>
    static Fixture Cage(World world, string id, int owner)
    {
        var cage = new Fixture { Id = id, Building = id + "-building", Kind = FixtureKind.Cage, Owner = owner, Position = new Vector3(10, 0, 10) };
        var index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FixtureRegistry.IndexBuilding is gone: update the test's cage setup.");
        index.Invoke(world.Fixtures, [cage.Building, new List<Fixture> { cage }]);
        return cage;
    }
}
