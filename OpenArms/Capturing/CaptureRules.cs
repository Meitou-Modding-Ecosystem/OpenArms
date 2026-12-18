using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;

namespace OpenArms.Capturing;

/// <summary>
/// What a capturer does next (<see cref="CaptureRules.Plan"/>).
/// </summary>
public enum CaptureKind : byte
{
    /// <summary>
    /// Walks to a desk and takes shackles from its drawer.
    /// </summary>
    Fetch,

    /// <summary>
    /// Walks to a downed hostile and shackles it.
    /// </summary>
    Shackle,

    /// <summary>
    /// Lifts a captive and puts it in a free cage or pole of the player's.
    /// </summary>
    Cage,

    /// <summary>
    /// Lifts a captive and carries it: no cage or pole is free.
    /// </summary>
    Carry,

    /// <summary>
    /// Puts the captive it carries in a cage or pole that has come free.
    /// </summary>
    PutAway,

    /// <summary>
    /// Gives a prisoner in one of the player's cages or poles first aid.
    /// </summary>
    Aid,
}

/// <summary>
/// Where a capturer works: round itself, or round the town of the cage, pole or desk it was given the job on.
/// </summary>
public enum CaptureMode : byte
{
    /// <summary>
    /// Capture: captives within <see cref="CaptureRules.FieldReach"/> of the capturer, cages within <see cref="CaptureRules.FieldCageReach"/>.
    /// </summary>
    Field,

    /// <summary>
    /// Capture in Town: captives and cages within <see cref="CaptureRules.TownReach"/> of the building.
    /// </summary>
    Town,
}

/// <summary>
/// One step of the Capture job: what, on whom, at which desk or cage, and where.
/// </summary>
/// <param name="Kind">What the capturer does.</param>
/// <param name="Target">The character it works on; none for a fetch or a put away.</param>
/// <param name="Site">The desk it fetches from or the cage it takes a captive to; null for the rest.</param>
/// <param name="At">Where it walks.</param>
public sealed record CaptureStep(CaptureKind Kind, CharacterId Target, string? Site, Vector3 At)
{
    /// <summary>
    /// Whether two steps are the same work, wherever the target lies now.
    /// </summary>
    public bool Same(CaptureStep? other) => other is not null && other.Kind == Kind && other.Target == Target && other.Site == Site;
}

/// <summary>
/// A character the Capture job could work on: who, where, and whether its race wears no shoes (it takes shackles on the body).
/// </summary>
public readonly record struct CaptureTarget(CharacterId Id, Vector3 At, bool NoShoes);

/// <summary>
/// A desk of the player's with shackles in its drawer: its site, where it stands, and whether it holds a pair for the feet and for the body.
/// </summary>
public readonly record struct CaptureDesk(string Site, Vector3 At, bool Feet, bool Body);

/// <summary>
/// A free cage or pole of the player's: its fixture id and where it stands.
/// </summary>
public readonly record struct CaptureCage(string Site, Vector3 At);

/// <summary>
/// Where a capturer looks: round <paramref name="Centre"/>, captives within <paramref name="Reach"/>, cages, poles and desks within
/// <paramref name="CageReach"/>, in buildings of the <paramref name="Holding"/> records (empty: any cage functionality).
/// </summary>
public sealed record CaptureArea(Vector3 Centre, float Reach, float CageReach, IReadOnlySet<string> Holding)
{
    /// <summary>
    /// A mode's area round a point.
    /// </summary>
    public static CaptureArea Of(CaptureMode mode, Vector3 centre, IReadOnlySet<string> holding) =>
        new(centre, CaptureRules.Reach(mode), CaptureRules.CageReach(mode), holding);

    /// <summary>
    /// Capture in Town's area round its building, everything within <paramref name="reach"/> (<see cref="CaptureRules.TownReach"/>).
    /// </summary>
    public static CaptureArea InTown(Vector3 centre, float reach, IReadOnlySet<string> holding) => new(centre, reach, reach, holding);

    /// <summary>
    /// Whether a cage of record <paramref name="record"/> may take a captive.
    /// </summary>
    public bool Holds(string record) => Holding.Count == 0 || Holding.Contains(record);
}

/// <summary>
/// The player's Capture settings, as the job reads them on each plan.
/// </summary>
/// <param name="NeedsCage">"Capture only into a free cage": Capture given on a body lifts nobody while no cage or pole is free.</param>
/// <param name="ShacklesUncaged">"Shackle with no free cage": a capturer shackles a downed hostile while no cage or pole is free for it.</param>
public sealed record CaptureSettings(bool NeedsCage = false, bool ShacklesUncaged = true);

/// <summary>
/// What a capturer sees: where it stands, the shackles it carries, whether it carries a first aid kit or a captive, the target the player pointed
/// at, and the downed hostiles, shackled captives, hurt prisoners, stocked desks and free cages in its reach.
/// </summary>
public sealed record CaptureScene
{
    /// <summary>
    /// Where the capturer stands.
    /// </summary>
    public Vector3 At { get; init; }

    /// <summary>
    /// Whether it carries a pair for the feet.
    /// </summary>
    public bool Feet { get; init; }

    /// <summary>
    /// Whether it carries a pair for the body.
    /// </summary>
    public bool Body { get; init; }

    /// <summary>
    /// Whether it carries a first aid kit.
    /// </summary>
    public bool Kit { get; init; }

    /// <summary>
    /// Whether it carries a captive on its shoulder.
    /// </summary>
    public bool Carrying { get; init; }

    /// <summary>
    /// Whether it lifts a captive only into a free cage or pole, never onto its shoulder (the setting "Capture only into a free cage").
    /// </summary>
    public bool NeedsCage { get; init; }

    /// <summary>
    /// Whether it shackles a downed hostile while no cage or pole is free for it (the setting "Shackle with no free cage"); false, it shackles,
    /// fetches shackles for and lifts a downed hostile only while a free cage or pole is in reach.
    /// </summary>
    public bool ShacklesUncaged { get; init; } = true;

    /// <summary>
    /// The downed character the player chose Capture on, taken first while it can be.
    /// </summary>
    public CharacterId First { get; init; } = CharacterId.None;

    /// <summary>
    /// Downed hostiles in no shackles.
    /// </summary>
    public IReadOnlyList<CaptureTarget> Downed { get; init; } = [];

    /// <summary>
    /// Shackled captives on the ground, waiting for a cage.
    /// </summary>
    public IReadOnlyList<CaptureTarget> Shackled { get; init; } = [];

    /// <summary>
    /// Prisoners in the player's cages and poles who need first aid.
    /// </summary>
    public IReadOnlyList<CaptureTarget> Hurt { get; init; } = [];

    /// <summary>
    /// The player's desks with shackles in their drawers.
    /// </summary>
    public IReadOnlyList<CaptureDesk> Desks { get; init; } = [];

    /// <summary>
    /// The player's free cages and poles.
    /// </summary>
    public IReadOnlyList<CaptureCage> Cages { get; init; } = [];
}

/// <summary>
/// The numbers and pure rules of the Capture job (docs/open-arms.md "Capturing"), tested without a world.
/// </summary>
public static class CaptureRules
{
    #region Numbers

    /// <summary>
    /// The Capture job's type (README "Numbers"), also its act-out's row.
    /// </summary>
    public static readonly TaskType Type = (TaskType)5230;

    /// <summary>
    /// The Capture in Town job's type (README "Numbers"), on the cage, pole or desk it was given on.
    /// </summary>
    public static readonly TaskType TownType = (TaskType)5231;

    /// <summary>
    /// The Capture job's name in the jobs panel, and its menu row on a downed hostile.
    /// </summary>
    public static readonly string Name = ModText.Mark("Capture");

    /// <summary>
    /// The Capture in Town job's name in the jobs panel, and its menu row on a cage, pole or desk.
    /// </summary>
    public static readonly string TownName = ModText.Mark("Capture in Town");

    /// <summary>
    /// How far round the capturer Capture looks for downed hostiles, captives and hurt prisoners: 300 m.
    /// </summary>
    public const float FieldReach = 3000;

    /// <summary>
    /// How far round the capturer Capture looks for a free cage or pole and a stocked desk: 1500 m.
    /// </summary>
    public const float FieldCageReach = 15000;

    /// <summary>
    /// How far round its building Capture in Town looks, as a share of its town's radius: 1.5, the band out to which the game still counts a
    /// character as in a town (its status town), so the gates are covered.
    /// </summary>
    public const float TownReachShare = 1.5f;

    /// <summary>
    /// The radius of a town of the game with a <c>town radius mult</c> of 1, as the Hub: 250 m. Capture in Town's building in no town takes this.
    /// </summary>
    public const float TownRadius = 2500;

    /// <summary>
    /// How near the desk it takes shackles from the drawer: 8 m.
    /// </summary>
    public const float AtDesk = 80;

    /// <summary>
    /// How many pairs it takes from the drawer at once.
    /// </summary>
    public const int TakeAtOnce = 2;

    /// <summary>
    /// Game hours putting shackles on takes: about 5 seconds.
    /// </summary>
    public const double ShackleHours = 5 / World.SecondsPerGameHour;

    #endregion

    #region Rules

    /// <summary>
    /// Whether a job type is one of the Capture jobs.
    /// </summary>
    public static bool IsJob(TaskType type) => type == Type || type == TownType;

    /// <summary>
    /// Whether the job takes a character as a captive, from whether its faction is hostile to the player's and whether it is the player's slave:
    /// the player's slaves keep their old faction, and they are the overseers' to carry and cage, never the capturers'.
    /// </summary>
    public static bool Takes(bool hostileFaction, bool playersSlave) => hostileFaction && !playersSlave;

    /// <summary>
    /// The mode of a Capture job type.
    /// </summary>
    public static CaptureMode ModeOf(TaskType type) => type == TownType ? CaptureMode.Town : CaptureMode.Field;

    /// <summary>
    /// Whether a capturer lifts a captive only into a free cage or pole: always for Capture in Town, which has the town's cages to fill and no
    /// reason to carry anyone about; for Capture, given on a body, as the setting "Capture only into a free cage" says.
    /// </summary>
    public static bool NeedsCage(CaptureMode mode, bool setting) => mode == CaptureMode.Town || setting;

    /// <summary>
    /// How far round its centre a mode looks for captives and hurt prisoners.
    /// </summary>
    public static float Reach(CaptureMode mode) => mode == CaptureMode.Town ? TownRadius * TownReachShare : FieldReach;

    /// <summary>
    /// How far round its centre a mode looks for cages, poles and desks.
    /// </summary>
    public static float CageReach(CaptureMode mode) => mode == CaptureMode.Town ? TownRadius * TownReachShare : FieldCageReach;

    /// <summary>
    /// How far round <paramref name="at"/> Capture in Town looks: <see cref="TownReachShare"/> of the radius of the nearest town whose band holds
    /// it, else of <see cref="TownRadius"/>.
    /// </summary>
    public static float TownReach(Vector3 at, IEnumerable<(Vector3 Centre, float Radius)> towns)
    {
        float radius = TownRadius, best = float.MaxValue;
        foreach (var (centre, r) in towns)
        {
            float d = Vector2.Distance(new(at.X, at.Z), new(centre.X, centre.Z));
            if (r > 0 && d <= r * TownReachShare && d < best) (radius, best) = (r, d);
        }

        return radius * TownReachShare;
    }

    /// <summary>
    /// Whether shackles worn in <paramref name="section"/> fit a race: body irons (hive irons) fit anyone, leg irons only a race that wears shoes.
    /// </summary>
    public static bool Fits(bool noShoes, string section) => section == "armour" || !noShoes && section == "boots";

    /// <summary>
    /// The order fitting pairs are used in: leg irons first, body irons (hive irons) only when no leg irons are at hand.
    /// </summary>
    public static int Preference(string section) => section == "boots" ? 0 : 1;

    /// <summary>
    /// The next step. Carrying a captive, the capturer puts it in the nearest free cage or pole, or keeps carrying it. Else a shackled captive is
    /// caged first (it may wake); then a downed hostile the capturer carries a fitting pair for, the one the player chose first; then shackles from
    /// the nearest desk that holds a pair for a downed hostile; then, with no pair to be had, a downed hostile is caged as it is; then first aid for
    /// a hurt prisoner; then, carrying no shackles at all, a stock from the nearest desk. A captive with no free cage is carried, or left where it
    /// lies when the scene <see cref="CaptureScene.NeedsCage"/>. Without <see cref="CaptureScene.ShacklesUncaged"/>, the downed hostiles wait
    /// while no cage or pole is free. Null: nothing to do.
    /// </summary>
    public static CaptureStep? Plan(CaptureScene scene)
    {
        if (scene.Carrying) return PutAway(scene);
        if (Nearest(scene.Shackled, scene.At) is { } captive && Lift(scene, captive) is { } caging) return caging;
        if (TakesDowned(scene) && Downed(scene) is { } step) return step;
        if (scene.Kit && Nearest(scene.Hurt, scene.At) is { } hurt) return new CaptureStep(CaptureKind.Aid, hurt.Id, null, hurt.At);
        if (!scene.Feet && !scene.Body && DeskFor(scene, _ => true) is { } stock)
            return new CaptureStep(CaptureKind.Fetch, CharacterId.None, stock.Site, stock.At);

        return null;
    }

    /// <summary>
    /// Whether the capturer takes on a downed hostile now: always, unless the scene shackles only for a free cage or pole and none is free.
    /// </summary>
    public static bool TakesDowned(CaptureScene scene) => scene.ShacklesUncaged || scene.Cages.Count > 0;

    /// <summary>
    /// The step for the downed hostiles: shackling one the capturer carries a fitting pair for, else fetching shackles from the nearest desk
    /// that holds a pair for one, else lifting one as it is. Null: none of them.
    /// </summary>
    static CaptureStep? Downed(CaptureScene scene)
    {
        if (ShackleNext(scene) is { } downed) return new CaptureStep(CaptureKind.Shackle, downed.Id, null, downed.At);
        if (scene.Downed.Count > 0 && DeskFor(scene, d => scene.Downed.Any(t => t.NoShoes ? d.Body : d.Feet)) is { } desk)
            return new CaptureStep(CaptureKind.Fetch, CharacterId.None, desk.Site, desk.At);

        return Chosen(scene, scene.Downed) is { } bare ? Lift(scene, bare) : null;
    }

    /// <summary>
    /// Putting the captive carried in the nearest free cage or pole; null, carrying it on, while none is free.
    /// </summary>
    static CaptureStep? PutAway(CaptureScene scene) =>
        NearestCage(scene, scene.At) is { } free ? new CaptureStep(CaptureKind.PutAway, CharacterId.None, free.Site, free.At) : null;

    /// <summary>
    /// Lifting a captive: into the free cage or pole nearest it, else onto the capturer's shoulder, or not at all (null) when the scene
    /// <see cref="CaptureScene.NeedsCage"/>.
    /// </summary>
    static CaptureStep? Lift(CaptureScene scene, CaptureTarget captive)
    {
        if (NearestCage(scene, captive.At) is { } cage) return new CaptureStep(CaptureKind.Cage, captive.Id, cage.Site, captive.At);

        return scene.NeedsCage ? null : new CaptureStep(CaptureKind.Carry, captive.Id, null, captive.At);
    }

    /// <summary>
    /// The free cage or pole nearest a point, or null.
    /// </summary>
    static CaptureCage? NearestCage(CaptureScene scene, Vector3 at)
    {
        var cages = scene.Cages.OrderBy(c => Vector3.DistanceSquared(c.At, at)).ThenBy(c => c.Site, StringComparer.Ordinal);
        return cages.Any() ? cages.First() : null;
    }

    /// <summary>
    /// The downed hostile to shackle: the player's choice while the capturer carries a pair for it, else the nearest it does.
    /// </summary>
    static CaptureTarget? ShackleNext(CaptureScene scene)
    {
        var fitting = scene.Downed.Where(t => t.NoShoes ? scene.Body : scene.Feet).ToList();
        return Chosen(scene, fitting);
    }

    /// <summary>
    /// The player's choice among <paramref name="targets"/>, else the nearest.
    /// </summary>
    static CaptureTarget? Chosen(CaptureScene scene, IReadOnlyList<CaptureTarget> targets)
    {
        foreach (var t in targets)
            if (t.Id == scene.First) return t;

        return Nearest(targets, scene.At);
    }

    /// <summary>
    /// The nearest desk that <paramref name="holds"/> what is wanted.
    /// </summary>
    static CaptureDesk? DeskFor(CaptureScene scene, Func<CaptureDesk, bool> holds)
    {
        var desks = scene.Desks.Where(holds)
            .OrderBy(d => Vector3.DistanceSquared(d.At, scene.At))
            .ThenBy(d => d.Site, StringComparer.Ordinal);
        return desks.Any() ? desks.First() : null;
    }

    /// <summary>
    /// The nearest target to a point, or null.
    /// </summary>
    static CaptureTarget? Nearest(IEnumerable<CaptureTarget> targets, Vector3 at)
    {
        CaptureTarget? best = null;
        float bestD = float.MaxValue;
        foreach (var t in targets)
        {
            float d = Vector3.DistanceSquared(t.At, at);
            if (d >= bestD) continue;

            best = t;
            bestD = d;
        }

        return best;
    }

    #endregion
}
