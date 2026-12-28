using System.Globalization;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace OpenArms.Captivity;

/// <summary>
/// The guards of a place holding a player character (docs/open-arms.md "Reinforcements" and "Bribable guards"): the reinforcement squad of the
/// owner's own guards that walks in from just off screen the first time a player character is caged there, saved and found again by its tag,
/// and the guards there who take bribes.
/// </summary>
public sealed class Guards
{
    #region Reinforcements

    /// <summary>
    /// How near the place the reinforcements stand: 15 m.
    /// </summary>
    public const float Post = 150;

    /// <summary>
    /// Game hours a squad that is no longer needed walks away before it despawns.
    /// </summary>
    public const double LeaveHours = 1;

    /// <summary>
    /// The squads walking away and the game hour each despawns (not saved: after a load one no longer needed despawns at once).
    /// </summary>
    readonly Dictionary<string, double> _leaving = [];

    /// <summary>
    /// The tag of a place's reinforcement squad: one per place, not per cage.
    /// </summary>
    public static string Tag(Vector3 place) =>
        string.Create(CultureInfo.InvariantCulture, $"guards {MathF.Round(place.X / 100)},{MathF.Round(place.Z / 100)}");

    /// <summary>
    /// The place's reinforcement squad, spawned the first time: the owner's guards round the cage are copied (their squad template), else the
    /// faction's first squad, 4 of them, on walkable ground in a ring just past what the camera shows.
    /// </summary>
    public static Platoon? Reinforce(CaptiveWorld cw, PlayerCaptive captive, int owner) => Spawn(cw, Tag(captive.Place), captive, owner);

    /// <summary>
    /// The squad with <paramref name="tag"/>, spawned the first time round the captive's place from the owner's nearest squad's template.
    /// </summary>
    public static Platoon? Spawn(CaptiveWorld cw, string tag, PlayerCaptive captive, int owner)
    {
        if (cw.World.Platoons.FindByTag(cw.ModId, tag) is { } known) return known;
        if (Population(cw.World) is not { } population || Template(cw, captive.Place, owner) is not { } template) return null;

        int home = captive.Town >= 0 ? captive.Town : cw.NearestTown(captive.Place);
        if (home < 0) return null;

        var around = new Vector2(captive.Place.X, captive.Place.Z);
        int id = population.SpawnPlatoon(cw.World, owner, template, home, around, CaptivityRules.SpawnNear, CaptivityRules.SpawnFar, 0,
            CaptivityRules.ReinforcementSize);
        if (cw.World.Platoons.Find(id) is not { } platoon) return null;

        platoon.ModTags[cw.ModId] = tag;
        PopulationSystem.HoldPlatoon(cw.World, id, cw.ModId, true);
        return platoon;
    }

    /// <summary>
    /// The tag of a captive's escort on the road.
    /// </summary>
    public static string EscortTag(ulong captive) => string.Create(CultureInfo.InvariantCulture, $"escort {captive}");

    /// <summary>
    /// The squad id of the squad with a tag, or -1.
    /// </summary>
    public static int SquadOf(CaptiveWorld cw, string tag) => cw.World.Platoons.FindByTag(cw.ModId, tag) is { SquadId: >= 0 } p ? p.SquadId : -1;

    /// <summary>
    /// The living members of the squad with a tag, when loaded.
    /// </summary>
    public static List<Found> Members(CaptiveWorld cw, string tag)
    {
        if (cw.World.Platoons.FindByTag(cw.ModId, tag) is not { SquadId: >= 0 } platoon) return [];
        if (cw.World.Squads.Find(platoon.SquadId) is not { } squad) return [];

        return [.. squad.Members.Select(cw.Resolve).Where(f => f is not null).Select(f => f!.Value)];
    }

    /// <summary>
    /// Sends away our squads (place guards and escorts) whose tag is not <paramref name="needed"/> any more; each despawns <see cref="LeaveHours"/>
    /// later.
    /// </summary>
    public void Release(CaptiveWorld cw, IReadOnlySet<string> needed)
    {
        var ours = cw.World.Platoons.All.Where(p => p.ModTags.TryGetValue(cw.ModId, out var t) && Ours(t)).ToList();
        foreach (var platoon in ours)
        {
            string tag = platoon.ModTags[cw.ModId];
            if (needed.Contains(tag))
            {
                _leaving.Remove(tag);
                continue;
            }

            Leave(cw, platoon, tag);
        }
    }

    /// <summary>
    /// Whether a platoon tag is one of ours.
    /// </summary>
    static bool Ours(string tag) =>
        tag.StartsWith("guards ", StringComparison.Ordinal) || tag.StartsWith("escort ", StringComparison.Ordinal)
        || tag.StartsWith("minder ", StringComparison.Ordinal);

    /// <summary>
    /// A squad no longer needed walks off, then despawns.
    /// </summary>
    void Leave(CaptiveWorld cw, Platoon platoon, string tag)
    {
        if (!_leaving.TryGetValue(tag, out double until))
        {
            _leaving[tag] = cw.Now + LeaveHours;
            foreach (var member in Members(cw, tag)) cw.Walk(member.Id, member.At + new Vector3(3000, 0, 3000));
            return;
        }

        if (cw.Now < until || Population(cw.World) is not { } population) return;
        if (population.DespawnPlatoon(cw.World, platoon.Id)) _leaving.Remove(tag);
    }

    /// <summary>
    /// The squad template to copy: of the owner's squads round the place, the one with the most members up to
    /// <see cref="CaptivityRules.ReinforcementSize"/>, the nearest of those, else the faction's first. Copied from whatever squad was nearest, an
    /// escort of one (a lone boss) was knocked out on the road and its captive bled to death with nobody to tend it.
    /// </summary>
    internal static string? Template(CaptiveWorld cw, Vector3 at, int owner)
    {
        var squads = cw.Guards(owner, at)
            .Select(g => (Squad: cw.World.Squads.Find(g.Cold.SquadId), Apart: Vector3.Distance(g.At, at)))
            .Where(s => s.Squad is not null)
            .Select(s => (Template: (string?)s.Squad!.TemplateId, Members: s.Squad.Members.Count, s.Apart));
        if (Pick(squads) is { } template) return template;

        return owner >= 0 && owner < cw.Population.Factions.Count ? cw.Population.Factions[owner].Squads.FirstOrDefault().Id : null;
    }

    /// <summary>
    /// Of squads round a place (template, members, distance), the template of the one with the most members up to
    /// <see cref="CaptivityRules.ReinforcementSize"/>, the nearest of those; null for none.
    /// </summary>
    public static string? Pick(IEnumerable<(string? Template, int Members, float Apart)> squads) => squads
        .Where(s => s.Template is not null)
        .OrderByDescending(s => Math.Min(s.Members, CaptivityRules.ReinforcementSize))
        .ThenBy(s => s.Apart)
        .Select(s => s.Template)
        .FirstOrDefault();

    /// <summary>
    /// The world's population system, or null.
    /// </summary>
    public static PopulationSystem? Population(World world) => world.Systems.OfType<PopulationSystem>().FirstOrDefault();

    #endregion

    #region Bribable guards

    /// <summary>
    /// Every guard of the place: the owner's people round it and the reinforcements.
    /// </summary>
    public static List<Found> At(CaptiveWorld cw, PlayerCaptive captive, int owner)
    {
        var guards = cw.Guards(owner, captive.Place);
        foreach (var member in Members(cw, Tag(captive.Place)).Where(m => guards.All(g => g.Id != m.Id))) guards.Add(member);
        return guards;
    }

    /// <summary>
    /// Picks the place's bribable guards when it has none of them left standing there: a third of its guards, never fewer than two.
    /// </summary>
    public static void PickBribable(CaptiveWorld cw, PlayerCaptive captive, IReadOnlyList<Found> guards)
    {
        var here = guards.Select(g => cw.Lasting(g.Id)).ToList();
        if (here.Count == 0 || captive.Bribable.Count(here.Contains) >= Math.Min(2, here.Count)) return;

        captive.Bribable.Clear();
        int count = CaptivityRules.Bribable(here.Count);
        foreach (ulong guard in here.OrderBy(g => Rng.Mix(cw.World.Seed ^ g)).Take(count)) captive.Bribable.Add(guard);
    }

    #endregion
}
