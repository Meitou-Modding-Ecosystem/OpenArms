using Meitou.Simulation;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// The overseer's lock (docs/open-arms.md "Locking"): cage quality, the skill term, the check, the level, the Engineering it trains and the clip.
/// </summary>
public sealed class LockCheckTests
{
    [Theory]
    [InlineData(50f, 0, 75)]
    [InlineData(30f, 0, 55)]
    [InlineData(25f, 0, 50)]
    [InlineData(50f, 10, 85)]
    [InlineData(0f, -40, LockCheck.MinQuality)]
    [InlineData(90f, 25, LockCheck.MaxQuality)]
    public void A_cages_quality_is_25_plus_its_hardness_and_lock_bonus(float hardness, int bonus, int quality) =>
        Assert.Equal(quality, LockCheck.Quality(hardness, bonus));

    [Fact]
    public void The_skill_score_is_three_parts_engineering_to_one_of_dexterity()
    {
        Assert.Equal(40, LockCheck.Skill(40, 40));
        Assert.Equal(30, LockCheck.Skill(20, 60));
        Assert.Equal(75, LockCheck.Skill(100, 0));
    }

    [Theory]
    [InlineData(0, -8)]
    [InlineData(10, -6)]
    [InlineData(40, 0)]
    [InlineData(70, 6)]
    [InlineData(100, 12)]
    public void Skill_adds_one_level_per_5_points_over_40(double skill, int term) => Assert.Equal(term, LockCheck.SkillTerm(skill));

    [Theory]
    [InlineData(40, 75, 50)]
    [InlineData(10, 75, 14)]
    [InlineData(70, 75, 86)]
    [InlineData(40, 55, 60)]
    [InlineData(100, 75, 95)]
    [InlineData(0, 95, 5)]
    public void A_better_cage_is_harder_to_lock_well(double skill, int quality, double chance) =>
        Assert.Equal(chance, LockCheck.PassChance(skill, quality), 6);

    [Theory]
    [InlineData(0, 50, LockResult.Clean)]
    [InlineData(1, 50, LockResult.Good)]
    [InlineData(49, 50, LockResult.Good)]
    [InlineData(50, 50, LockResult.Sloppy)]
    [InlineData(79, 50, LockResult.Sloppy)]
    [InlineData(80, 50, LockResult.Botched)]
    [InlineData(99, 95, LockResult.Sloppy)]
    public void The_margin_over_the_pass_chance_picks_the_result(int roll, double chance, LockResult result) =>
        Assert.Equal(result, LockCheck.ResultOf(roll, chance));

    [Theory]
    [InlineData(LockResult.Clean, 5, 10)]
    [InlineData(LockResult.Good, 0, 5)]
    [InlineData(LockResult.Sloppy, -20, -10)]
    [InlineData(LockResult.Botched, -35, -25)]
    public void Each_result_adds_within_its_range(LockResult result, int low, int high)
    {
        var terms = Enumerable.Range(0, 100).Select(roll => LockCheck.CheckTerm(result, roll)).ToList();

        Assert.Equal((low, high), (terms.Min(), terms.Max()));
    }

    [Fact]
    public void The_level_is_quality_plus_both_terms_within_5_and_100()
    {
        Assert.Equal(81, LockCheck.Level(75, 6, 0));
        Assert.Equal(LockCheck.MinLevel, LockCheck.Level(10, -8, -35));
        Assert.Equal(LockCheck.MaxLevel, LockCheck.Level(95, 12, 10));
    }

    [Fact]
    public void A_passed_lock_trains_engineering_as_a_picked_lock_trains_lockpicking()
    {
        Assert.Equal(1.2f, LockCheck.Xp(LockResult.Clean));
        Assert.Equal(1.2f, LockCheck.Xp(LockResult.Good));
        Assert.Equal(0.24f, LockCheck.Xp(LockResult.Sloppy));
        Assert.Equal(0.24f, LockCheck.Xp(LockResult.Botched));
        Assert.True(LockCheck.Failed(LockResult.Botched) && !LockCheck.Failed(LockResult.Good));
    }

    [Fact]
    public void Locking_takes_about_two_seconds()
    {
        Assert.Equal(OverseerJob.WorkHours / 3, LockCheck.Hours);
    }

    [Fact]
    public void An_overseer_working_a_lock_plays_the_crafting_clip_through_its_work()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var who = new CharacterId(4, 1);
        double start = world.GameHours;
        var locking = new Dictionary<CharacterId, (double From, double Until)> { [who] = (start, start + LockCheck.Hours) };

        var at = LockClip.Move(locking, world, who);
        world.GameHours = start + LockCheck.Hours / 2;
        var half = LockClip.Move(locking, world, who);
        world.GameHours = start + LockCheck.Hours;

        Assert.Equal((LockClip.Animation, 0f), (at?.Animation, at?.Progress));
        Assert.Equal(0.5f, half!.Value.Progress, 3);
        Assert.Null(LockClip.Move(locking, world, who));
        Assert.Null(LockClip.Move(locking, world, new CharacterId(5, 1)));
        Assert.Null(LockClip.Move(null, world, who));
    }

    [Theory]
    [InlineData(100, 95, 40)]
    [InlineData(200, 95, 30)]
    [InlineData(0, 95, 50)]
    [InlineData(0, 30, 50)]
    public void The_difficulty_setting_scales_what_quality_takes_off_the_pass_chance(int difficulty, int quality, double chance)
    {
        Assert.Equal(chance, LockCheck.PassChance(LockCheck.Pivot, quality, difficulty), 6);
    }

    [Theory]
    [InlineData(LockResult.Good, 1f, 100, 1.2f)]
    [InlineData(LockResult.Sloppy, 1f, 100, 0.24f)]
    [InlineData(LockResult.Good, 0.8f, 100, 0.96f)]
    [InlineData(LockResult.Good, 1f, 50, 0.6f)]
    [InlineData(LockResult.Clean, 1f, 0, 0f)]
    public void A_lock_trains_by_its_result_the_race_and_the_xp_setting(LockResult result, float race, int percent, float gain)
    {
        Assert.Equal(gain, LockCheck.Training(result, race, percent), 4);
    }

    [Fact]
    public void The_settings_ship_at_the_usual_xp_and_difficulty()
    {
        var settings = new OpenArmsSettings();

        Assert.Equal(LockSettings.Default, settings.Locking);
        settings.LockingXp = 150;
        settings.LockDifficulty = 50;
        Assert.Equal(new LockSettings(150, 50), settings.Locking);
    }
}
