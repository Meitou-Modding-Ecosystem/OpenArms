using System.Reflection;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace OpenArms.Overseeing;

/// <summary>
/// The caravan guard job (docs/open-arms.md "Caravan guards"): a character given it at a desk follows the desk's overseer while its caravan is out,
/// staying among the slaves, and fights whoever attacks the overseer, a slave of the caravan or itself, as the game's Bodyguard job does for the
/// one it guards (<see cref="FollowDefence"/>); with the caravan home it does whatever else it would. Fiefdom gives a desk three guard places in
/// its Work tab.
/// </summary>
/// <param name="leaders">Each desk's overseer while its caravan is out, by site id.</param>
/// <param name="slaves">The slaves out with each desk's caravan, by site id.</param>
public sealed class GuardJob(Func<IReadOnlyDictionary<string, CharacterId>> leaders,
    Func<IReadOnlyDictionary<string, IReadOnlyList<CharacterId>>>? slaves = null) : IJobSource
{
    #region State

    /// <summary>
    /// The job's type (README "Numbers"), also its act-out's row.
    /// </summary>
    public static readonly TaskType Type = (TaskType)5229;

    /// <summary>
    /// The job's name in the jobs panel.
    /// </summary>
    public static readonly string Name = ModText.Mark("Caravan guard");

    /// <summary>
    /// How many guard places Fiefdom gives each desk.
    /// </summary>
    public const int FiefdomPlaces = 3;

    /// <summary>
    /// The Fiefdom job kind's id.
    /// </summary>
    public const string FiefdomKind = "open.arms.caravan-guard";

    /// <summary>
    /// The overseer each guard follows now.
    /// </summary>
    readonly Dictionary<CharacterId, (int Job, CharacterId Leader)> _guards = [];

    /// <summary>
    /// The tick of each guard's last fight started and not yet begun (<see cref="FollowDefence.Start"/> takes it up on the next tick).
    /// </summary>
    readonly Dictionary<CharacterId, long> _defending = [];

    /// <summary>
    /// The guards following each overseer now.
    /// </summary>
    public IEnumerable<CharacterId> GuardsOf(CharacterId leader) => _guards.Where(g => g.Value.Leader == leader).Select(g => g.Key);

    /// <summary>
    /// The living characters holding a caravan guard job at the desk, whatever they do now: read from their job lists, so it needs no start of the
    /// job since the game loaded.
    /// </summary>
    public static IEnumerable<CharacterId> At(World world, string site)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot)?.Jobs is not { Count: > 0 } jobs) continue;
            if (jobs.Any(j => j.Type == Type && j.Site == site)) yield return table.IdOf(slot);
        }
    }

    /// <summary>
    /// Who walks with an overseer of its faction as its guard without the job: a Bodyguard or Staying close job on it, or a Follow order to it.
    /// Free, awake and not a slave.
    /// </summary>
    public static IEnumerable<CharacterId> Followers(World world, CharacterId overseer)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(overseer, out int at) || table.Cold(at) is not { } lead) return [];

        return Enumerable.Range(0, table.HighWater)
            .Where(slot => table.Next[slot].Alive && table.Cold(slot) is { } c && c.Faction == lead.Faction && c.SlaveState == 0 && !c.IsImprisoned)
            .Where(slot => Follows(table.Cold(slot)!, overseer))
            .Select(table.IdOf)
            .Where(id => id != overseer)
            .ToList();
    }

    /// <summary>
    /// Whether the character follows <paramref name="overseer"/> by a job or an order.
    /// </summary>
    public static bool Follows(CharacterCold cold, CharacterId overseer) =>
        cold.FollowOrder == overseer || cold.Jobs.Any(j => PermaJobs.Follows(j.Type) && j.Character == overseer);

    /// <summary>
    /// The offer on the desk's menu.
    /// </summary>
    public static ModJobOffer Offer() => new(Type, [DeskRecords.Desk], ModText.Mark("Work as: Caravan guard"), ModJobTakers.People);

    #endregion

    #region Chooser

    /// <summary>
    /// Runs while the job's desk stands and its caravan is out: fights an attacker of the overseer, a caravan slave or itself, else follows.
    /// </summary>
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (LeaderOf(world, slot, k) is not { } leader) return DecisionCheck.No("the caravan is home");

        var id = world.Characters.IdOf(slot);
        var cold = world.Characters.Cold(slot);
        if (Fights(world, slot, k, cold)) return DecisionCheck.Runs;
        if (Foe(world, slot, k, leader) is { IsNone: false }) return DecisionCheck.Run;

        return _guards.TryGetValue(id, out var now) && now == (k, leader) && Follows(world, slot, k, cold) ? DecisionCheck.Runs : DecisionCheck.Run;
    }

    /// <summary>
    /// Fights the attacker of the overseer, a caravan slave or itself from the next tick, else follows the desk's overseer.
    /// </summary>
    public void Start(World world, int slot, int k)
    {
        if (LeaderOf(world, slot, k) is not { } leader) return;

        var id = world.Characters.IdOf(slot);
        _guards[id] = (k, leader);
        if (!Follows(world, slot, k, world.Characters.Cold(slot)))
            TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Follow, Type, TaskSource.Job) { Target = leader, Job = k });
        if (Foe(world, slot, k, leader) is not { IsNone: false } foe) return;

        FollowDefence.Start(world, slot, foe, TaskType.Bodyguard, TaskSource.Job, k);
        _defending[id] = world.Tick;
    }

    /// <summary>
    /// Stops following.
    /// </summary>
    public void Stop(World world, int slot, int k)
    {
        var id = world.Characters.IdOf(slot);
        _defending.Remove(id);
        if (!_guards.Remove(id)) return;

        TaskStart.Stand(world.Characters, slot);
    }

    /// <summary>
    /// Whether the guard follows for job <paramref name="k"/> now.
    /// </summary>
    static bool Follows(World world, int slot, int k, CharacterCold? cold) =>
        world.Characters.Next[slot].Task == (byte)CharacterTask.Follow && cold?.Running is { Source: TaskSource.Job, Row: var row } run
        && row == Type && run.Job == k;

    /// <summary>
    /// Whether the guard fights for job <paramref name="k"/> now, or a fight it started last tick is still to begin.
    /// </summary>
    bool Fights(World world, int slot, int k, CharacterCold? cold)
    {
        var id = world.Characters.IdOf(slot);
        if (_defending.TryGetValue(id, out long at) && world.Tick - at <= 1) return true;

        _defending.Remove(id);
        return cold?.Running is { Source: TaskSource.Job, Task: CharacterTask.Attack } run && run.Job == k;
    }

    /// <summary>
    /// Whom the guard fights (<see cref="Charges"/>): the first attacker the game's Bodyguard plan would take on for the overseer, itself or a slave
    /// of the caravan (<see cref="FollowDefence.Foe"/>), in that order; none with nobody threatened. A guard carrying a fallen slave
    /// (<see cref="GuardCarry"/>) fights too, as the game's carrier does: a caravan with its guards held back could all end up knocked out.
    /// </summary>
    CharacterId Foe(World world, int slot, int k, CharacterId leader)
    {
        foreach (var charge in Charges(world, slot, k, leader))
            if (FollowDefence.Foe(world, slot, TaskType.Bodyguard, charge) is { IsNone: false } foe) return foe;

        return CharacterId.None;
    }

    /// <summary>
    /// Whom the guard of job <paramref name="k"/> protects, first to last: the overseer, the guard itself and the slaves out with the caravan.
    /// </summary>
    IEnumerable<CharacterId> Charges(World world, int slot, int k, CharacterId leader)
    {
        yield return leader;
        yield return world.Characters.IdOf(slot);
        if (SiteOf(world, slot, k) is not { } site || slaves?.Invoke().GetValueOrDefault(site) is not { } caravan) yield break;

        foreach (var slave in caravan) yield return slave;
    }

    /// <summary>
    /// The overseer of job <paramref name="k"/>'s desk while its caravan is out.
    /// </summary>
    CharacterId? LeaderOf(World world, int slot, int k) =>
        SiteOf(world, slot, k) is { } site && leaders().TryGetValue(site, out var leader) ? leader : null;

    /// <summary>
    /// The desk of job <paramref name="k"/> when it is a caravan guard job.
    /// </summary>
    static string? SiteOf(World world, int slot, int k)
    {
        if (world.Characters.Cold(slot)?.Jobs is not { } jobs || (uint)k >= (uint)jobs.Count) return null;

        return jobs[k] is { Site: { } site } job && job.Type == Type ? site : null;
    }

    #endregion

    #region Fiefdom

    /// <summary>
    /// Gives each desk <see cref="FiefdomPlaces"/> guard places in Fiefdom's Work tab (its <c>FiefdomApi.RegisterJobKind</c>, by reflection: Open
    /// Arms doesn't build against Fiefdom). False when Fiefdom isn't loaded or refuses.
    /// </summary>
    public static bool RegisterWithFiefdom()
    {
        var fiefdom = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Fiefdom");
        if (fiefdom?.GetType("Fiefdom.FiefdomApi") is not { } api || fiefdom.GetType("Fiefdom.FiefdomJobKind") is not { } kindType) return false;
        if (api.GetMethod("RegisterJobKind", BindingFlags.Public | BindingFlags.Static) is not { } register) return false;

        try
        {
            object kind = Activator.CreateInstance(kindType)!;
            Set(kind, "Id", FiefdomKind);
            Set(kind, "DisplayName", Name);
            Set(kind, "Task", Type);
            Set(kind, "BuildingRecords", new HashSet<string>(StringComparer.Ordinal) { DeskRecords.Desk });
            Set(kind, "PlacesPerSite", FiefdomPlaces);
            return register.Invoke(null, [kind]) is true;
        }
        catch (Exception e) when (e is TargetInvocationException or ArgumentException or MissingMethodException or MemberAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Sets an init-only property of a Fiefdom record.
    /// </summary>
    static void Set(object target, string name, object value) =>
        (target.GetType().GetProperty(name) ?? throw new ArgumentException($"Fiefdom has no {name}", nameof(name))).SetValue(target, value);

    #endregion
}
