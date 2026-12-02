using System.Numerics;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Production;

namespace OpenArms.Captivity;

/// <summary>
/// The work the guards set slaves to (docs/open-arms.md "The first day" and "Daily work"), found by what each machine does, so modded towns work
/// too: an iron, copper or stone deposit for the first day's dig; a farm, a well, a mine or a labouring building for daily work.
/// </summary>
public static class CaptiveWork
{
    /// <summary>
    /// The ores the first day's dig takes.
    /// </summary>
    static readonly string[] Ores = ["iron", "copper", "stone"];

    /// <summary>
    /// How near its machine a slave must be to be set to it: 30 m.
    /// </summary>
    public const float NodeReach = 300;

    /// <summary>
    /// The nearest deposit of iron, copper or stone within <see cref="CaptivityRules.DigReach"/> of a point that no other faction owns, or null.
    /// </summary>
    public static string? Deposit(CaptiveWorld cw, Vector3 at, int owner) => Usable(cw, owner)
        .Where(m => IsMine(m) && Ore(cw, m) is { } ore && Ores.Any(o => ore.Contains(o, StringComparison.OrdinalIgnoreCase)))
        .Where(m => Vector3.Distance(m.Position, at) <= CaptivityRules.DigReach)
        .OrderBy(m => Vector3.DistanceSquared(m.Position, at))
        .Select(m => m.Site)
        .FirstOrDefault();

    /// <summary>
    /// The day's job round a point: one of the four nearest farms, wells, mines or labouring buildings within
    /// <see cref="CaptivityRules.WorkReach"/>, picked by the day; null when the town has none.
    /// </summary>
    public static string? Job(CaptiveWorld cw, Vector3 at, int owner, long day)
    {
        var near = Usable(cw, owner)
            .Where(IsJob)
            .Where(m => Vector3.Distance(m.Position, at) <= CaptivityRules.WorkReach)
            .OrderBy(m => Vector3.DistanceSquared(m.Position, at))
            .ThenBy(m => m.Site, StringComparer.Ordinal)
            .Take(4)
            .ToList();
        return near.Count == 0 ? null : near[(int)((ulong)day % (ulong)near.Count)].Site;
    }

    /// <summary>
    /// How many units of the machine's output a character carries.
    /// </summary>
    public static int Carried(CaptiveWorld cw, CharacterCold c, string site)
    {
        if (cw.World.Machines.Find(site)?.Data.Output is not { } output || c.Inventory is not { } inventory) return 0;

        return inventory.Searched(false).Where(i => i.Record == output.Item).Sum(i => i.Quantity);
    }

    /// <summary>
    /// Moves the machine's output a slave carries to a guard.
    /// </summary>
    public static void HandOver(CaptiveWorld cw, CharacterCold slave, CharacterCold guard, string site)
    {
        if (cw.World.Machines.Find(site)?.Data.Output is not { } output) return;
        if (slave.Inventory is not { } from || guard.Inventory is not { } to) return;

        CaptiveWorld.Move(from, to, from.Searched(false).Where(i => i.Record == output.Item));
    }

    /// <summary>
    /// Sets a slave to its machine: it walks there first, then works it.
    /// </summary>
    public static void SetTo(CaptiveWorld cw, Found slave, string site)
    {
        if (cw.World.Machines.Find(site) is not { } machine) return;
        if (slave.Cold is { Operating: true } c && c.OperateSite == site) return;

        if (Vector3.Distance(slave.At, machine.Position) > NodeReach) cw.Walk(slave.Id, machine.Position);
        else cw.Work(slave.Id, site);
    }

    /// <summary>
    /// The machines of the owner's or of nobody.
    /// </summary>
    static IEnumerable<Machine> Usable(CaptiveWorld cw, int owner) => cw.World.Machines.All.Where(m => Free(cw, m, owner));

    /// <summary>
    /// Whether a machine stands and belongs to the owner or nobody (a natural deposit has no building).
    /// </summary>
    static bool Free(CaptiveWorld cw, Machine m, int owner)
    {
        if (cw.World.Buildings.Find(m.Site) is not { } building) return m.Data.Function == MachineData.NaturalMineFunction;

        return !building.Destroyed && (building.Owner < 0 || building.Owner == owner);
    }

    /// <summary>
    /// Whether a machine digs.
    /// </summary>
    static bool IsMine(Machine m) => m.Data.Function is MachineData.MineFunction or MachineData.NaturalMineFunction;

    /// <summary>
    /// Whether a machine is a slave's day's work: a farm, a well, a mine or a refinery.
    /// </summary>
    static bool IsJob(Machine m) => m.Data.Farm is not null || IsMine(m)
        || m.Data.Function is MachineData.RainCollectorFunction or MachineData.RefineryFunction;

    /// <summary>
    /// The name of what a machine puts out, or null.
    /// </summary>
    static string? Ore(CaptiveWorld cw, Machine m) => m.Data.Output is { } output ? cw.Population.Items.Db.Find(output.Item)?.Name : null;
}
