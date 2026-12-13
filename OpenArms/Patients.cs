using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace OpenArms;

/// <summary>
/// The characters a medic is treating, or walking to treat, now (docs/open-arms.md "First aid comes first"), and the carriers of those carried.
/// The game's first aid asks its patient to stand still, or the patient's carrier while it is carried, at the urgent tier; any order wins over that
/// ask, so the mod's tasks that move people with orders (a mission's trip, Capture) hold off while their walker is wanted here. Read once per tick.
/// </summary>
public sealed class Patients
{
    /// <summary>
    /// The tick the set was read in.
    /// </summary>
    long _tick = long.MinValue;

    /// <summary>
    /// The world the set was read from.
    /// </summary>
    World? _world;

    /// <summary>
    /// The patients and their carriers as of <see cref="_tick"/>.
    /// </summary>
    HashSet<CharacterId> _sought = [];

    /// <summary>
    /// Whether a medic is treating, or walking to treat, <paramref name="who"/> or the character it carries: then it should stand still.
    /// </summary>
    public bool Sought(World world, CharacterId who)
    {
        if (!ReferenceEquals(world, _world) || world.Tick != _tick)
        {
            _sought = Of(world);
            _world = world;
            _tick = world.Tick;
        }

        return _sought.Contains(who);
    }

    /// <summary>
    /// Every character a medic is treating or walking to treat (not itself), and the carrier of each one carried.
    /// </summary>
    public static HashSet<CharacterId> Of(World world)
    {
        var table = world.Characters;
        var sought = new HashSet<CharacterId>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            ref readonly var hot = ref table.Next[slot];
            if (!hot.Alive || hot.Task != (byte)CharacterTask.Treat || table.Cold(slot) is not { } medic) continue;
            if (!table.TryResolveNext(medic.TreatTarget, out int p) || table.Cold(p) is not { } patient) continue;

            foreach (var who in Holding(table.IdOf(slot), medic.TreatTarget, patient.CarriedBy)) sought.Add(who);
        }

        return sought;
    }

    /// <summary>
    /// Who should stand still for one treatment: the patient, unless the medic treats itself, and whoever carries it, unless the carrier is the
    /// medic (it treats the one on its shoulder on an order of its own).
    /// </summary>
    public static IEnumerable<CharacterId> Holding(CharacterId medic, CharacterId patient, CharacterId carrier)
    {
        if (patient == medic) yield break;

        yield return patient;
        if (!carrier.IsNone && carrier != medic) yield return carrier;
    }
}
