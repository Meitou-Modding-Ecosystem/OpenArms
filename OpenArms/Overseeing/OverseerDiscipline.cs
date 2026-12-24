using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// An overseer beating a desk's slave that misbehaves (docs/open-arms.md "Overseer desk"): one whispering of a rebellion it overhears, which ends
/// the plot, and one whose volatility is past the rebellion threshold, at most once a game day each. The beating ends with the slave down; the
/// knockout and the damage bring its volatility and resistance down by the ledger's own rules.
/// </summary>
public sealed class OverseerDiscipline
{
    #region State

    /// <summary>
    /// How near the overseer a slave must be for it to notice: the ledger's overseer reach, 30 m.
    /// </summary>
    public const float Reach = CaptiveRules.OverseerReach;

    /// <summary>
    /// How far from the desk a beating goes on: the desk's reach, 100 m.
    /// </summary>
    public const float DeskReach = OverseerSystem.DeskReach;

    /// <summary>
    /// Game hours before the same slave is beaten again for its temper.
    /// </summary>
    public const double AgainHours = 24;

    /// <summary>
    /// Game hours a beating may last before the overseer gives up.
    /// </summary>
    public const double GiveUpHours = 1;

    /// <summary>
    /// The game's obedient slave state.
    /// </summary>
    const byte Obedient = 1;

    /// <summary>
    /// What an overseer is beating now.
    /// </summary>
    readonly Dictionary<CharacterId, Beating> _beating = [];

    /// <summary>
    /// When each slave, by lasting id, was last beaten.
    /// </summary>
    readonly Dictionary<ulong, double> _beaten = [];

    /// <summary>
    /// The slaves being beaten now, by lasting id.
    /// </summary>
    public IEnumerable<ulong> Beaten => _beating.Values.Select(b => b.Id);

    /// <summary>
    /// One beating: the slave, its lasting id, where its desk stands, and when it started.
    /// </summary>
    readonly record struct Beating(CharacterId Slave, ulong Id, Vector3 DeskAt, double Since);

    #endregion

    #region Rules

    /// <summary>
    /// Why a slave deserves a beating now: a plot it whispers, or a temper past the rebellion threshold not beaten in a day; none otherwise.
    /// </summary>
    public static Misdeed Of(bool whispering, double volatility, double hoursSinceBeaten)
    {
        if (whispering) return Misdeed.Plotting;
        if (volatility > CaptiveRules.RebellionThreshold && hoursSinceBeaten >= AgainHours) return Misdeed.Temper;

        return Misdeed.None;
    }

    /// <summary>
    /// Whether a beating is over: the slave down, gone from the desk's reach, back in a cage, or beaten too long.
    /// </summary>
    public static bool Over(bool down, bool alive, bool caged, float fromDesk, double hours) =>
        down || !alive || caged || fromDesk > DeskReach || hours >= GiveUpHours;

    #endregion

    #region Ticking

    /// <summary>
    /// Ends the beatings that are over and starts new ones for the overseers on their rounds.
    /// </summary>
    /// <param name="overseers">The overseers on their rounds and not on a chase.</param>
    /// <param name="unrest">What a slave in unrest is doing, by lasting id.</param>
    /// <param name="quell">Ends a slave's plot, by lasting id.</param>
    public void Step(World world, OverseerBoard board, CaptiveLedger ledger, IReadOnlySet<CharacterId> overseers, Func<ulong, string?> unrest,
        Func<ulong, bool> quell)
    {
        foreach (var (overseer, beating) in _beating.ToList()) Follow(world, overseer, beating);

        foreach (var desk in board.Desks.Values)
        {
            if (world.Buildings.Find(desk.Site) is not { Destroyed: false } site) continue;
            if (OverseerJob.HoldersAt(world, desk.Site) is not [var slot, ..]) continue;

            var overseer = world.Characters.IdOf(slot);
            if (!overseers.Contains(overseer) || _beating.ContainsKey(overseer)) continue;

            Look(world, site.Position, overseer, desk, ledger, unrest, quell);
        }
    }

    /// <summary>
    /// An overseer looks over its desk's slaves near it and goes after the first that misbehaves.
    /// </summary>
    void Look(World world, Vector3 deskAt, CharacterId overseer, Desk desk, CaptiveLedger ledger, Func<ulong, string?> unrest, Func<ulong, bool> quell)
    {
        if (!world.Characters.TryResolveNext(overseer, out int slot)) return;

        var at = world.Characters.Next[slot].Position;
        foreach (var pen in desk.Pens)
        {
            if (Slave(world, pen, Missions.FactionOf(world, desk)) is not { } slave || Vector3.Distance(slave.At, at) > Reach || Vector3.Distance(slave.At, deskAt) > DeskReach) continue;

            bool whispering = unrest(pen.Slave) == Rebellion.RebellionSystem.Whispering;
            double since = _beaten.TryGetValue(pen.Slave, out double last) ? world.GameHours - last : double.PositiveInfinity;
            var misdeed = Of(whispering, ledger.Find(pen.Slave)?.Volatility ?? 0, since);
            if (misdeed == Misdeed.None) continue;

            if (misdeed == Misdeed.Plotting) quell(pen.Slave);
            Begin(world, overseer, new Beating(slave.Id, pen.Slave, deskAt, world.GameHours), misdeed);
            return;
        }
    }

    /// <summary>
    /// The overseer calls the slave out and attacks it.
    /// </summary>
    void Begin(World world, CharacterId overseer, Beating beating, Misdeed misdeed)
    {
        _beating[overseer] = beating;
        _beaten[beating.Id] = world.GameHours;
        world.Bark(overseer, ModText.Get(Pick(misdeed == Misdeed.Plotting ? Lines.OverseerOverhears : Lines.OverseerPunish, world.Tick)));
        world.GiveOrder(overseer, TaskType.UnprovokedFocusedMeleeAttack, beating.Slave);
    }

    /// <summary>
    /// Keeps a beating going until it is over, then stands the overseer down so its rounds go on.
    /// </summary>
    void Follow(World world, CharacterId overseer, Beating beating)
    {
        var table = world.Characters;
        bool overseerUp = table.TryResolveNext(overseer, out int slot) && table.Next[slot].Alive;
        bool alive = table.TryResolveNext(beating.Slave, out int s) && table.Next[s].Alive;
        var cold = alive ? table.Cold(s) : null;
        bool down = cold?.Medical is { Unconscious: true } or { Crawling: true };
        float fromDesk = alive ? Vector3.Distance(table.Next[s].Position, beating.DeskAt) : float.PositiveInfinity;

        if (overseerUp && !Over(down, alive, cold?.IsImprisoned ?? true, fromDesk, world.GameHours - beating.Since))
        {
            if (table.Cold(slot)?.Running is not { Row: TaskType.UnprovokedFocusedMeleeAttack } run || run.Target != beating.Slave)
                world.GiveOrder(overseer, TaskType.UnprovokedFocusedMeleeAttack, beating.Slave);
            return;
        }

        _beating.Remove(overseer);
        if (overseerUp && table.Cold(slot)?.Running is { Row: TaskType.UnprovokedFocusedMeleeAttack }) TaskStart.Stand(table, slot);
        if (overseerUp && down) world.Bark(overseer, ModText.Get(Pick(Lines.OverseerCaught, world.Tick)));
    }

    /// <summary>
    /// A pen's slave out of its cage, an obedient slave of the desk's <paramref name="faction"/>, if alive.
    /// </summary>
    static (CharacterId Id, Vector3 At)? Slave(World world, Pen pen, int faction)
    {
        var table = world.Characters;
        var id = pen.Slave == 0 ? CharacterId.None : world.LastingIds.Find(new LastingId(pen.Slave));
        if (id.IsNone || !table.TryResolveNext(id, out int slot) || !table.Next[slot].Alive) return null;
        if (table.Cold(slot) is not { SlaveState: Obedient, IsImprisoned: false } c || c.SlaveOwner != faction) return null;
        if (c.Medical is { Unconscious: true } or { Crawling: true }) return null;

        return (id, table.Next[slot].Position);
    }

    /// <summary>
    /// One of a few lines, picked by the tick.
    /// </summary>
    static string Pick(string[] lines, long tick) => lines[(int)((ulong)tick % (ulong)lines.Length)];

    #endregion
}

/// <summary>
/// Why an overseer beats a slave.
/// </summary>
public enum Misdeed
{
    /// <summary>
    /// Nothing.
    /// </summary>
    None,

    /// <summary>
    /// Whispering of a rebellion the overseer overhears.
    /// </summary>
    Plotting,

    /// <summary>
    /// A volatility past the rebellion threshold.
    /// </summary>
    Temper,
}
