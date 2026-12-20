using System.Text;
using OpenArms.Rebellion;

namespace OpenArms.Tests;

/// <summary>
/// Slave rebellions (docs/open-arms.md "Rebellion"): the evening roll, the hour it rises, who joins, how each rebel rises, picking locks, and
/// saving.
/// </summary>
public sealed class RebellionTests
{
    #region Rules

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(25)]
    public void A_slave_at_or_under_a_quarter_volatility_never_plots(double volatility)
    {
        for (ulong slave = 1; slave <= 500; slave++) Assert.False(RebellionRules.Plots(slave, 3, volatility));
    }

    [Fact]
    public void More_volatile_slaves_plot_more_often()
    {
        int Count(double volatility) => Enumerable.Range(1, 2000).Count(s => RebellionRules.Plots((ulong)s, 4, volatility));

        int some = Count(35), many = Count(75);

        Assert.InRange(some, 100, 300);
        Assert.InRange(many, 900, 1100);
        Assert.Equal(Count(75), many);
    }

    [Fact]
    public void A_plot_rises_at_some_hour_of_the_next_day()
    {
        var hours = new HashSet<double>();
        for (ulong slave = 1; slave <= 500; slave++)
        {
            double at = RebellionRules.RiseAt(slave, 6);
            Assert.InRange(at, 7 * 24, 8 * 24 - 1);
            Assert.Equal(Math.Floor(at), at);

            hours.Add(at);
        }

        Assert.True(hours.Count > 12);
    }

    [Fact]
    public void About_half_the_slaves_asked_join()
    {
        int joined = Enumerable.Range(1, 2000).Count(s => RebellionRules.Joins((ulong)s, 170));

        Assert.InRange(joined, 900, 1100);
    }

    [Fact]
    public void A_caged_rebel_only_works_its_locks_or_waits_for_a_rescue()
    {
        var ways = Enumerable.Range(1, 2000).Select(s => RebellionRules.WayOf((ulong)s, 170, caged: true)).ToList();

        Assert.All(ways, w => Assert.True(w is Way.PickLocks or Way.Rescue));
        Assert.InRange(ways.Count(w => w == Way.Rescue), 50, 160);
    }

    [Fact]
    public void A_free_rebel_rises_every_way_with_attacking_slaves_and_rescues_rare()
    {
        var ways = Enumerable.Range(1, 4000)
            .Select(s => RebellionRules.WayOf((ulong)s, 170, caged: false))
            .GroupBy(w => w)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(Enum.GetValues<Way>().Length, ways.Count);
        Assert.InRange(ways[Way.AttackSlave], 100, 320);
        Assert.InRange(ways[Way.Rescue], 100, 320);
        Assert.InRange(ways[Way.AttackPlayer], 850, 1150);
    }

    [Theory]
    [InlineData(0, 0, 50)]
    [InlineData(30, 50, 30)]
    [InlineData(0, 80, 1)]
    [InlineData(0, 54, 1)]
    [InlineData(5, 50, 5)]
    [InlineData(100, 10, 95)]
    public void One_try_at_a_lock_is_even_against_a_lock_of_the_pickers_skill(double skill, int level, double chance)
    {
        Assert.Equal(chance, RebellionRules.PickChance(skill, level));
    }

    [Fact]
    public void A_skilled_picker_opens_more_locks()
    {
        int Opened(double skill) => Enumerable.Range(1, 2000).Count(t => RebellionRules.Picks(9, t, skill, 40));

        Assert.True(Opened(80) > Opened(10));
    }

    [Theory]
    [InlineData(Way.PickLocks, true)]
    [InlineData(Way.SneakOut, true)]
    [InlineData(Way.Rescue, true)]
    [InlineData(Way.Arm, false)]
    [InlineData(Way.AttackPlayer, false)]
    [InlineData(Way.AttackSlave, false)]
    public void Only_fighters_turn_to_flee_when_the_rebellion_succeeds(Way way, bool fleeing)
    {
        Assert.Equal(fleeing, RebellionRules.Fleeing(way));
    }

    [Theory]
    [InlineData(19.5, 20, true)]
    [InlineData(19.5, 20.5, true)]
    [InlineData(20, 21, false)]
    [InlineData(21, 24 + 19, false)]
    [InlineData(21, 24 + 20, true)]
    [InlineData(10, 24 * 3, true)]
    public void The_plots_are_rolled_once_each_evening(double last, double now, bool crossed)
    {
        Assert.Equal(crossed, RebellionSystem.Crossed(last, now));
    }

    #endregion

    #region Saving

    [Fact]
    public void Plots_and_rebels_come_back_from_a_save()
    {
        byte[] saved = Saved(w =>
        {
            w.Write(1);
            w.Write(150.5);
            w.Write(1);
            w.Write(7UL);
            w.Write(171.0);
            w.Write(1);
            w.Write(9UL);
            w.Write((byte)Way.Arm);
            w.Write(165L);
            w.Write(2);
        });

        var system = Load(saved);

        Assert.Equal(171.0, system.Plots[7]);
        Assert.Equal(Way.Arm, system.Rebels[9].Way);
        Assert.Equal(165L, system.Rebels[9].Rising);
        Assert.Equal(2, system.Rebels[9].Tries);
        Assert.False(system.Rebels[9].Seen);
        Assert.Empty(system.Sneakers);
    }

    [Fact]
    public void A_rebel_found_sneaking_off_and_the_sneakers_come_back_from_a_save()
    {
        byte[] saved = Saved(w =>
        {
            w.Write(2);
            w.Write(150.5);
            w.Write(0);
            w.Write(2);
            w.Write(9UL);
            w.Write((byte)Way.SneakOut);
            w.Write(165L);
            w.Write(0);
            w.Write(true);
            w.Write(11UL);
            w.Write((byte)Way.PickLocks);
            w.Write(165L);
            w.Write(3);
            w.Write(false);
            w.Write(1);
            w.Write(11UL);
        });

        var system = Load(saved);

        Assert.True(system.Rebels[9].Seen);
        Assert.False(system.Rebels[11].Seen);
        Assert.Equal([11UL], system.Sneakers);

        var copy = new MemoryStream();
        system.Write(copy);
        Assert.Equal(saved, copy.ToArray());
    }

    [Fact]
    public void A_quelled_plot_never_rises_and_quelling_twice_finds_nothing()
    {
        var system = Load(Saved(w =>
        {
            w.Write(1);
            w.Write(150.5);
            w.Write(1);
            w.Write(7UL);
            w.Write(171.0);
            w.Write(0);
        }));

        Assert.True(system.Quell(7));
        Assert.Empty(system.Plots);
        Assert.False(system.Quell(7));
    }

    [Fact]
    public void Another_layout_loads_as_no_unrest()
    {
        var system = Load(Saved(w =>
        {
            w.Write(99);
            w.Write(1.0);
        }));

        Assert.Empty(system.Plots);
        Assert.Empty(system.Rebels);
    }

    /// <summary>
    /// A save written by hand.
    /// </summary>
    static byte[] Saved(Action<BinaryWriter> write)
    {
        var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true)) write(w);

        return stream.ToArray();
    }

    /// <summary>
    /// A system that read <paramref name="saved"/>.
    /// </summary>
    static RebellionSystem Load(byte[] saved)
    {
        var system = new RebellionSystem(() => new Slavery.CaptiveLedger());
        system.Read(new MemoryStream(saved));

        return system;
    }

    #endregion
}
