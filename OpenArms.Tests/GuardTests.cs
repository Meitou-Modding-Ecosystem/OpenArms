using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// The caravan guard job (docs/open-arms.md "Caravan guards"): its offer on the desk, its number, and its places in Fiefdom.
/// </summary>
public sealed class GuardTests
{
    [Fact]
    public void The_desk_offers_the_caravan_guard_job()
    {
        var offer = GuardJob.Offer();

        Assert.Equal(GuardJob.Type, offer.Type);
        Assert.Equal([DeskRecords.Desk], offer.Buildings);
        Assert.Equal("Work as: Caravan guard", offer.Caption);
    }

    [Fact]
    public void The_job_type_is_listed_in_the_readme()
    {
        Assert.Contains((int)GuardJob.Type, NumbersTests.Listed());
    }

    [Fact]
    public void Without_Fiefdom_the_guard_places_stay_on_the_desks_menu()
    {
        Assert.False(GuardJob.RegisterWithFiefdom());
    }
}
