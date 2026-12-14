using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace OpenArms.Tests;

/// <summary>
/// The mod's tasks hold off while a medic treats their walker or the one it carries (docs/open-arms.md "First aid comes first").
/// </summary>
public sealed class PatientTests
{
    static readonly CharacterId Medic = new(1, 1), Patient = new(2, 1), Carrier = new(3, 1);

    [Fact]
    public void A_treated_character_and_its_carrier_stand_still() =>
        Assert.Equal([Patient, Carrier], Patients.Holding(Medic, Patient, Carrier));

    [Fact]
    public void A_patient_on_nobodys_shoulder_stands_still_alone() =>
        Assert.Equal([Patient], Patients.Holding(Medic, Patient, CharacterId.None));

    [Fact]
    public void A_medic_treating_itself_holds_nobody_still() =>
        Assert.Empty(Patients.Holding(Medic, Medic, CharacterId.None));

    [Fact]
    public void A_carrier_treating_the_one_it_carries_keeps_its_own_order() =>
        Assert.Equal([Patient], Patients.Holding(Carrier, Patient, Carrier));

    [Fact]
    public void A_medic_walking_to_a_carried_captive_holds_the_captive_and_its_carrier()
    {
        using var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var table = world.Characters;
        var carrier = table.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Taban" }, 0);
        var captive = table.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Hungry Bandit", CarriedBy = carrier }, 0);
        var medic = table.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Miu", TreatTarget = captive }, 0);
        var idle = table.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Scurl", TreatTarget = carrier }, 0);

        Assert.Empty(Patients.Of(world));

        Assert.True(table.TryResolveNext(medic, out int slot));
        table.Next[slot].Task = (byte)CharacterTask.Treat;
        var sought = Patients.Of(world);

        Assert.Equal(new HashSet<CharacterId> { captive, carrier }, sought);
        Assert.DoesNotContain(medic, sought);
        Assert.DoesNotContain(idle, sought);
    }
}
