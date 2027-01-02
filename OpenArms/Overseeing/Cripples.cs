using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using OpenArms.Captivity;

namespace OpenArms.Overseeing;

/// <summary>
/// Slaves who can't walk on their own (docs/open-arms.md "Slaves who can't walk"): the game's forced crawl, a leg down or gone. A desk keeps them
/// in their cages for work, a market or rental trip carries one of them and leaves the rest caged, a loan over is fetched only when the overseer
/// can carry it home, and one crippled on the road is bandaged and carried. Each time, the overseer says so (<see cref="Lines.OverseerCrippled"/>).
/// </summary>
public sealed class Cripples
{
    #region Rules

    /// <summary>
    /// How long after a bark about a slave the overseer may bark about it again, in game hours.
    /// </summary>
    public const double BarkEveryHours = 1;

    /// <summary>
    /// Whether a character can't walk on its own: conscious and crawling (a leg down or missing).
    /// </summary>
    public static bool Crippled(MedicalState medical) => medical.Crawling;

    /// <summary>
    /// Whether a character in the world can't walk on its own.
    /// </summary>
    public static bool Crippled(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot)?.Medical is { } medical && Crippled(medical);

    /// <summary>
    /// Whether a trip on <paramref name="mission"/> carries one slave who can't walk: selling, renting and handing in do; mining is work, which
    /// leaves it caged. A slave missing a leg is never rented out, so a rental trip leaves it caged.
    /// </summary>
    public static bool Carries(Mission mission, bool missingLeg = false) =>
        mission is Mission.Market or Mission.LawEnforcement || mission == Mission.Rent && !missingLeg;

    /// <summary>
    /// Whether a character in the world is missing a leg (a stump or a crushed leg): it is never rented out, and a caravan carries it home
    /// into its cage.
    /// </summary>
    public static bool Legless(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && Legless(world.Characters.Cold(slot)?.Medical);

    /// <summary>
    /// Whether a body is missing a leg: a leg part cut off or crushed. Read from the parts, as the engine's <c>MedicalState.MissingLeg</c> does,
    /// since that member is newer than the mod's floor.
    /// </summary>
    public static bool Legless(MedicalState? medical) => medical is not null && medical.Parts.Any(p => p.IsLeg && p.Limb is LimbState.Stump or LimbState.Crushed);

    /// <summary>
    /// Whether a pen's slave is let out: a slave who can walk in its work hours or with the caravan; one who can't only as the trip's carried one.
    /// </summary>
    public static bool LetsOut(bool workHours, bool goes, bool crippled, bool carried) => crippled ? goes && carried : workHours || goes;

    /// <summary>
    /// How many loans over a rental trip fetches: every slave who can walk, and one who can't while the overseer can carry it.
    /// </summary>
    public static int Fetchable(IEnumerable<bool> crippled, bool canCarry)
    {
        var list = crippled.ToList();
        return list.Count(c => !c) + (canCarry && list.Any(c => c) ? 1 : 0);
    }

    /// <summary>
    /// Whether the overseer may bark about a slave again, last barked about at <paramref name="last"/>.
    /// </summary>
    public static bool BarksAgain(double? last, double now) => last is not { } then || now - then >= BarkEveryHours;

    #endregion

    #region Barks

    /// <summary>
    /// The game hour of the last bark about each slave.
    /// </summary>
    readonly Dictionary<CharacterId, double> _barked = [];

    /// <summary>
    /// The cages whose slave a desk keeps in because it can't walk, already barked about.
    /// </summary>
    readonly HashSet<string> _kept = [];

    /// <summary>
    /// The overseer says why a slave who can't walk is treated differently, at most once an hour per slave.
    /// </summary>
    public void Say(World world, CharacterId overseer, CharacterId slave)
    {
        if (overseer.IsNone || !BarksAgain(_barked.TryGetValue(slave, out double last) ? last : null, world.GameHours)) return;

        _barked[slave] = world.GameHours;
        world.Bark(overseer, ModText.Get(CaptiveWorld.Pick(Lines.OverseerCrippled, (ulong)world.Tick)));
    }

    /// <summary>
    /// The desk's overseer barks once about each slave newly kept in its cage because it can't walk.
    /// </summary>
    public void Kept(World world, IEnumerable<PenSight> sights)
    {
        var now = new HashSet<string>();
        foreach (var sight in sights.Where(s => s.HeldBack))
        {
            now.Add(sight.Pen.Cage);
            if (!_kept.Contains(sight.Pen.Cage)) Say(world, Caravan.OverseerOf(world, sight.Desk.Site), sight.Slave);
        }

        _kept.Clear();
        _kept.UnionWith(now);
    }

    #endregion
}
