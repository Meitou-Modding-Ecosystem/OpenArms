using Meitou.Simulation;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;

namespace OpenArms.Capturing;

/// <summary>
/// The player gives a Capture job to <paramref name="Characters"/>: those carrying shackles, or every one of them with Shift (they fetch shackles
/// from a desk). With no <paramref name="Site"/> it is Capture, and a downed <paramref name="Target"/> is taken first; with one, Capture in Town
/// round that cage, pole or desk of the player's.
/// </summary>
public sealed record CaptureCommand(IReadOnlyList<CharacterId> Characters, CharacterId Target, bool Shift, string? Site = null) : SimCommand,
    IPausedCommand;

/// <summary>
/// What the Capture menu row reads, replaced whole after each look: the player's characters carrying shackles, and the downed hostiles a capturer
/// could shackle.
/// </summary>
/// <param name="Armed">The player's characters carrying shackles.</param>
/// <param name="Downed">The downed hostiles in no shackles.</param>
public sealed record CaptureView(IReadOnlySet<CharacterId> Armed, IReadOnlySet<CharacterId> Downed)
{
    /// <summary>
    /// Nothing to show.
    /// </summary>
    public static CaptureView Empty { get; } = new(new HashSet<CharacterId>(), new HashSet<CharacterId>());

    /// <summary>
    /// The prisoners in the player's cages and poles, for Take Out.
    /// </summary>
    public IReadOnlySet<CharacterId> Caged { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// The ids of the player's occupied cages and poles and of their buildings, for Take Out.
    /// </summary>
    public IReadOnlySet<string> Occupied { get; init; } = new HashSet<string>();
}

/// <summary>
/// The Capture jobs' system (docs/open-arms.md "Capturing"): registers the jobs, gives them from the menu rows, steps the capturers and publishes
/// what the rows read.
/// </summary>
/// <param name="data">The running world's population data.</param>
/// <param name="holding">The cage and pole records captives go in (<see cref="CaptureCages.Records"/>).</param>
public sealed class CaptureSystem(PopulationData? data, IReadOnlySet<string> holding, Func<CaptureSettings> settings,
    Func<IReadOnlySet<string>>? reserved = null)
    : ITickSystem, IPausedCommandHandler, IChooserOwner
{
    #region State

    /// <summary>
    /// Ticks between the views.
    /// </summary>
    public const int ViewEveryTicks = 15;

    /// <summary>
    /// The job.
    /// </summary>
    readonly CaptureJob _job = new(() => data, holding, settings, reserved);

    /// <summary>
    /// Take Out.
    /// </summary>
    readonly TakeOut _takeOut = new();

    /// <summary>
    /// What the menu row reads.
    /// </summary>
    volatile CaptureView _view = CaptureView.Empty;

    /// <summary>
    /// What the menu row reads.
    /// </summary>
    public CaptureView View => _view;

    #endregion

    #region Ticks

    /// <summary>
    /// Registers the jobs' contributor.
    /// </summary>
    public void Register(ChooserRegistry chooser)
    {
        chooser.Jobs(CaptureRules.Type, _job);
        chooser.Jobs(CaptureRules.TownType, _job);
    }

    /// <summary>
    /// Steps the capturers; publishes the view every <see cref="ViewEveryTicks"/>.
    /// </summary>
    public void SlowWorld(World world)
    {
        _job.Step(world);
        _takeOut.Step(world);
        if (world.Tick % ViewEveryTicks == 0) Publish(world);
    }

    /// <summary>
    /// The menu row's commands, paused or not.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        bool any = false;
        foreach (var command in commands.OfType<CaptureCommand>())
        {
            Give(world, command);
            any = true;
        }

        foreach (var command in commands.OfType<TakeOutCommand>()) _takeOut.Give(world, command);

        if (any) Publish(world);
    }

    #endregion

    #region Giving

    /// <summary>
    /// Gives the job to each of the player's people the command names that may take it, pointed at its target; it takes the place of the other
    /// Capture job, or of Capture in Town on another building.
    /// </summary>
    void Give(World world, CaptureCommand command)
    {
        if (command.Site is { } site && !Owned(world, site, command)) return;

        var job = command.Site is null ? PermaJob.Untargeted(CaptureRules.Type) : new PermaJob(CaptureRules.TownType, command.Site);
        var table = world.Characters;
        foreach (var id in command.Characters)
        {
            if (!table.TryResolveNext(id, out int slot) || table.Cold(slot) is not { IsPlayer: true, Animal: null } c) continue;
            if (!command.Shift && !CaptureScan.CarriesAny(c)) continue;

            _job.PointAt(id, command.Target);
            c.Jobs.RemoveAll(j => CaptureRules.IsJob(j.Type) && j != job);
            if (!c.Jobs.Contains(job)) c.Jobs.Add(job);
            c.Orders |= Meitou.Simulation.Player.CharacterOrders.Jobs;
            DecisionSystem.Request(world, slot);
        }
    }

    /// <summary>
    /// Whether a building or cage of id <paramref name="site"/> is owned by the faction of the seat that sent <paramref name="command"/> (the host's
    /// for a command with no seat).
    /// </summary>
    static bool Owned(World world, string site, SimCommand command)
    {
        int faction = world.Players.SeatOf(command) is { Faction.Index: >= 0 and var f } ? f : world.Player.Faction;
        if (faction < 0) return false;
        if (world.Buildings.Find(site) is { } building) return building.Owner == faction;

        return world.Fixtures.Find(site) is { Owner: var owner } && owner == faction;
    }

    #endregion

    #region View

    /// <summary>
    /// The player's characters carrying shackles and the downed hostiles.
    /// </summary>
    void Publish(World world)
    {
        var armed = new HashSet<CharacterId>();
        var downed = new HashSet<CharacterId>();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { } c) continue;

            if (c.IsPlayer)
            {
                if (CaptureScan.CarriesAny(c)) armed.Add(table.IdOf(s));
            }
            else if (data is not null && CaptureScan.Downed(world, data, c)) downed.Add(table.IdOf(s));
        }

        var (caged, occupied) = Cages(world);
        _view = new CaptureView(armed, downed) { Caged = caged, Occupied = occupied };
    }

    /// <summary>
    /// The prisoners in the player's cages and poles, and the ids of those cages and poles and of their buildings.
    /// </summary>
    static (HashSet<CharacterId> Caged, HashSet<string> Occupied) Cages(World world)
    {
        var caged = new HashSet<CharacterId>();
        var occupied = new HashSet<string>();
        foreach (var cage in world.Fixtures.All)
        {
            if (cage.Kind != FixtureKind.Cage || cage.Occupant.IsNone || !Played.Faction(world, cage.Owner)) continue;

            caged.Add(cage.Occupant);
            occupied.Add(cage.Id);
            occupied.Add(cage.Building);
        }

        return (caged, occupied);
    }

    #endregion
}
