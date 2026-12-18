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
/// staying among the slaves; with the caravan home it does whatever else it would. Fiefdom gives a desk three guard places in its Work tab.
/// </summary>
/// <param name="leaders">Each desk's overseer while its caravan is out, by site id.</param>
public sealed class GuardJob(Func<IReadOnlyDictionary<string, CharacterId>> leaders) : IJobSource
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
    /// The offer on the desk's menu.
    /// </summary>
    public static ModJobOffer Offer() => new(Type, [DeskRecords.Desk], ModText.Mark("Work as: Caravan guard"), ModJobTakers.People);

    #endregion

    #region Chooser

    /// <summary>
    /// Runs while the job's desk stands and its caravan is out.
    /// </summary>
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (LeaderOf(world, slot, k) is not { } leader) return DecisionCheck.No("the caravan is home");

        return _guards.TryGetValue(world.Characters.IdOf(slot), out var now) && now == (k, leader) ? DecisionCheck.Runs : DecisionCheck.Run;
    }

    /// <summary>
    /// Follows the desk's overseer.
    /// </summary>
    public void Start(World world, int slot, int k)
    {
        if (LeaderOf(world, slot, k) is not { } leader) return;

        _guards[world.Characters.IdOf(slot)] = (k, leader);
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Follow, Type, TaskSource.Job) { Target = leader, Job = k });
    }

    /// <summary>
    /// Stops following.
    /// </summary>
    public void Stop(World world, int slot, int k)
    {
        if (!_guards.Remove(world.Characters.IdOf(slot))) return;

        TaskStart.Stand(world.Characters, slot);
    }

    /// <summary>
    /// The overseer of job <paramref name="k"/>'s desk while its caravan is out.
    /// </summary>
    CharacterId? LeaderOf(World world, int slot, int k)
    {
        if (world.Characters.Cold(slot)?.Jobs is not { } jobs || (uint)k >= (uint)jobs.Count) return null;
        if (jobs[k] is not { Site: { } site } job || job.Type != Type) return null;

        return leaders().TryGetValue(site, out var leader) ? leader : null;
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
