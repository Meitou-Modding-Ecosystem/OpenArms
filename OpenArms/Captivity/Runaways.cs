using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Player;

namespace OpenArms.Captivity;

/// <summary>
/// Meeting up again (docs/open-arms.md "Revolt"): slaves who broke out in the player's revolt make their own way to the Hub, slowly, sneaking whenever
/// they see enemies (on a map without the Hub, to the nearest town not hostile to them). When a player character catches up with one, it walks over
/// and offers to join the player's squad, with no recruitment talk.
/// </summary>
public sealed class Runaways
{
    #region Fields

    /// <summary>
    /// How far a runaway sees enemies: 50 m.
    /// </summary>
    public const float SightReach = 500;

    /// <summary>
    /// Game hours between a runaway's orders.
    /// </summary>
    public const double OrderHours = 0.5;

    /// <summary>
    /// The runaways who offered to join, each with the player character it walked to (not saved: after a load they offer again).
    /// </summary>
    readonly Dictionary<ulong, CharacterId> _offered = [];

    /// <summary>
    /// The game hour of each runaway's next order.
    /// </summary>
    readonly Dictionary<ulong, double> _next = [];

    /// <summary>
    /// The runaways offering to join now, by character, with the player character each offers to.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, CharacterId> Offering(CaptiveWorld cw) => _offered
        .Select(o => (Slave: cw.ByLasting(o.Key), Player: o.Value))
        .Where(o => o.Slave is not null)
        .ToDictionary(o => o.Slave!.Value.Id, o => o.Player);

    #endregion

    #region Steps

    /// <summary>
    /// Each runaway's step: gone ones are dropped, one a player character caught up with offers to join, the rest walk on.
    /// </summary>
    public void Step(CaptiveWorld cw, IDictionary<ulong, ulong> runaways)
    {
        foreach (ulong id in runaways.Keys.ToList())
        {
            if (cw.ByLasting(id) is not { Cold.IsPlayer: false } runaway)
            {
                Forget(runaways, id);
                continue;
            }

            if (CaptiveWorld.Nearest(Players(cw, runaway.At), runaway.At) is { } player) Meet(cw, id, runaway, player);
            else Travel(cw, id, runaway);
        }
    }

    /// <summary>
    /// The player takes a runaway who offered into its squad.
    /// </summary>
    public bool Join(CaptiveWorld cw, IDictionary<ulong, ulong> runaways, CharacterId slave, CharacterId player)
    {
        ulong id = cw.Lasting(slave);
        if (!_offered.ContainsKey(id) || cw.Resolve(player) is not { Cold.SquadId: >= 0 } who) return false;
        if (Guards.Population(cw.World) is not { } population || !population.JoinPlayerSquad(cw.World, slave, who.Cold.SquadId)) return false;

        Forget(runaways, id);
        return true;
    }

    /// <summary>
    /// A runaway leaves the book.
    /// </summary>
    void Forget(IDictionary<ulong, ulong> runaways, ulong id)
    {
        runaways.Remove(id);
        _offered.Remove(id);
        _next.Remove(id);
    }

    /// <summary>
    /// The player characters within meeting reach of a point.
    /// </summary>
    static IEnumerable<Found> Players(CaptiveWorld cw, Vector3 at) =>
        cw.All().Where(f => f.Cold.IsPlayer && f.Cold.SlaveState == 0 && Vector3.Distance(f.At, at) <= CaptivityRules.MeetReach);

    /// <summary>
    /// Caught up with: the runaway walks over and offers to join, once.
    /// </summary>
    void Meet(CaptiveWorld cw, ulong id, Found runaway, Found player)
    {
        runaway.Cold.Orders &= ~CharacterOrders.Sneak;
        if (Vector3.Distance(runaway.At, player.At) > CaptiveWorld.UseReach) cw.Walk(runaway.Id, player.At);
        if (_offered.ContainsKey(id)) return;

        _offered[id] = player.Id;
        cw.Bark(runaway.Id, CaptiveWorld.Pick(CaptivityLines.JoinOffer, id));
    }

    /// <summary>
    /// On the road to the Hub, sneaking while enemies are in sight.
    /// </summary>
    void Travel(CaptiveWorld cw, ulong id, Found runaway)
    {
        _offered.Remove(id);
        if (EnemyInSight(cw, runaway)) runaway.Cold.Orders |= CharacterOrders.Sneak;
        else runaway.Cold.Orders &= ~CharacterOrders.Sneak;

        if (cw.Now < _next.GetValueOrDefault(id) || runaway.Cold.Running?.Row == TaskType.MoveCusOrdered) return;

        _next[id] = cw.Now + OrderHours;
        if (Haven(cw, runaway) is { } haven) cw.Walk(runaway.Id, haven);
    }

    /// <summary>
    /// Whether anyone hostile to the runaway stands within sight.
    /// </summary>
    static bool EnemyInSight(CaptiveWorld cw, Found runaway) => cw.All().Any(f => f.Slot != runaway.Slot && !CaptiveWorld.Down(f.Cold)
        && Vector3.Distance(f.At, runaway.At) <= SightReach && Hostile(cw, f.Cold.Faction, runaway.Cold.Faction));

    /// <summary>
    /// Whether two factions are hostile; a character or town of no faction is hostile to nobody.
    /// </summary>
    static bool Hostile(CaptiveWorld cw, int a, int b) => a >= 0 && b >= 0 && cw.Population.Relations.IsHostile(a, b);

    /// <summary>
    /// Where the runaway heads: the Hub, else the nearest town not hostile to it.
    /// </summary>
    static Vector3? Haven(CaptiveWorld cw, Found runaway)
    {
        var towns = cw.Towns();
        if (towns.FirstOrDefault(t => t.Name == CaptivityRules.Hub) is { Name: not null } hub) return cw.TownAt(hub.Site);

        var at = new Vector2(runaway.At.X, runaway.At.Z);
        var safe = towns
            .Where(t => !Hostile(cw, cw.TownFaction(t.Site), runaway.Cold.Faction))
            .OrderBy(t => Vector2.DistanceSquared(t.At, at))
            .Select(t => (int?)t.Site)
            .FirstOrDefault();
        return safe is { } site ? cw.TownAt(site) : null;
    }

    #endregion
}
