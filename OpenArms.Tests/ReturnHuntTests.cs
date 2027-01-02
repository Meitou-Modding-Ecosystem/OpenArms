using Meitou.Simulation;
using OpenArms.Warden;

namespace OpenArms.Tests;

public class ReturnHuntTests
{
    static readonly RaidLeader Moe = RaidLeaders.DustKingsServants;

    static World NewWorld() => new(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Only_a_man_alive_free_and_out_of_the_world_comes(bool alive, bool claimed, bool comes) =>
        Assert.Equal(comes, ReturnHunts.CanCome(alive, claimed));

    [Fact]
    public void They_hunt_the_standing_character_their_faction_hates_most()
    {
        Assert.Equal("Beep", ReturnHunts.QuarryOf([("Ada", false, 20), ("Beep", false, 30), ("Cal", true, 90)]));
        Assert.Equal("Ada", ReturnHunts.QuarryOf([("Beep", false, 30), ("Ada", false, 30)]));
        Assert.Null(ReturnHunts.QuarryOf([("Ada", false, 0), ("Cal", true, 50)]));
    }

    [Theory]
    [InlineData(0, true, 1, 24, true)]
    [InlineData(3, false, 1, 24, true)]
    [InlineData(3, true, 24, 24, true)]
    [InlineData(3, true, 1, 24, false)]
    public void A_hunt_ends_when_its_men_are_down_its_quarry_is_down_or_its_time_is_up(int able, bool quarry, double now, double due, bool over) =>
        Assert.Equal(over, ReturnHunts.Over(able, quarry, now, due));

    [Fact]
    public void A_hunt_keeps_through_a_save_without_its_platoon()
    {
        var book = new WardenBook();
        book.Hunts.Add(new Hunt { Holder = 2, Faction = 5, Leader = Moe.Key, Quarry = "Beep", Phase = HuntPhase.Chase, Due = 30.5, Platoon = 9 });
        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;

        var read = new WardenBook();
        read.Read(stream);

        var h = Assert.Single(read.Hunts);
        Assert.Equal((2, 5, Moe.Key, "Beep", HuntPhase.Chase, 30.5, -1), (h.Holder, h.Faction, h.Leader, h.Quarry, h.Phase, h.Due, h.Platoon));
        Assert.Equal(Hunt.KeyOf(Moe.Key, 2), h.Key);
    }

    [Fact]
    public void Moe_and_his_men_come_back_and_say_so()
    {
        Assert.Contains("{1}", Moe.Returning);
        Assert.Contains(Moe.Returning!, Moe.Lines());
        Assert.Null(RaidLeaders.DustPrince.Returning);
    }

    [Fact]
    public void Without_Rivalry_Core_there_is_no_link()
    {
        Assert.Null(RivalryLink.Of(null));
        Assert.Null(RivalryLink.Of(new object()));
    }

    [Fact]
    public void The_link_calls_Rivalry_Cores_grudges_queue_and_slots()
    {
        var api = new Rivalry.FakeApi();
        var link = RivalryLink.Of(api)!;
        using var world = NewWorld();
        var who = new CharacterId(4, 1);
        api.State.Grudges[(5, who)] = 42;

        Assert.Equal(42, link.Grudge(world, 5, who));
        Assert.Equal(7.5, link.TravelHours(world, 5, who));
        Assert.True(link.Propose(world, "moe@2", 5, 42, 7.5));
        Assert.True(link.Renew(world, "moe@2", 5));
        link.Release(world, "moe@2");

        Assert.Equal(new Rivalry.HostileCandidate(RivalryLink.Source, "moe@2", 5, 42, 7.5, RivalryLink.ClaimHours), api.State.Proposed);
        Assert.Equal(new Rivalry.PartyClaim(RivalryLink.Source, Rivalry.PartyKind.Hostile, "moe@2", RivalryLink.ClaimHours, 5), api.State.Claimed);
        Assert.Equal((RivalryLink.Source, "moe@2"), api.State.Released);
    }

    [Fact]
    public void A_world_Rivalry_Core_does_not_run_answers_as_without_it()
    {
        var api = new Rivalry.FakeApi { Off = true };
        var link = RivalryLink.Of(api)!;
        using var world = NewWorld();

        Assert.False(link.Propose(world, "moe@2", 5, 42, 7.5));
        Assert.Equal(0, link.Grudge(world, 5, new CharacterId(4, 1)));
    }
}
