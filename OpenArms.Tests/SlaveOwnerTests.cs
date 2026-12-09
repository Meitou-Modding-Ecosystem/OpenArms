using Meitou.Simulation;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The character a slave answers to on the road (docs/open-arms.md "Owner on the road").
/// </summary>
public sealed class SlaveOwnerTests
{
    [Fact]
    public void A_slave_following_an_overseer_answers_to_the_overseer()
    {
        CharacterId overseer = new(4, 1), squadLeader = new(1, 1);

        Assert.Equal(overseer, SlaveOwners.Wanted(overseer, squadLeader));
    }

    [Fact]
    public void A_slave_at_home_answers_to_its_master_squads_leader_again()
    {
        CharacterId squadLeader = new(1, 1);

        Assert.Equal(squadLeader, SlaveOwners.Wanted(null, squadLeader));
    }
}
