using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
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
    /// The slaves out with each desk's caravan, by site id, replaced whole.
    /// </summary>
    volatile IReadOnlyDictionary<string, IReadOnlyList<CharacterId>> _slaves = new Dictionary<string, IReadOnlyList<CharacterId>>();

    /// <summary>
    /// The slaves out with each desk's caravan while it is out (let out, away with it and not on loan), by site id: its guards protect them.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<CharacterId>> Slaves => _slaves;

    /// <summary>
    /// The site each overseer was told to work with its caravan, kept while it walks there or works it.
    /// </summary>
    readonly Dictionary<CharacterId, string> _assigned = [];

    /// <summary>
    /// The site each desk's overseer works with its caravan now, by desk site id, replaced whole.
    /// </summary>
    volatile IReadOnlyDictionary<string, string> _nodes = new Dictionary<string, string>();

    /// <summary>
    /// The site each desk's overseer works with its caravan now, by desk site id: its slaves work it too.
    /// </summary>
    public IReadOnlyDictionary<string, string> Nodes => _nodes;

    /// <summary>
    /// Sends an overseer leading a caravan to work a site; its slaves work it as long as it does.
    /// </summary>
    public void Assign(World world, CharacterId overseer, string site)
    {
        if (!_leaders.Values.Contains(overseer)) return;

        world.GiveOrder(overseer, TaskType.OperateMachinery, site: site);
        _assigned[overseer] = site;
    }

    /// <summary>
    /// Marks which pens' slaves are away, takes each desk's overseer as their leader, and has it feed the hungry ones.
    /// </summary>
    public void Step(World world, OverseerBoard board, IReadOnlyList<PenSight> sights)
    {
        var leaders = new Dictionary<string, CharacterId>();
        var slaves = new Dictionary<string, IReadOnlyList<CharacterId>>();
        foreach (var desk in board.Desks.Values)
        {
            var overseer = OverseerOf(world, desk.Site);
            bool home = overseer.IsNone || Distance(world, overseer, DeskAt(world, desk.Site)) <= OverseerSystem.DeskReach;
            foreach (var sight in sights.Where(s => s.Desk == desk))
            {
                bool slaveOut = !sight.Out.IsNone || !TravelPoles.Poled(world, sight.Pen).IsNone;
                sight.Pen.Away = !sight.Pen.OnLoan && OverseerBoard.StaysAway(desk.Goes(sight.Pen), sight.Pen.Away, slaveOut, home);
            }

            if (overseer.IsNone || !desk.Pens.Any(p => p.Away)) continue;

            leaders[desk.Site] = overseer;
            slaves[desk.Site] = [.. sights.Where(s => s.Desk == desk && s.Pen.Away && !s.Pen.OnLoan && !s.Out.IsNone).Select(s => s.Out)];
        }

        _leaders = leaders;
        _slaves = slaves;
        _nodes = Work(world, leaders);
        if (world.Tick % FeedEveryTicks == 0) Feed(world, sights, leaders);
    }

    /// <summary>
    /// The sites the leaders work now; an overseer that neither works nor walks to its site any more drops it.
    /// </summary>
    Dictionary<string, string> Work(World world, Dictionary<string, CharacterId> leaders)
    {
        var nodes = new Dictionary<string, string>();
        foreach (var (overseer, site) in _assigned.ToList())
        {
            var cold = world.Characters.TryResolveNext(overseer, out int slot) ? world.Characters.Cold(slot) : null;
            var state = OverseerBoard.WorkState(leaders.ContainsValue(overseer), cold is { Operating: true } && cold.OperateSite == site,
                cold?.Running is { Row: TaskType.OperateMachinery } run && run.Site == site);
            if (state == CaravanWork.Dropped) _assigned.Remove(overseer);
            if (state != CaravanWork.Working) continue;

            foreach (var (desk, leader) in leaders.Where(l => l.Value == overseer)) nodes[desk] = site;
        }

        return nodes;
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

            world.Bark(overseer, ModText.Get(Lines.OverseerFeed[(int)((ulong)world.Tick % (ulong)Lines.OverseerFeed.Length)]));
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
