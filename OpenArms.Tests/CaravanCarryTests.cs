using Meitou.Simulation.Player;
using System.Numerics;
using System.Reflection;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Production;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// The caravan on the road (docs/open-arms.md "Caravan pace", "Caravan guards", "Slaves who can't walk"): the overseer walks at its slowest slave's
/// pace, guards carry the downed slaves the overseer can't, and a slave missing a leg is never rented and is carried home into its cage.
/// </summary>
public sealed class CaravanCarryTests
{
    const int Host = 2, Stranger = 0;

    #region Pace

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(50f, 1f)]
    [InlineData(100f, 0.875f)]
    [InlineData(150f, 0.75f)]
    [InlineData(400f, 0.75f)]
    public void The_overseer_keeps_a_near_slaves_pace_and_slows_to_three_quarters_of_it_for_one_behind(float away, float share) =>
        Assert.Equal(share, CaravanPace.Behind(away), 3);

    [Fact]
    public void The_overseer_stops_slowing_where_it_would_stop_to_wait() => Assert.Equal(Missions.WaitDistance, CaravanPace.Far);

    [Theory]
    [InlineData(40f, null, 40f)]
    [InlineData(40f, 25f, 25f)]
    [InlineData(40f, 60f, 40f)]
    public void A_slaves_pace_is_its_top_speed_or_another_mods_cap_on_it(float top, float? cap, float pace) =>
        Assert.Equal(pace, CaravanPace.PaceOf(top, cap));

    [Fact]
    public void The_slowest_slave_sets_the_pace_and_no_slave_sets_none()
    {
        Assert.Null(CaravanPace.Slowest([]));
        Assert.Equal(30f, CaravanPace.Slowest([(40f, 0f), (30f, 10f), (50f, 20f)]));
        Assert.Equal(30f, CaravanPace.Slowest([(40f, 150f), (35f, 0f)]));
    }

    [Fact]
    public void A_leading_overseer_is_capped_at_its_slowest_slave_on_foot_and_freed_once_it_stops_leading()
    {
        using var world = World();
        var overseer = Spawn(world, "Taban", Host, player: true, speed: 60);
        var slow = Spawn(world, "Slow", Stranger, player: false, speed: 30, at: new Vector3(20, 0, 0));
        var quick = Spawn(world, "Quick", Stranger, player: false, speed: 50, at: new Vector3(10, 0, 0));
        var carried = Spawn(world, "Carried", Stranger, player: false, speed: 5);
        Cold(world, carried).CarriedBy = overseer;
        var pace = new CaravanPace();

        pace.Apply(world, [(overseer, [slow, quick, carried])]);
        Assert.Equal(30f, Cold(world, overseer).SpeedCaps.Lowest);

        pace.Apply(world, []);
        Assert.Null(Cold(world, overseer).SpeedCaps.Lowest);
    }

    [Fact]
    public void An_overseer_with_no_slave_walking_keeps_its_own_pace()
    {
        using var world = World();
        var overseer = Spawn(world, "Taban", Host, player: true, speed: 60);
        var carried = Spawn(world, "Carried", Stranger, player: false, speed: 5);
        Cold(world, carried).CarriedBy = overseer;

        new CaravanPace().Apply(world, [(overseer, [carried])]);
        Assert.Null(Cold(world, overseer).SpeedCaps.Lowest);
    }

    #endregion

    #region Guards

    [Theory]
    [InlineData(false, null, true)]
    [InlineData(true, null, false)]
    [InlineData(true, 7, true)]
    [InlineData(true, 3, false)]
    public void A_guard_takes_a_downed_slave_only_while_the_overseer_carries_another_or_cant_carry(bool overseerCarries, int? carrying, bool takes)
    {
        CharacterId? carry = carrying is { } n ? new CharacterId(n, 1) : null;

        Assert.Equal(takes, GuardCarry.Takes(overseerCarries, carry, new CharacterId(3, 1)));
    }

    [Fact]
    public void A_desks_guards_are_found_by_their_job_there_whatever_they_do()
    {
        using var world = World();
        var guard = Spawn(world, "Guard", Host, player: true);
        var other = Spawn(world, "Other desk", Host, player: true);
        var cook = Spawn(world, "Cook", Host, player: true);
        Cold(world, guard).Jobs.Add(new PermaJob(GuardJob.Type, "desk"));
        Cold(world, other).Jobs.Add(new PermaJob(GuardJob.Type, "desk 2"));
        Cold(world, cook).Jobs.Add(new PermaJob(OverseerJob.Type, "desk"));

        Assert.Equal([guard], GuardJob.At(world, "desk"));
    }

    [Fact]
    public void Who_follows_or_bodyguards_the_overseer_guards_its_caravan()
    {
        using var world = World();
        var boss = Spawn(world, "Boss", Host, player: true);
        var follower = Spawn(world, "Follower", Host, player: true);
        var bodyguard = Spawn(world, "Bodyguard", Host, player: true);
        var stranger = Spawn(world, "Stranger", Stranger, player: false);
        var slave = Spawn(world, "Slave", Host, player: true);
        var idle = Spawn(world, "Idle", Host, player: true);
        Cold(world, follower).FollowOrder = boss;
        Cold(world, bodyguard).Jobs.Add(PermaJob.OfCharacter(TaskType.Bodyguard, boss));
        Cold(world, stranger).FollowOrder = boss;
        Cold(world, slave).FollowOrder = boss;
        Cold(world, slave).SlaveState = 1;
        Cold(world, boss).FollowOrder = boss;

        Assert.Equal([follower, bodyguard], GuardJob.Followers(world, boss));
        Assert.Empty(GuardJob.Followers(world, idle));
    }

    [Fact]
    public void The_log_says_why_a_pick_up_order_cant_run()
    {
        Assert.Equal("Blocked: I can't carry anyone with this arm.", SlaveCarry.Why(OrderCheck.Blocked("I can't carry anyone with this arm.")));
        Assert.Equal("Gone", SlaveCarry.Why(OrderCheck.Gone));
    }

    [Fact]
    public void A_guard_with_no_downed_slave_to_take_carries_nobody()
    {
        using var world = World();
        var overseer = Spawn(world, "Taban", Host, player: true);
        var guard = Spawn(world, "Guard", Host, player: true);
        var walking = Spawn(world, "Walking", Stranger, player: false);
        var carry = new GuardCarry();

        carry.Step(world, new OverseerBoard(), [new TripOut("desk", overseer, [walking], new Trip(TripLeg.Going, 0))], _ => [guard]);

        Assert.Empty(carry.Carries);
        Assert.False(carry.Takes(walking));
    }

    #endregion

    #region Legs

    [Theory]
    [InlineData(Mission.Market, false, true)]
    [InlineData(Mission.Market, true, true)]
    [InlineData(Mission.LawEnforcement, true, true)]
    [InlineData(Mission.Rent, false, true)]
    [InlineData(Mission.Rent, true, false)]
    [InlineData(Mission.MineIron, true, false)]
    public void A_slave_missing_a_leg_is_carried_to_a_sale_or_a_jail_but_never_to_be_rented(Mission mission, bool missingLeg, bool carries) =>
        Assert.Equal(carries, Cripples.Carries(mission, missingLeg));

    [Fact]
    public void A_slave_missing_a_leg_is_never_lent()
    {
        var whole = new CharacterCold { Medical = MedicalState.Create(Human, 50) };
        var legless = new CharacterCold { Medical = MedicalState.Create(Human, 50) };
        legless.Medical.Parts.First(p => p.IsLeg).Limb = LimbState.Stump;

        Assert.True(Loans.Lendable(whole));
        Assert.False(Loans.Lendable(legless));
        Assert.True(Loans.Lendable(new CharacterCold()));
    }

    [Fact]
    public void A_slave_missing_a_leg_is_carried_home_into_its_own_cage_and_one_with_both_legs_is_put_down()
    {
        using var world = World();
        var (board, _) = Board(world);
        var overseer = Spawn(world, "Taban", Host, player: true);
        var slave = Spawn(world, "Slave", Stranger, player: false);
        FixtureRegistry.Enslave(world, Cold(world, slave), Host);
        board.AllPens.Single().Slave = world.LastingIds.GetOrGive(slave).Value;
        var desk = board.Desks.Values.Single();
        var stranger = Spawn(world, "Stranger", Stranger, player: false);
        Cold(world, stranger).Medical!.Parts.First(p => p.IsLeg).Limb = LimbState.Stump;

        Assert.Null(SlaveCarry.HomeCageOf(world, desk, slave));
        Assert.False(SlaveCarry.Cage(world, desk, overseer, slave));
        Assert.Null(Cold(world, overseer).OrderQueue.Front);

        Cold(world, slave).Medical!.Parts.First(p => p.IsLeg).Limb = LimbState.Crushed;
        Assert.True(Cripples.Legless(world, slave));
        Assert.Equal("cell", SlaveCarry.HomeCageOf(world, desk, slave));
        Assert.Null(SlaveCarry.HomeCageOf(world, desk, stranger));
    }

    #endregion

    #region Helpers

    static readonly BodyPartTemplate Chest = new() { StringId = "101-t", Name = "Chest", Type = BodyPartType.Torso, Vital = true };

    static readonly BodyPartTemplate Leg = new() { StringId = "30-t", Name = "Leg", Type = BodyPartType.Leg, Severance = true, CollapsePart = 32 };

    static readonly BodyPartTemplate Arm = new() { StringId = "28-t", Name = "Arm", Type = BodyPartType.Arm, Severance = true };

    /// <summary>
    /// A race with a chest, two arms and two legs.
    /// </summary>
    static readonly RaceData Human = new()
    {
        StringId = "17-t", Name = "Greenlander",
        Anatomy = [new AnatomyEntry(Chest, 140, 100), new AnatomyEntry(Arm, 80, 100), new AnatomyEntry(Arm, 80, 100),
            new AnatomyEntry(Leg, 80, 100), new AnatomyEntry(Leg, 80, 100)],
    };

    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        return world;
    }

    static (OverseerBoard Board, Fixture Cage) Board(World world)
    {
        var cage = new Fixture
        {
            Id = "cell", Building = "cell-building", Kind = FixtureKind.Cage, Owner = Host, Position = new Vector3(10, 0, 10),
            Lock = new LockState { Level = 50, Locked = true },
        };
        var index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FixtureRegistry.IndexBuilding is gone: update the test's cage setup.");
        index.Invoke(world.Fixtures, [cage.Building, new List<Fixture> { cage }]);
        var board = new OverseerBoard();
        Assert.True(board.AddPen("desk", "cell"));
        return (board, cage);
    }

    static CharacterId Spawn(World world, string name, int faction, bool player, float speed = 40, Vector3 at = default) =>
        world.Characters.Spawn(new CharacterHot { Health = 100, Position = at, MaxSpeed = speed },
            new CharacterCold
            {
                Name = name, Faction = faction, IsPlayer = player, Inventory = new Inventory(), Race = Human, Medical = MedicalState.Create(Human, 50),
            }, 0);

    static CharacterCold Cold(World world, CharacterId who)
    {
        world.Characters.TryResolveNext(who, out int slot);
        return world.Characters.Cold(slot)!;
    }

    #endregion
}
