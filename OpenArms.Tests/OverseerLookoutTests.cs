using System.Numerics;
using System.Reflection;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The overseers' own spot meters on slaves sneaking off (docs/open-arms.md "Rebellion", "Overseers' spot meters"): what the overseer faces, the
/// distance and the runaway's stealth decide whether and how fast it is spotted, as an NPC spots a sneaking player.
/// </summary>
public sealed class OverseerLookoutTests
{
    /// <summary>
    /// The host's faction, an NPC faction and another human's clan.
    /// </summary>
    const int Host = 2, Stranger = 0, Clan = 5;

    /// <summary>
    /// The seconds between two looks (the overseer system's 10 ticks at 30 a second).
    /// </summary>
    const float Look = 1f / 3;

    [Fact]
    public void A_meter_in_full_view_fills_in_the_games_spot_time()
    {
        // Straight ahead (v 1) the stealth term drops out: 0.5 s x lerp(alertness 0.4, 4, 1) = 1.4 s.
        Assert.Equal(1f, OverseerLookout.Filled(0, 1, 0.8f, 0.4f, 1.4f), 3);
    }

    [Fact]
    public void Stealth_slows_the_meter_off_centre_and_a_sleeper_fills_none()
    {
        float clumsy = OverseerLookout.Filled(0, 0.3f, 0.05f, 0.4f, 1);
        float sly = OverseerLookout.Filled(0, 0.3f, 0.9f, 0.4f, 1);

        Assert.True(sly < clumsy / 3, $"stealth 90 fills {sly} a second, stealth 5 {clumsy}");
        Assert.Equal(0.2f, OverseerLookout.Filled(0.2f, 1, 0.5f, 0, 10));
    }

    [Fact]
    public void A_meter_out_of_view_empties_over_260_seconds()
    {
        Assert.Equal(0.5f, OverseerLookout.Emptied(1, 130), 4);
    }

    [Fact]
    public void An_overseer_spots_a_runaway_sneaking_in_front_of_it_but_not_one_behind_it()
    {
        var world = World();
        var overseer = Overseer(world);
        var ahead = Runaway(world, new Vector3(0, 0, 200), stealth: 50);
        var behind = Runaway(world, new Vector3(0, 0, -200), stealth: 50);
        var lookout = new OverseerLookout();

        bool spottedAhead = Watch(world, lookout, overseer, ahead, seconds: 10);

        Assert.True(spottedAhead);
        Assert.False(lookout.Spotted(behind));
        Assert.Equal(0, lookout.Meter(overseer, behind));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(100, false)]
    public void At_100_m_only_a_clumsy_sneaker_is_in_view(float stealth, bool spotted)
    {
        var world = World();
        var overseer = Overseer(world);
        var runaway = Runaway(world, new Vector3(0, 0, 1000), stealth);

        Assert.Equal(spotted, Watch(world, new OverseerLookout(), overseer, runaway, seconds: 60));
    }

    [Fact]
    public void A_runaway_that_does_not_sneak_or_is_not_a_humans_is_not_watched()
    {
        var world = World();
        var overseer = Overseer(world);
        var walking = Runaway(world, new Vector3(0, 0, 100), stealth: 5, sneaks: false);
        var theirs = Runaway(world, new Vector3(10, 0, 100), stealth: 5, owner: Stranger);
        var lookout = new OverseerLookout();

        Watch(world, lookout, overseer, walking, seconds: 10);

        Assert.Equal(0, lookout.Meter(overseer, walking));
        Assert.Equal(0, lookout.Meter(overseer, theirs));
    }

    [Fact]
    public void An_overseer_watches_only_its_own_factions_runaways()
    {
        var world = World();
        var add = typeof(PlayerRoster).GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        add.Invoke(world.Players, [Clan]);
        var overseer = Overseer(world);
        var clans = Runaway(world, new Vector3(0, 0, 100), stealth: 5, owner: Clan);
        var lookout = new OverseerLookout();

        Assert.False(Watch(world, lookout, overseer, clans, seconds: 10));
        Assert.Equal(0, lookout.Meter(overseer, clans));
    }

    [Fact]
    public void A_sneaker_is_found_once_spotted_or_fighting()
    {
        var world = World();
        var runaway = Runaway(world, new Vector3(0, 0, 100), stealth: 50);
        world.Characters.TryResolveNext(runaway, out int slot);

        Assert.False(Sneaking.Found(world, slot, _ => false));
        Assert.False(Sneaking.Found(world, slot, null));
        Assert.True(Sneaking.Found(world, slot, who => who == runaway));

        world.Characters.Cold(slot)!.InCombat = true;
        Assert.True(Sneaking.Found(world, slot, null));
    }

    /// <summary>
    /// Looks every third of a second for <paramref name="seconds"/>; whether the runaway was spotted at any look.
    /// </summary>
    static bool Watch(World world, OverseerLookout lookout, CharacterId overseer, CharacterId runaway, float seconds)
    {
        bool spotted = false;
        for (float t = 0; t < seconds; t += Look)
        {
            lookout.Step(world, [overseer], Look);
            spotted |= lookout.Spotted(runaway);
        }

        return spotted;
    }

    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        return world;
    }

    /// <summary>
    /// A player character of the host's at the origin, facing +Z.
    /// </summary>
    static CharacterId Overseer(World world) => world.Characters.Spawn(new CharacterHot { Health = 100, Yaw = 0 },
        new CharacterCold { Name = "Taban", Faction = Host, IsPlayer = true, Inventory = new Inventory(), Medical = new MedicalState([]) }, 0);

    /// <summary>
    /// An NPC slave the game tags escaping, sneaking off at <paramref name="at"/>.
    /// </summary>
    static CharacterId Runaway(World world, Vector3 at, float stealth, bool sneaks = true, int owner = Host)
    {
        var stats = new CharacterStats();
        stats[StatsEnumerated.Stealth] = stealth;
        var cold = new CharacterCold
        {
            Name = "Runaway", Faction = Stranger, SlaveState = 2, SlaveOwner = owner, Stats = stats, Inventory = new Inventory(),
            Medical = new MedicalState([]), Orders = sneaks ? CharacterOrders.Sneak : 0,
        };
        return world.Characters.Spawn(new CharacterHot { Health = 100, Position = at }, cold, 0);
    }
}
