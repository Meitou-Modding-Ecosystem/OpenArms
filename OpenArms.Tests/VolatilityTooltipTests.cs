using System.Reflection;
using HarmonyLib;
using Meitou.Simulation;
using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Volatility explained in the "Slave" status's tooltip (docs/open-arms.md "Volatility and resistance").
/// </summary>
public sealed class VolatilityTooltipTests
{
    /// <summary>
    /// The value of the row whose label ends with <paramref name="label"/>, without its colour tag.
    /// </summary>
    static string Value(double volatility, string label) =>
        VolatilityTooltip.Rows(volatility).Single(r => r.Key[7..] == label).Value[7..];

    [Fact]
    public void The_rows_give_the_slaves_number_and_its_chance_to_rebel()
    {
        Assert.Equal("35 / 100", Value(35, "Volatility"));
        Assert.Equal("10%", Value(35, "Chance to rebel each day"));
        Assert.Equal("0%", Value(25, "Chance to rebel each day"));
    }

    [Fact]
    public void The_rows_give_the_ledgers_changes()
    {
        Assert.Equal("+1", Value(10, "Each hour of work"));
        Assert.Equal("+3", Value(10, "Each other slave it meets in a day"));
        Assert.Equal("+0-10", Value(10, "Each day, by its best combat skill"));
        Assert.Equal("+2", Value(10, "In good health, every 6 hours"));
        Assert.Equal("-10", Value(10, "Talking with it, once every 6 hours"));
        Assert.Equal("-2 / -4", Value(10, "Hungry or starving, every 6 hours"));
        Assert.Equal("-1", Value(10, "Every 50 damage taken"));
    }

    [Fact]
    public void The_engine_has_the_status_tooltip_and_it_is_too_large_to_be_inlined()
    {
        var target = VolatilityTooltip.Target();

        Assert.NotNull(target);
        Assert.True(target.GetMethodBody()!.GetILAsByteArray()!.Length > 100);
    }

    [Fact]
    public void The_patch_binds_to_the_status_tooltip()
    {
        var harmony = new Harmony("open.arms.tests.volatility");
        try
        {
            harmony.Patch(VolatilityTooltip.Target()!, postfix: new HarmonyMethod(typeof(VolatilityTooltip), "RowsPostfix"));

            Assert.Contains(Harmony.GetPatchInfo(VolatilityTooltip.Target()!)!.Postfixes, p => p.owner == harmony.Id);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void Only_a_slave_with_a_volatility_gets_the_rows_under_the_games()
    {
        var postfix = typeof(VolatilityTooltip).GetMethod("RowsPostfix", BindingFlags.NonPublic | BindingFlags.Static)!;
        var who = new CharacterSnapshot(default, null, default, 0, []);

        List<(string, string)> After(CaptiveReading? reading)
        {
            var rows = new List<(string, string)> { ("Slave", "") };
            VolatilityTooltip.Read(_ => reading);
            postfix.Invoke(null, [who, rows]);
            return rows;
        }

        try
        {
            Assert.Equal(1 + VolatilityTooltip.Rows(35).Count, After(new CaptiveReading(35, 60)).Count);
            Assert.Equal(("Slave", ""), After(new CaptiveReading(35, 60))[0]);
            Assert.Single(After(new CaptiveReading(null, 60)));
            Assert.Single(After(null));
            postfix.Invoke(null, [who, null]);
        }
        finally
        {
            VolatilityTooltip.Read(_ => null);
        }
    }
}
