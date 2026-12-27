using Meitou.Data.Gameplay.Bodies;
using OpenArms.Slavery;
using OpenArms.Strength;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The strength check (docs/open-arms.md "Strength"): the copied point formula against SquadArena's own calc2.py, how a character is priced,
/// a faction's numbers and the refusal they give.
/// </summary>
public sealed class StrengthTests
{
    /// <summary>
    /// Reference values printed by SquadArena results/point-refit/refit/calc2.py (fit-all.json) for the same fighters.
    /// </summary>
    public static TheoryData<double, double, WeaponClass, ArmourWeight, double, FighterRace, double?, double> Heads => new()
    {
        { 10, 40, WeaponClass.Katana, ArmourWeight.Medium, 50, FighterRace.Greenlander, null, 142.13055595201303 },
        { 25, 40, WeaponClass.Katana, ArmourWeight.Medium, 50, FighterRace.Greenlander, null, 315.0731761655746 },
        { 90, 40, WeaponClass.Katana, ArmourWeight.Medium, 50, FighterRace.Greenlander, null, 2106.096936437341 },
        { 50, 70, WeaponClass.Hacker, ArmourWeight.Medium, 50, FighterRace.Greenlander, null, 2112.3849009734295 },
        { 30, 70, WeaponClass.Heavy, ArmourWeight.Medium, 50, FighterRace.Greenlander, 60, 899.4829549936654 },
        { 15, 70, WeaponClass.Katana, ArmourWeight.Medium, 50, FighterRace.Shek, null, 209.68521282319804 },
        { 40, 70, WeaponClass.Polearm, ArmourWeight.Medium, 50, FighterRace.Skeleton, null, 2386.3266292463195 },
        { 60, 5, WeaponClass.Blunt, ArmourWeight.Heavy, 80, FighterRace.Fogman, 45, 408.56485454634935 },
    };

    [Theory]
    [MemberData(nameof(Heads))]
    public void A_head_is_priced_as_squad_arena_prices_it(double stats, double level, WeaponClass weapon, ArmourWeight armour, double quality,
        FighterRace race, double? strength, double points)
    {
        double value = PointFormula.Value(new Fighter(stats, race, weapon, level, armour, quality, strength));

        Assert.Equal(points, value, points * 1e-9);
    }

    [Fact]
    public void A_squad_is_priced_as_squad_arena_prices_it()
    {
        double workers = PointFormula.Squad(Enumerable.Repeat(PointFormula.Value(new(8, WeaponLevel: 5, Armour: ArmourWeight.None)), 5).ToList());
        double merc = PointFormula.Squad([PointFormula.Value(new(45, WeaponLevel: 35, Armour: ArmourWeight.Heavy)),
            .. Enumerable.Repeat(PointFormula.Value(new(35, WeaponLevel: 20, Armour: ArmourWeight.Heavy)), 5)]);
        double twelve = PointFormula.Squad(Enumerable.Repeat(PointFormula.Value(new(30)), 12).ToList());

        Assert.Equal(546.7687013367301, workers, 1e-6);
        Assert.Equal(2581.5760859442457, merc, 1e-6);
        Assert.Equal(5313.606984677297, twelve, 1e-6);
        Assert.Equal(0, PointFormula.Squad([]));
    }

    [Fact]
    public void The_odds_follow_the_measured_exponent()
    {
        Assert.Equal(0.5, PointFormula.Odds(400, 400), 1e-12);
        Assert.Equal(0.768, PointFormula.Odds(500, 400), 1e-3);
        Assert.Equal(1, PointFormula.Odds(100, 0));
        Assert.Equal(0, PointFormula.Odds(0, 100));
    }

    [Fact]
    public void A_character_is_priced_in_the_assumed_kit_by_its_best_weapon_skill()
    {
        var stats = Stats(30, (StatsEnumerated.Hackers, 50), (StatsEnumerated.MartialArts, 40), (StatsEnumerated.Strength, 44));

        var fighter = CharacterScore.FighterOf(stats, FighterRace.Shek);

        Assert.Equal(new Fighter((6 * 30 + 50) / 7.0, FighterRace.Shek, WeaponClass.Hacker, 70, ArmourWeight.Medium, 50, 44), fighter);
    }

    [Fact]
    public void A_martial_artist_prices_as_a_katana_and_crossbows_never_count()
    {
        var brawler = CaptiveFighter((StatsEnumerated.MartialArts, 60), (StatsEnumerated.Katanas, 10), (StatsEnumerated.Crossbows, 90));

        Assert.Equal(WeaponClass.Katana, brawler.Weapon);
        Assert.Equal((6 * 20 + 60) / 7.0, brawler.Stats, 1e-9);
    }

    [Fact]
    public void A_race_prices_by_its_record_then_its_name_then_as_a_robot()
    {
        Assert.Equal(FighterRace.Skeleton, CharacterScore.RaceOf(new RaceData { StringId = "17946-stick_people.mod" }));
        Assert.Equal(FighterRace.Shek, CharacterScore.RaceOf(new RaceData { StringId = "x-mod", Name = "Shek Female" }));
        Assert.Equal(FighterRace.HiveSoldier, CharacterScore.RaceOf(new RaceData { StringId = "y-mod", Name = "Soldier Drone" }));
        Assert.Equal(FighterRace.Skeleton, CharacterScore.RaceOf(new RaceData { StringId = "z-mod", Name = "P4 Unit", IsRobot = true }));
        Assert.Equal(FighterRace.Greenlander, CharacterScore.RaceOf(new RaceData { StringId = "w-mod", Name = "Leoma" }));
        Assert.Equal(FighterRace.Greenlander, CharacterScore.RaceOf(null));
    }

    [Fact]
    public void A_faction_keeps_its_champion_its_best_five_and_everyone()
    {
        double[] values = [400, 1200, 300, 0, 800, 600, 500, 200];

        var numbers = FactionNumbers.Of(values);

        Assert.Equal(1200, numbers.Champion);
        Assert.Equal(7, numbers.Fighters);
        Assert.Equal(PointFormula.Squad([1200, 800, 600, 500, 400]), numbers.BestFive, 1e-9);
        Assert.Equal(PointFormula.Typical([1200, 800, 600, 500, 400]), numbers.BestFiveTypical, 1e-9);
        Assert.Equal(PointFormula.Squad([1200, 800, 600, 500, 400, 300, 200]), numbers.Faction, 1e-9);
        Assert.Same(FactionNumbers.None, FactionNumbers.Of([]));
    }

    [Fact]
    public void A_captive_refuses_by_its_odds_against_the_chosen_number_times_the_scale()
    {
        var numbers = new FactionNumbers(Champion: 1000, BestFive: 3000, BestFiveTypical: 400, Faction: 9000, Fighters: 9);

        Assert.Equal(50, new StrengthSettings(100, Measure.BestFive).RefusalChance(400, numbers), 1e-9);
        Assert.Equal(76.8, new StrengthSettings(100, Measure.BestFive).RefusalChance(500, numbers), 0.1);
        Assert.Equal(100, new StrengthSettings(200, Measure.BestFive).RefusalChance(600, numbers));
        Assert.Equal(50, new StrengthSettings(100, Measure.Champion).RefusalChance(1000, numbers), 1e-9);
        Assert.True(new StrengthSettings(100, Measure.Faction).RefusalChance(1000, numbers) < 0.1);
        Assert.Equal(0, StrengthSettings.Off.RefusalChance(5000, numbers));
    }

    [Fact]
    public void The_refusal_roll_is_fixed_per_day_and_follows_the_chance()
    {
        Assert.Equal(0, Enumerable.Range(0, 500).Count(w => CaptiveChecks.RefusesForStrength((ulong)w, 1, 0)));
        Assert.Equal(500, Enumerable.Range(0, 500).Count(w => CaptiveChecks.RefusesForStrength((ulong)w, 1, 100)));
        Assert.InRange(Enumerable.Range(0, 2000).Count(w => CaptiveChecks.RefusesForStrength((ulong)w, 1, 50)), 850, 1150);
        for (ulong w = 0; w < 50; w++) Assert.Equal(CaptiveChecks.RefusesForStrength(w, 1, 50), CaptiveChecks.RefusesForStrength(w, 23.9, 50));
        Assert.Contains(Enumerable.Range(0, 50), w => CaptiveChecks.RefusesForStrength((ulong)w, 1, 50) != CaptiveChecks.RefusesForStrength((ulong)w, 25, 50));
    }

    [Fact]
    public void Resistance_s_tooltip_tells_the_strength_refusal_when_the_check_is_on()
    {
        Assert.Equal(CaptivePanel.ResistanceTip, CaptivePanel.ResistanceTips(new CaptiveReading(null, 60)));
        Assert.Contains("77%", CaptivePanel.ResistanceTips(new CaptiveReading(null, 60, 77.2)));
        Assert.Contains("77%", Assert.Single(CaptivePanel.Lines(new CaptiveReading(null, 60, 77.2))).Tooltip);
    }

    /// <summary>
    /// A captive's fighter with every stat at 20 but <paramref name="skills"/>.
    /// </summary>
    static Fighter CaptiveFighter(params (StatsEnumerated Stat, float Value)[] skills) =>
        CharacterScore.FighterOf(Stats(20, skills), FighterRace.Greenlander);

    /// <summary>
    /// Stats all at <paramref name="all"/> but <paramref name="skills"/>.
    /// </summary>
    static Func<StatsEnumerated, float> Stats(float all, params (StatsEnumerated Stat, float Value)[] skills) =>
        stat => skills.Where(s => s.Stat == stat).Select(s => (float?)s.Value).FirstOrDefault() ?? all;
}
