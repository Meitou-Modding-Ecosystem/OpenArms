using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using OpenArms.Overseeing;
using OpenArms.Slavery;
using OpenArms.Strength;
using OpenArms.Ui;
using OpenArms.Warden;

namespace OpenArms.Tests;

/// <summary>
/// Warden experience (docs/open-arms.md "Warden experience"): the tiers' floors and thresholds, the credit's farming guard, the book's
/// reckonings and saving, the ledger holding resistance at the floor, the tooltip, and the credit a jail hand-in gives.
/// </summary>
public sealed class WardenTests
{
    /// <summary>
    /// The default settings: floor 80, first tier 1,000, a lost reckoning costs a quarter.
    /// </summary>
    static readonly WardenSettings Default = new(80, 1000, 25);

    /// <summary>
    /// A played faction and the faction of its prisoners.
    /// </summary>
    const int Holder = 2, Bandits = 5;

    #region Rules

    [Theory]
    [InlineData(0, 80)]
    [InlineData(1, 60)]
    [InlineData(2, 40)]
    [InlineData(3, 20)]
    [InlineData(4, 0)]
    public void Each_tier_lowers_the_floor_by_a_quarter_of_the_start(int tier, double floor) =>
        Assert.Equal(floor, WardenRules.Floor(Default, tier));

    [Fact]
    public void A_start_floor_of_zero_turns_warden_experience_off()
    {
        var off = Default with { StartFloor = 0 };

        Assert.False(off.On);
        Assert.Equal(0, WardenRules.Floor(off, 0));
    }

    [Theory]
    [InlineData(0, 1000.0)]
    [InlineData(1, 3000.0)]
    [InlineData(2, 7000.0)]
    [InlineData(3, 15000.0)]
    [InlineData(4, null)]
    public void Each_tier_needs_twice_the_last_step(int tier, double? next) => Assert.Equal(next, WardenRules.Next(Default, tier));

    [Fact]
    public void A_prisoner_weaker_than_the_holders_fighters_gives_less_than_its_points()
    {
        Assert.Equal(160 * 160 / 1060.0, WardenRules.Credit(160, 1060), 6);
        Assert.Equal(1716, WardenRules.Credit(1716, 1060));
        Assert.Equal(160, WardenRules.Credit(160, 0));
        Assert.Equal(0, WardenRules.Credit(0, 1060));
    }

    [Theory]
    [InlineData(RaidOutcome.Defeated, true)]
    [InlineData(RaidOutcome.Retreated, true)]
    [InlineData(RaidOutcome.NoAssault, true)]
    [InlineData(RaidOutcome.WonWithOpenDefences, false)]
    [InlineData(RaidOutcome.AssaultTimedOut, false)]
    [InlineData(RaidOutcome.ReturnedHome, false)]
    [InlineData(RaidOutcome.Won, false)]
    public void Only_a_beaten_retreating_or_harmless_raid_counts_as_held(RaidOutcome outcome, bool held) =>
        Assert.Equal(held, WardenRules.Held(outcome));

    #endregion

    #region Book

    [Fact]
    public void A_standing_is_due_a_reckoning_once_it_has_the_next_tiers_experience()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 999);

        Assert.Empty(book.Due(Default, 10));

        book.Earn(Holder, Bandits, 1);

        Assert.Equal([(Holder, Bandits)], book.Due(Default, 10));
        Assert.Empty(book.Due(Default with { StartFloor = 0 }, 10));
    }

    [Fact]
    public void A_held_reckoning_opens_the_next_tier_and_lowers_the_floor()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 1000);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 10));

        Assert.Empty(book.Due(Default, 11));
        Assert.Equal(ReckoningResult.None, book.Ended(Default, Bandits, "other raid", 3, true, 20));
        Assert.Equal(ReckoningResult.None, book.Ended(Default, Bandits + 1, "raid", 3, true, 20));
        Assert.Equal(ReckoningResult.Held, book.Ended(Default, Bandits, "raid", 3, true, 20));
        Assert.Equal(1, book.TierOf(Holder, Bandits));
        Assert.Equal(60, book.FloorOf(Default, Holder, Bandits));
        Assert.Null(book.Find(Holder, Bandits)!.Reckoning);
    }

    [Fact]
    public void A_lost_reckoning_costs_a_share_of_the_experience_and_comes_again_after_two_days_once_more_is_earned()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 2000);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 10));

        Assert.Equal(ReckoningResult.Lost, book.Ended(Default, Bandits, "raid", 3, false, 20));

        var standing = book.Find(Holder, Bandits)!;
        Assert.Equal((1500.0, 0), (standing.Experience, standing.Tier));
        Assert.Empty(book.Due(Default, 20 + WardenRules.LossRestHours));

        book.Earn(Holder, Bandits, 1);
        Assert.Empty(book.Due(Default, 20 + WardenRules.LossRestHours - 1));
        Assert.Single(book.Due(Default, 20 + WardenRules.LossRestHours));
    }

    [Fact]
    public void A_lost_reckoning_comes_again_below_the_tier_once_more_is_earned_or_a_slave_escapes()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 1000);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 10));
        book.Ended(Default, Bandits, "raid", 3, false, 20);
        double later = 20 + WardenRules.LossRestHours;

        Assert.Equal(750.0, book.Find(Holder, Bandits)!.Experience);
        Assert.Equal([(Holder, Bandits)], book.AwaitingStir());
        book.Escaped(Holder, Bandits + 1);
        Assert.Empty(book.Due(Default, later));

        book.Escaped(Holder, Bandits);
        Assert.Single(book.Due(Default, later));
        Assert.Empty(book.AwaitingStir());
    }

    [Fact]
    public void A_held_reckoning_clears_the_retry_and_an_escape_before_a_loss_stirs_nothing()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 1000);
        book.Escaped(Holder, Bandits);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 10));
        book.Ended(Default, Bandits, "raid", 3, false, 20);
        Assert.False(book.Find(Holder, Bandits)!.Stirred);

        book.Earn(Holder, Bandits, 1);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 100));
        Assert.Equal(ReckoningResult.Held, book.Ended(Default, Bandits, "raid", 3, true, 110));
        Assert.Equal((false, false), (book.Find(Holder, Bandits)!.Retry, book.Find(Holder, Bandits)!.Stirred));
    }

    [Fact]
    public void The_retry_and_its_stir_are_saved()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 1000);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 10));
        book.Ended(Default, Bandits, "raid", 3, false, 20);
        book.Escaped(Holder, Bandits);

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new WardenBook();
        read.Read(stream);

        Assert.Equal((true, true), (read.Find(Holder, Bandits)!.Retry, read.Find(Holder, Bandits)!.Stirred));
    }

    [Fact]
    public void A_reckoning_that_never_ends_is_asked_for_again()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 1000);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 10));

        Assert.Empty(book.Stale(10 + WardenRules.RaidWaitHours - 1));
        Assert.Single(book.Stale(10 + WardenRules.RaidWaitHours));
    }

    [Fact]
    public void The_top_tier_has_no_floor_and_no_more_reckonings()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 100_000);
        for (int i = 0; i < 6; i++) book.Open(Holder, Bandits);

        Assert.Equal(WardenRules.TopTier, book.TierOf(Holder, Bandits));
        Assert.Equal(0, book.FloorOf(Default, Holder, Bandits));
        Assert.Empty(book.Due(Default, 10));
    }

    [Fact]
    public void A_book_saved_and_loaded_keeps_every_standing()
    {
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 2500);
        book.Open(Holder, Bandits);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 42));
        book.Earn(Holder + 1, Bandits, 12);

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var loaded = new WardenBook();
        loaded.Read(stream);

        var standing = loaded.Find(Holder, Bandits)!;
        Assert.Equal((2500.0, 1, new Reckoning("raid", 3, 42)), (standing.Experience, standing.Tier, standing.Reckoning));
        Assert.Equal(12, loaded.Find(Holder + 1, Bandits)!.Experience);
    }

    #endregion

    #region Floor

    [Fact]
    public void Resistance_stops_at_the_floor_whatever_lowers_it()
    {
        var ledger = new CaptiveLedger();
        var prisoner = new CaptiveSeen(3, Bond.HeldByPlayer, ResistanceFloor: 80);
        ledger.Step(1, [prisoner]);

        ledger.Step(1 + 24 * 10, [prisoner]);
        ledger.Talk(3, 1 + 24 * 10);
        ledger.KnockedOut(3);

        Assert.Equal(80, ledger.Find(3)!.Resistance);
    }

    [Fact]
    public void A_lower_floor_lets_resistance_fall_further()
    {
        var ledger = new CaptiveLedger();
        ledger.Step(1, [new CaptiveSeen(3, Bond.HeldByPlayer, ResistanceFloor: 80)]);
        ledger.Step(1 + 24 * 4, [new CaptiveSeen(3, Bond.HeldByPlayer, ResistanceFloor: 80)]);

        ledger.Step(1 + 24 * 6, [new CaptiveSeen(3, Bond.HeldByPlayer, ResistanceFloor: 60)]);

        Assert.Equal(70, ledger.Find(3)!.Resistance, 6);
    }

    [Fact]
    public void The_resistance_tooltip_names_the_floor_the_tier_and_the_way_to_the_next()
    {
        var reading = new WardenReading(80, 0, "Dust Bandits", 240, 1000, false);

        Assert.Equal("Its resistance can't fall below 80: you are warden tier 0 with Dust Bandits. "
            + "Warden experience 240 of 1000, earned by selling their people or turning them in.", CaptivePanel.WardenTips(reading));
        Assert.Equal("Its resistance can't fall below 60: you are warden tier 1 with Dust Bandits. "
            + "Dust Bandits are coming for their people. Hold your outpost to reach the next tier.",
            CaptivePanel.WardenTips(reading with { Floor = 60, Tier = 1, Reckoning = true }));
        Assert.Equal("Its resistance can't fall below 0: you are warden tier 4 with Dust Bandits.",
            CaptivePanel.WardenTips(reading with { Floor = 0, Tier = 4, Next = null }));
    }

    #endregion

    #region World

    [Fact]
    public void A_prisoner_handed_in_at_a_jail_credits_its_points_to_the_overseers_faction()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Holder;
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100 },
            new CharacterCold { Name = "Taban", Faction = Holder, IsPlayer = true, Inventory = new Inventory() }, 0);
        var bandit = Person("Dust Bandit", Bandits, 20);
        bandit.SlaveState = 1;
        bandit.SlaveOwner = Holder;
        var prisoner = world.Characters.Spawn(new CharacterHot { Health = 100 }, bandit, 0);
        var cage = new Fixture { Id = "cell", Building = "police", Kind = FixtureKind.Cage, Owner = 0 };
        world.Characters.TryResolveNext(overseer, out int slot);
        double points = CharacterScore.Value(bandit);
        WardenNotes.Take(world);

        Jails.Jail(world, null, slot, prisoner, cage);

        Assert.True(points > 0);
        Assert.Equal([(Holder, Bandits, points)], WardenNotes.Take(world));
    }

    [Fact]
    public void A_standing_due_with_a_faction_that_sends_no_raid_opens_its_tier_at_once()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Holder;
        var book = new WardenBook();
        var system = new WardenSystem(book, () => Default, new FactionStrength(), () => null);
        WardenNotes.Take(world);
        WardenNotes.Add(world, Holder, Bandits, 1000);

        system.SlowWorld(world);

        Assert.Equal((1000.0, 1), (book.Find(Holder, Bandits)!.Experience, book.TierOf(Holder, Bandits)));
    }

    [Fact]
    public void A_raid_held_against_a_reckoning_opens_the_tier()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Holder;
        var book = new WardenBook();
        book.Earn(Holder, Bandits, 1000);
        book.Ask(Holder, Bandits, new Reckoning("raid", 3, 0));
        var system = new WardenSystem(book, () => Default, new FactionStrength(), () => null);

        system.RaidEnded(world, new RaidEnd(0, CampaignTown.OfPlayer(3), Bandits, 1, "raid", RaidOutcome.Defeated, true, true));

        Assert.Equal(1, book.TierOf(Holder, Bandits));
    }

    /// <summary>
    /// A person of <paramref name="faction"/> with every stat at <paramref name="stats"/>.
    /// </summary>
    static CharacterCold Person(string name, int faction, float stats)
    {
        var all = new CharacterStats();
        foreach (var stat in Enum.GetValues<StatsEnumerated>().Where(s => s != StatsEnumerated.None)) all[stat] = stats;
        return new CharacterCold { Name = name, Faction = faction, Stats = all, Inventory = new Inventory(), Medical = new MedicalState([]) };
    }

    #endregion
}
