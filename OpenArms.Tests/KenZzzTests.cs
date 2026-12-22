using System.Reflection;
using Meitou.Modding;
using Meitou.Simulation;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// Open Arms with KenZzz (docs/open-arms.md "With KenZzz"): the link found by reflection in either load order, the caravan's stamina minimum and
/// its setting, and what a trip does at bedtime.
/// </summary>
public sealed class KenZzzTests
{
    #region The link

    [Fact]
    public void The_link_reads_each_reading_of_an_api_of_the_right_shape()
    {
        var link = KenZzzLink.Link(typeof(FakeApi))!;
        var who = new CharacterId(3, 1);

        Assert.Equal(42f, link.Stamina(null!, who));
        Assert.True(link.WantsInBed(null!, who));
        Assert.False(link.SentToBed(null!, who));
    }

    [Fact]
    public void An_api_missing_a_reading_or_of_another_shape_links_nothing()
    {
        Assert.Null(KenZzzLink.Link(typeof(MissingApi)));
        Assert.Null(KenZzzLink.Link(typeof(WrongShapeApi)));
    }

    [Fact]
    public void No_link_without_the_kenzzz_api_in_the_loaded_assemblies()
    {
        Assert.Null(KenZzzLink.Find([typeof(KenZzzTests).Assembly, typeof(World).Assembly]));
        Assert.Equal("KenZzz.KenZzzApi", KenZzzLink.ApiType);
    }

    #endregion

    #region Caravan minimum

    [Theory]
    [InlineData(49.9f, 50, true)]
    [InlineData(50f, 50, false)]
    [InlineData(10f, 0, false)]
    [InlineData(99f, 100, true)]
    public void An_overseer_under_the_minimum_is_too_tired_to_lead_a_caravan(float stamina, int minimum, bool tired) =>
        Assert.Equal(tired, Missions.TooTired(stamina, minimum));

    [Fact]
    public void An_overseer_kenzzz_does_not_track_is_never_too_tired() => Assert.False(Missions.TooTired(null, 100));

    [Fact]
    public void The_setting_defaults_to_50_and_shows_only_with_kenzzz()
    {
        var settings = new OpenArmsSettings();
        var property = typeof(OpenArmsSettings).GetProperty(nameof(OpenArmsSettings.CaravanStamina))!;
        var setting = property.GetCustomAttribute<SettingAttribute>()!;

        Assert.Equal(50, settings.CaravanStamina);
        Assert.Equal("Overseer Caravan Minimum Stamina", setting.Label);
        Assert.Equal((0.0, 100.0), (setting.Min, setting.Max));
        Assert.Equal(nameof(OpenArmsSettings.KenZzzLoaded), setting.VisibleWhen);
        Assert.False(settings.KenZzzLoaded);
    }

    #endregion

    #region Bedtime on a trip

    [Fact]
    public void A_trip_goes_on_while_auto_sleep_wants_nothing() =>
        Assert.Equal(BedStep.Up, Missions.BedtimeFor(sent: false, wants: false, since: double.NaN));

    [Fact]
    public void A_trip_drops_its_order_once_auto_sleep_wants_the_overseer_in_bed() =>
        Assert.Equal(BedStep.Stop, Missions.BedtimeFor(sent: false, wants: true, since: double.NaN));

    [Theory]
    [InlineData(false, 0.5)]
    [InlineData(true, double.NaN)]
    [InlineData(true, 30)]
    public void A_trip_waits_while_the_overseer_heads_to_bed_or_sleeps(bool sent, double since) =>
        Assert.Equal(BedStep.Wait, Missions.BedtimeFor(sent, wants: true, since));

    [Fact]
    public void A_trip_heads_home_when_no_bed_was_found_within_an_hour() =>
        Assert.Equal(BedStep.NoBed, Missions.BedtimeFor(sent: false, wants: true, since: Missions.BedSearchHours));

    [Fact]
    public void A_trip_goes_on_once_the_overseer_is_up() =>
        Assert.Equal(BedStep.Up, Missions.BedtimeFor(sent: false, wants: false, since: 0.2));

    [Fact]
    public void A_new_trip_is_up_and_has_found_a_bed_so_far()
    {
        var trip = new Trip(TripLeg.Going, 0);

        Assert.True(double.IsNaN(trip.BedtimeSince));
        Assert.False(trip.NoBed);
    }

    #endregion

    #region Fakes

    /// <summary>
    /// KenZzz's API as Open Arms reads it.
    /// </summary>
    static class FakeApi
    {
        /// <summary>
        /// A stamina.
        /// </summary>
        public static float? Stamina(World world, CharacterId who) => 42;

        /// <summary>
        /// Always wanted in bed.
        /// </summary>
        public static bool WantsInBed(World world, CharacterId who) => true;

        /// <summary>
        /// Never sent.
        /// </summary>
        public static bool SentToBed(World world, CharacterId who) => false;
    }

    /// <summary>
    /// An API without <c>SentToBed</c>.
    /// </summary>
    static class MissingApi
    {
        /// <summary>
        /// A stamina.
        /// </summary>
        public static float? Stamina(World world, CharacterId who) => 42;

        /// <summary>
        /// Always wanted in bed.
        /// </summary>
        public static bool WantsInBed(World world, CharacterId who) => true;
    }

    /// <summary>
    /// An API whose stamina is not a nullable float.
    /// </summary>
    static class WrongShapeApi
    {
        /// <summary>
        /// A stamina of another type.
        /// </summary>
        public static int Stamina(World world, CharacterId who) => 42;

        /// <summary>
        /// Always wanted in bed.
        /// </summary>
        public static bool WantsInBed(World world, CharacterId who) => true;

        /// <summary>
        /// Never sent.
        /// </summary>
        public static bool SentToBed(World world, CharacterId who) => false;
    }

    #endregion
}
