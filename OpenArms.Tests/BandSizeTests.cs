using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using OpenArms.Warden;

namespace OpenArms.Tests;

/// <summary>
/// How big a raid leader's band comes (docs/open-arms.md "Raid leaders"): its own men, or its share of the outpost's fighters, up to its most.
/// </summary>
public sealed class BandSizeTests
{
    static readonly RaidLeader Moe = RaidLeaders.DustKingsServants;

    const int Host = 0, Bandits = 1, Guards = 2, Traders = 3;

    #region Size

    [Fact]
    public void Moes_band_is_him_Larry_Curly_and_six_recruits_before_the_squad_size_setting()
    {
        Assert.Equal(9, BandSize.Own(Moe, 1));
        Assert.Equal(12, BandSize.Own(Moe, 1.5f));
        Assert.Equal(6, BandSize.Own(Moe, 0.5f));
    }

    [Theory]
    [InlineData(0, 1f, 9)]
    [InlineData(10, 1f, 9)]
    [InlineData(46, 1f, 30)]
    [InlineData(100, 1f, 60)]
    [InlineData(400, 1f, 60)]
    [InlineData(4, 1.5f, 12)]
    [InlineData(46, 1.5f, 30)]
    [InlineData(100, 0.5f, 31)]
    public void It_brings_sixty_five_in_a_hundred_of_the_outposts_fighters_never_fewer_than_its_own_men_nor_more_than_sixty(int fighters,
        float squadMultiplier, int men) =>
        Assert.Equal(men, BandSize.Of(Moe, fighters, squadMultiplier));

    [Fact]
    public void A_band_that_doesnt_grow_is_left_to_its_template() =>
        Assert.Equal(0, BandSize.Of(RaidLeaders.DustPrince, 100, 1));

    #endregion

    #region Fighters

    [Fact]
    public void The_fighters_are_the_standing_people_within_the_edge_who_side_with_the_holder_against_the_raiders()
    {
        using var world = World();
        var relations = Relations();
        int town = world.Buildings.AddTown(Vector3.Zero, Host, "Jetsom").Number;
        float edge = world.Buildings.FindTown(town)!.Radius;

        Spawn(world, Host, new(100, 0, 100), player: true);
        Spawn(world, Host, new(edge - 10, 0, 0), player: true);
        Spawn(world, Guards, new(0, 0, 200));
        Spawn(world, Host, new(edge + 10, 0, 0), player: true);
        Spawn(world, Traders, new(50, 0, 0));
        Spawn(world, Bandits, new(60, 0, 0));
        Cold(world, Spawn(world, Host, new(70, 0, 0), player: true)).SlaveState = 1;
        Cold(world, Spawn(world, Host, new(80, 0, 0), player: true)).InSomething = Meitou.Simulation.Locks.HeldState.Imprisoned;
        var carrier = Spawn(world, Host, new(90, 0, 0), player: true);
        Cold(world, Spawn(world, Host, new(90, 0, 0), player: true)).CarriedBy = carrier;

        Assert.Equal(4, BandSize.Fighters(world, town, Host, Bandits, relations));
    }

    [Fact]
    public void An_outpost_that_is_gone_has_no_fighters()
    {
        using var world = World();

        Assert.Equal(0, BandSize.Fighters(world, 7, Host, Bandits, Relations()));
    }

    #endregion

    #region Helpers

    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        return world;
    }

    /// <summary>
    /// The holder, the raiders, guards who hate the raiders and like the holder, and traders who mind their own business.
    /// </summary>
    static FactionRelations Relations()
    {
        var relations = FactionRelations.Build([Faction("host"), Faction("bandits"), Faction("guards"), Faction("traders")]);
        relations.Set(Host, Bandits, -100);
        relations.Set(Guards, Bandits, -100);
        relations.Set(Guards, Host, 50);
        relations.Set(Traders, Bandits, 0);
        return relations;
    }

    static FactionData Faction(string id) => new() { Id = id, Name = id, Relations = new Dictionary<string, int>() };

    static readonly BodyPartTemplate Chest = new() { StringId = "101-t", Name = "Chest", Type = BodyPartType.Torso, Vital = true };

    static readonly RaceData Human = new() { StringId = "17-t", Name = "Greenlander", Anatomy = [new AnatomyEntry(Chest, 140, 100)] };

    static CharacterId Spawn(World world, int faction, Vector3 at, bool player = false) =>
        world.Characters.Spawn(new CharacterHot { Health = 100, Position = at, MaxSpeed = 40 },
            new CharacterCold
            {
                Name = "someone", Faction = faction, IsPlayer = player, Inventory = new Inventory(), Race = Human, Medical = MedicalState.Create(Human, 50),
            }, 0);

    static CharacterCold Cold(World world, CharacterId who)
    {
        world.Characters.TryResolveNext(who, out int slot);
        return world.Characters.Cold(slot)!;
    }

    #endregion
}
