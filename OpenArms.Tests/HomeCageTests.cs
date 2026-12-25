using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Data.Gameplay.Ai;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using OpenArms.Network;
using OpenArms.Overseeing;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Put back in cage (docs/open-arms.md "Put back in cage"): any character of the player's puts a slave out of its cage back in exactly the cage that
/// owns it.
/// </summary>
public sealed class HomeCageTests
{
    const int Host = 2, Clan = 5, Stranger = 0;

    [Fact]
    public void A_slave_out_of_its_cage_has_its_own_cage_and_one_inside_none()
    {
        using var world = World();
        var (board, cage) = Board(world);
        var slave = Slave(world, board, Host);

        var home = Assert.Single(HomeCages.Of(world, new GameDatabase(), board));
        Assert.Equal(slave, home.Key);
        Assert.Equal(new HomeCage("cell", "Cage", true), home.Value);

        Assert.True(world.Fixtures.Imprison(world, slave, cage));
        Assert.Empty(HomeCages.Of(world, new GameDatabase(), board));
    }

    [Fact]
    public void A_cage_someone_else_sits_in_is_not_free_and_takes_no_order()
    {
        using var world = World();
        var (board, cage) = Board(world);
        var slave = Slave(world, board, Host);
        var other = Spawn(world, "Other", Stranger, player: false);
        Assert.True(world.Fixtures.Imprison(world, other, cage));
        var carrier = Spawn(world, "Taban", Host, player: true);

        Assert.False(HomeCages.Of(world, new GameDatabase(), board)[slave].Free);
        Assert.False(HomeCages.Return(world, board, new ReturnToCageCommand([carrier], slave) { Tick = 1 }));
    }

    [Fact]
    public void A_slave_on_loan_or_without_a_pen_has_no_row()
    {
        using var world = World();
        var (board, _) = Board(world);
        var slave = Slave(world, board, Host);
        board.AllPens.Single().LoanUntil = world.GameHours + 72;

        Assert.Empty(HomeCages.Of(world, new GameDatabase(), board));

        var stray = Spawn(world, "Stray", Stranger, player: false);
        FixtureRegistry.Enslave(world, Cold(world, stray), Host);
        Assert.False(HomeCages.Return(world, board, new ReturnToCageCommand([Spawn(world, "Taban", Host, player: true)], stray) { Tick = 1 }));
        Assert.DoesNotContain(slave, HomeCages.Of(world, new GameDatabase(), board).Keys);
    }

    [Theory]
    [InlineData(1, false, true)]
    [InlineData(1, true, true)]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    [InlineData(0, true, false)]
    public void A_slave_is_put_back_and_a_runaway_only_once_down(int state, bool down, bool returns) =>
        Assert.Equal(returns, HomeCages.Returns(state, down));

    [Fact]
    public void A_runaway_on_its_feet_has_no_row()
    {
        using var world = World();
        var (board, _) = Board(world);
        Cold(world, Slave(world, board, Host)).SlaveState = 2;

        Assert.Empty(HomeCages.Of(world, new GameDatabase(), board));
    }

    [Fact]
    public void Nobody_selected_who_can_carry_gives_no_order()
    {
        using var world = World();
        var (board, _) = Board(world);
        var slave = Slave(world, board, Host);
        var npc = Spawn(world, "Guard", Host, player: false);
        var raceless = Spawn(world, "Taban", Host, player: true);

        Assert.False(HomeCages.Return(world, board, new ReturnToCageCommand([npc, raceless], slave) { Tick = 1 }));
        Assert.Null(Cold(world, raceless).OrderQueue.Front);
        Assert.Null(Cold(world, npc).OrderQueue.Front);
    }

    [Fact]
    public void A_joined_player_puts_back_only_their_own_slave()
    {
        using var world = World();
        int seat = Seat(world);
        var (board, _) = Board(world);
        var slave = Slave(world, board, Host);
        var clans = Spawn(world, "Clan's", Clan, player: true);

        Assert.False(HomeCages.Return(world, board, new ReturnToCageCommand([clans], slave) { Tick = 1, Seat = seat }));
    }

    [Fact]
    public void A_slave_now_another_clans_has_no_home_in_the_old_owners_cage()
    {
        using var world = World();
        int seat = Seat(world);
        var (board, _) = Board(world);
        var slave = Slave(world, board, Clan);
        var clans = Spawn(world, "Clan's", Clan, player: true, at: new Vector3(5, 0, 5));

        Assert.Empty(HomeCages.Of(world, new GameDatabase(), board));
        Assert.False(HomeCages.Return(world, board, new ReturnToCageCommand([clans], slave) { Tick = 1, Seat = seat }));
    }

    [Fact]
    public void The_row_shows_on_a_slave_with_a_home_greyed_while_its_cage_is_taken()
    {
        var slave = new CharacterId(4, 1);
        var view = new OpenArmsView
        {
            Homes = new Dictionary<CharacterId, HomeCage> { [slave] = new("cell", "Iron cage", true), [new CharacterId(5, 1)] = new("pole", "Pole", false) },
        };
        var sent = new List<SimCommand>();
        CharacterId[] selected = [new(1, 1)];

        var row = DeskUi.ReturnRow(view, Character(slave), selected, sent.Add, 7)!;
        Assert.Equal("Put Back in Cage (Iron cage)", row.Caption);
        Assert.False(row.Unavailable);
        row.Choose();
        Assert.Equal(new ReturnToCageCommand(selected, slave) { Tick = 7 }, Assert.Single(sent), new CommandComparer());

        bool shift = false;
        var held = DeskUi.ReturnRow(view, Character(slave), selected, sent.Add, 7, () => shift)!;
        shift = true;
        held.Choose();
        Assert.True(((ReturnToCageCommand)sent[^1]).Shift);

        Assert.True(DeskUi.ReturnRow(view, Character(new CharacterId(5, 1)), selected, sent.Add, 7)!.Unavailable);
        Assert.Null(DeskUi.ReturnRow(view, Character(new CharacterId(6, 1)), selected, sent.Add, 7));
        Assert.Null(DeskUi.ReturnRow(view, Character(slave), [slave], sent.Add, 7));
    }

    #region Helpers

    sealed class CommandComparer : IEqualityComparer<SimCommand>
    {
        public bool Equals(SimCommand? x, SimCommand? y) =>
            x is ReturnToCageCommand a && y is ReturnToCageCommand b && a.Slave == b.Slave && a.Shift == b.Shift && a.Characters.SequenceEqual(b.Characters) && a.Tick == b.Tick;

        public int GetHashCode(SimCommand obj) => 0;
    }

    static UiMenuTarget Character(CharacterId id) =>
        new(UiMenuTargetKind.Character, "", default) { Character = new CharacterSnapshot(id, null, default, 0, []) };

    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        var add = typeof(PlayerRoster).GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        add.Invoke(world.Players, [Clan]);
        return world;
    }

    static int Seat(World world)
    {
        var roster = typeof(PlayerRoster);
        var clan = world.Players.Of(Clan)!;
        var addSeat = roster.GetMethod("AddSeat", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PlayerFaction)])
            ?? throw new InvalidOperationException("PlayerRoster.AddSeat(PlayerFaction) is gone: update the test's seat setup.");
        return ((PlayerSeat)addSeat.Invoke(world.Players, [clan])!).Id;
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

    static CharacterId Slave(World world, OverseerBoard board, int owner)
    {
        var slave = Spawn(world, "Slave", Stranger, player: false);
        FixtureRegistry.Enslave(world, Cold(world, slave), owner);
        board.AllPens.Single().Slave = world.LastingIds.GetOrGive(slave).Value;
        return slave;
    }

    static CharacterId Spawn(World world, string name, int faction, bool player, Vector3 at = default) =>
        world.Characters.Spawn(new CharacterHot { Health = 100, Position = at },
            new CharacterCold { Name = name, Faction = faction, IsPlayer = player, Inventory = new Inventory(), Medical = new MedicalState([]) }, 0);

    static CharacterCold Cold(World world, CharacterId who)
    {
        world.Characters.TryResolveNext(who, out int slot);
        return world.Characters.Cold(slot)!;
    }

    #endregion
}
