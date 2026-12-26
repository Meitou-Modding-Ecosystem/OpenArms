using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using OpenArms.Overseeing;
using OpenArms.Slavery;
using OpenArms.Strength;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Where the strength check shows (docs/open-arms.md "Strength"): a desk's tiles and the Prisoners window show each captive's points and refusal
/// chance, and the faction's fighters, measured only while a cage holds a captive.
/// </summary>
public sealed class StrengthDisplayTests
{
    const int Host = 2, Stranger = 0;

    static readonly StrengthSettings On = new(100, Measure.BestFive);

    #region Desk views

    [Fact]
    public void A_caged_captive_shows_its_points_and_refusal_and_the_desk_its_faction_s_fighters()
    {
        using var world = World();
        var board = Board(world, out var cage);
        var prisoner = Spawn(world, "Lark", Stranger, 40);
        Assert.True(world.Fixtures.Imprison(world, prisoner, cage));
        Spawn(world, "Taban", Host, 30);
        Spawn(world, "Ruka", Host, 20);
        var ledger = Ledger(world, prisoner);
        var look = new StrengthLook(new FactionStrength(), On);

        var desk = DeskViews.Of(world, new GameDatabase(), board, ledger, strength: look)["desk"];

        var captive = Cold(world, prisoner);
        var strength = Assert.Single(desk.Pens).Strength!;
        var fighters = FactionStrength.Measure(world, Host);
        Assert.Equal(CharacterScore.Value(captive), strength.Points, 1e-9);
        Assert.Equal(On.RefusalChance(strength.Points, fighters), strength.Refusal!.Value, 1e-9);
        Assert.True(strength.Refusal > 50);
        Assert.Equal(fighters, desk.Fighters);
        Assert.Equal(2, desk.Fighters!.Fighters);
    }

    [Fact]
    public void With_the_check_off_a_captive_shows_only_its_points()
    {
        using var world = World();
        var board = Board(world, out var cage);
        var prisoner = Spawn(world, "Lark", Stranger, 40);
        Assert.True(world.Fixtures.Imprison(world, prisoner, cage));
        var look = new StrengthLook(new FactionStrength(), StrengthSettings.Off);

        var desk = DeskViews.Of(world, new GameDatabase(), board, Ledger(world, prisoner), strength: look)["desk"];

        var strength = Assert.Single(desk.Pens).Strength!;
        Assert.Null(strength.Refusal);
        Assert.NotNull(desk.Fighters);
    }

    [Fact]
    public void An_empty_cage_measures_nothing_and_no_look_shows_no_strength()
    {
        using var world = World();
        var board = Board(world, out var cage);
        Spawn(world, "Taban", Host, 30);

        var empty = DeskViews.Of(world, new GameDatabase(), board, new CaptiveLedger(), strength: new StrengthLook(new FactionStrength(), On))["desk"];
        Assert.Null(Assert.Single(empty.Pens).Strength);
        Assert.Null(empty.Fighters);

        var prisoner = Spawn(world, "Lark", Stranger, 40);
        Assert.True(world.Fixtures.Imprison(world, prisoner, cage));
        var unmeasured = DeskViews.Of(world, new GameDatabase(), board, Ledger(world, prisoner))["desk"];
        Assert.Null(Assert.Single(unmeasured.Pens).Strength);
        Assert.Null(unmeasured.Fighters);
    }

    #endregion

    #region Text

    static readonly FactionNumbers Fighters = new(Champion: 1136.4, BestFive: 4210, BestFiveTypical: 800, Faction: 6300.2, Fighters: 9);

    [Fact]
    public void The_tile_line_gives_the_points_and_its_tooltip_the_fighters_and_the_refusal()
    {
        var strength = new CaptiveStrength(433.4, 23.2);

        Assert.Equal("Strength: 433 points", DeskWindow.StrengthText(strength));
        Assert.Equal("Fighting strength in points, where 100 is one Dust Bandit.\nYour fighters: champion 1136, best five 4210, whole faction 6300 points"
            + "\nMeasured against your fighters, it refuses 23% of your offers for strength alone.", DeskWindow.StrengthTip(Fighters, strength));
        Assert.Equal("Fighting strength in points, where 100 is one Dust Bandit.", DeskWindow.StrengthTip(null, strength with { Refusal = null }));
    }

    [Fact]
    public void The_prisoners_window_has_a_strength_column_and_the_base_s_fighters()
    {
        var pen = new PenView("cell", "Cell", "", "Cage", 20, true, default, "Lark", "Locked in", null, null, null, null, 7, 19)
        {
            Strength = new CaptiveStrength(433.4, 23.2),
        };

        Assert.Equal("433 (23%)", PrisonerWindow.PenCells(pen)[4]);
        Assert.Equal("433", PrisonerWindow.StrengthCell(pen with { Strength = new(433.4, null) }));
        Assert.Equal("", PrisonerWindow.StrengthCell(pen with { Strength = null }));
        Assert.Equal(DeskWindow.StrengthTip(Fighters, pen.Strength), PrisonerWindow.PenTips(pen, Fighters)[4]);
        Assert.Equal("", PrisonerWindow.PenTips(pen with { Strength = null })[4]);

        var desk = new DeskView("desk", "Desk", "", [pen], [], []);
        Assert.Null(PrisonerWindow.Fighters([desk]));
        Assert.Same(Fighters, PrisonerWindow.Fighters([desk, desk with { Fighters = Fighters }]));
    }

    #endregion

    #region Data

    static World World()
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        return world;
    }

    /// <summary>
    /// A desk of the host's with one pen on a locked cage 14 m from it.
    /// </summary>
    static OverseerBoard Board(World world, out Fixture cage)
    {
        world.Buildings.Add(new BuildSite { Id = "desk", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        cage = new Fixture
        {
            Id = "cell", Building = "cell-building", Kind = FixtureKind.Cage, Owner = Host, Position = new Vector3(10, 0, 10),
            Lock = new LockState { Level = 50, Locked = true },
        };
        var index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FixtureRegistry.IndexBuilding is gone: update the test's cage setup.");
        index.Invoke(world.Fixtures, [cage.Building, new List<Fixture> { cage }]);
        var board = new OverseerBoard();
        Assert.True(board.AddPen("desk", "cell"));
        return board;
    }

    /// <summary>
    /// A ledger that holds <paramref name="prisoner"/> as the player's, so it has resistance.
    /// </summary>
    static CaptiveLedger Ledger(World world, CharacterId prisoner)
    {
        var ledger = new CaptiveLedger();
        ledger.Step(world.GameHours, [new CaptiveSeen(world.LastingIds.GetOrGive(prisoner).Value, Bond.HeldByPlayer)]);
        return ledger;
    }

    /// <summary>
    /// A person of <paramref name="faction"/> with every stat at <paramref name="stats"/>.
    /// </summary>
    static CharacterId Spawn(World world, string name, int faction, float stats)
    {
        var all = new CharacterStats();
        foreach (var stat in Enum.GetValues<StatsEnumerated>().Where(s => s != StatsEnumerated.None)) all[stat] = stats;
        var cold = new CharacterCold
        {
            Name = name, Faction = faction, IsPlayer = faction == Host, Stats = all, Inventory = new Inventory(), Medical = new MedicalState([]),
        };
        return world.Characters.Spawn(new CharacterHot { Health = 100 }, cold, 0);
    }

    static CharacterCold Cold(World world, CharacterId who)
    {
        world.Characters.TryResolveNext(who, out int slot);
        return world.Characters.Cold(slot)!;
    }

    #endregion
}
