using Meitou.Simulation.Crime;
using OpenArms.Captivity;

namespace OpenArms.Tests;

/// <summary>
/// No bounty for a slave fighting back while its owners punish it (docs/open-arms.md "No bounty").
/// </summary>
public sealed class PunishmentTests
{
    [Theory]
    [InlineData(4, 4, true)]
    [InlineData(5, 4, false)]
    [InlineData(-1, 4, false)]
    public void Only_a_crime_against_its_owners_is_dropped(int victim, int owner, bool spared) =>
        Assert.Equal(spared, Punishment.Spared(victim, owner));

    [Fact]
    public void Bounties_raised_during_the_punishment_go_back_and_older_ones_stay()
    {
        var ledger = new BountyLedger();
        var old = ledger.Get(1, "Holy Nation");
        old.Amount = 300;
        old.Crimes = 2;
        var before = Punishment.Snapshot(ledger);

        old.Amount = 800;
        old.Crimes = 6;
        ledger.Get(2, "United Cities").Amount = 500;
        Punishment.Restore(ledger, before);

        var left = Assert.Single(ledger.Entries);
        Assert.Equal((1, 300, 2), (left.Faction, left.Amount, left.Crimes));
    }

    [Fact]
    public void A_bounty_paid_off_during_the_punishment_is_not_put_back()
    {
        var ledger = new BountyLedger();
        ledger.Get(1, "Holy Nation").Amount = 300;
        var before = Punishment.Snapshot(ledger);

        ledger.Entries[0].Amount = 100;
        Punishment.Restore(ledger, before);

        Assert.Equal(100, ledger.Entries[0].Amount);
    }

    [Fact]
    public void A_cell_is_held_off_the_gatherers_for_half_a_minute_from_each_step() =>
        Assert.Equal(1000 + 900, CaptivitySystem.HoldUntil(1000, 1f / 30));
}
