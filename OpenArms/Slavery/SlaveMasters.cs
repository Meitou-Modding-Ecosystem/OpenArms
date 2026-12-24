using System.Numerics;
using Meitou.Simulation;

namespace OpenArms.Slavery;

/// <summary>
/// Gives a let-out slave a master squad (docs/open-arms.md "Enslaving and gear"). The game tags a slave (state 1) with no master squad as escaped
/// as soon as it is out of an owned cage, and one whose master's leader is more than about 350 m away outside every town (engine
/// <c>ArrestSystem.EscapeFarFromOwner</c>). A slave the player's faction lets out to work therefore obeys the squad of whoever let it out.
/// </summary>
public static class SlaveMasters
{
    /// <summary>
    /// The master a slave keeps: its own when that squad is in the world with a living leader, else <paramref name="fallback"/> (-1: none).
    /// </summary>
    public static int Pick(int current, bool currentLed, int fallback) => current >= 0 && currentLed ? current : fallback;

    /// <summary>
    /// Makes <paramref name="squad"/> the slave's master unless it already has one that is led.
    /// </summary>
    public static void Hold(World world, CharacterCold slave, int squad) =>
        slave.SlaveMaster = Pick(slave.SlaveMaster, Led(world, slave.SlaveMaster), squad);

    /// <summary>
    /// The squad of the living player character of <paramref name="faction"/> (the slave's owner) nearest <paramref name="at"/>, or -1: in a
    /// shared game a slave never obeys another clan's squad.
    /// </summary>
    public static int NearestPlayerSquad(World world, Vector3 at, int faction)
    {
        var table = world.Characters;
        int best = -1;
        float nearest = float.MaxValue;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true, SquadId: >= 0 } c || c.Faction != faction) continue;

            float distance = Vector3.DistanceSquared(table.Next[slot].Position, at);
            if (distance >= nearest) continue;

            (best, nearest) = (c.SquadId, distance);
        }

        return best;
    }

    /// <summary>
    /// Whether a squad is in the world with a living leader.
    /// </summary>
    static bool Led(World world, int squad) =>
        squad >= 0 && world.Squads.Find(squad) is { } s && !s.Leader.IsNone && world.Characters.IsAlive(s.Leader);
}
