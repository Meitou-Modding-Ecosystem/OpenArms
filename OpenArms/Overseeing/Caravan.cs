using System.Numerics;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// The overseer's caravan (docs/open-arms.md "Caravan"): the slaves of the pens the player sends along are let out and follow their desk's overseer
/// in formation, eating from its pack, and stay away while the player has them on a travel pole; called home, they keep following until it is
/// back by the desk. Their cage and work stay their own.
/// </summary>
public sealed class Caravan
{
    /// <summary>
    /// How near the overseer a hungry slave must be to be handed food from its pack: 10 m.
    /// </summary>
    public const float FeedReach = 100;

    /// <summary>
    /// How often, in ticks, the overseer looks over its caravan's hunger.
    /// </summary>
    public const int FeedEveryTicks = 10;

    /// <summary>
    /// Each desk's overseer while slaves of the desk are out with it, by site id, replaced whole.
    /// </summary>
    volatile IReadOnlyDictionary<string, CharacterId> _leaders = new Dictionary<string, CharacterId>();

    /// <summary>
    /// Each desk's overseer while slaves of the desk are out with it, by site id.
    /// </summary>
    public IReadOnlyDictionary<string, CharacterId> Leaders => _leaders;

    /// <summary>
    /// Marks which pens' slaves are away, takes each desk's overseer as their leader, and has it feed the hungry ones.
    /// </summary>
    public void Step(World world, OverseerBoard board, IReadOnlyList<PenSight> sights)
    {
        var leaders = new Dictionary<string, CharacterId>();
        foreach (var desk in board.Desks.Values)
        {
            var overseer = OverseerOf(world, desk.Site);
            bool home = overseer.IsNone || Distance(world, overseer, DeskAt(world, desk.Site)) <= OverseerSystem.DeskReach;
            foreach (var sight in sights.Where(s => s.Desk == desk))
            {
                bool slaveOut = !sight.Out.IsNone || !TravelPoles.Poled(world, sight.Pen).IsNone;
                sight.Pen.Away = OverseerBoard.StaysAway(sight.Pen.Follows, sight.Pen.Away, slaveOut, home);
            }

            if (!overseer.IsNone && desk.Pens.Any(p => p.Away)) leaders[desk.Site] = overseer;
        }

        _leaders = leaders;
        if (world.Tick % FeedEveryTicks == 0) Feed(world, sights, leaders);
    }

    /// <summary>
    /// The overseer hands a unit of food from its pack to each hungry slave of its caravan within <see cref="FeedReach"/>; the slave eats it by
    /// itself.
    /// </summary>
    static void Feed(World world, IReadOnlyList<PenSight> sights, Dictionary<string, CharacterId> leaders)
    {
        foreach (var sight in sights.Where(s => s.Pen.Away && s.Hungry && !s.Out.IsNone))
        {
            if (!leaders.TryGetValue(sight.Desk.Site, out var overseer) || !world.Characters.TryResolveNext(overseer, out int slot)) continue;
            if (!world.Characters.TryResolveNext(sight.Out, out int slave)) continue;
            if (Vector3.Distance(world.Characters.Next[slot].Position, world.Characters.Next[slave].Position) > FeedReach) continue;
            if (world.Characters.Cold(slot)?.Inventory is not { } carried || world.Characters.Cold(slave)?.Inventory is not { } into) continue;
            if (!Food.GiveOne(carried, into)) continue;

            world.Bark(overseer, Lines.OverseerFeed[(int)((ulong)world.Tick % (ulong)Lines.OverseerFeed.Length)]);
        }
    }

    /// <summary>
    /// A desk's overseer, or none.
    /// </summary>
    public static CharacterId OverseerOf(World world, string desk) =>
        OverseerJob.HoldersAt(world, desk) is [var slot, ..] ? world.Characters.IdOf(slot) : CharacterId.None;

    /// <summary>
    /// How far a character stands from a point; infinity when it is not in the world.
    /// </summary>
    static float Distance(World world, CharacterId who, Vector3 at) =>
        world.Characters.TryResolveNext(who, out int slot) ? Vector3.Distance(world.Characters.Next[slot].Position, at) : float.PositiveInfinity;

    /// <summary>
    /// Where a desk stands.
    /// </summary>
    static Vector3 DeskAt(World world, string desk) => world.Buildings.Find(desk)?.Position ?? Vector3.Zero;
}
