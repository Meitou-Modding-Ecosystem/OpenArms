using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace OpenArms.Warden;

/// <summary>
/// Where a staged raid stands (<see cref="Staging.Phase"/>).
/// </summary>
public enum StagePhase : byte
{
    /// <summary>
    /// The runner is on his way to the gate.
    /// </summary>
    Runner,

    /// <summary>
    /// The runner has cried the raid; the band walks to its stand-off spot.
    /// </summary>
    Approach,

    /// <summary>
    /// The band talks at its spot.
    /// </summary>
    Talk,
}

/// <summary>
/// A raid leader's raid on its way on stage (<see cref="RaidStage"/>), kept with the warden book.
/// </summary>
public sealed class Staging
{
    /// <summary>
    /// The standing it reckons: its holder and faction, and the outpost it comes to by number.
    /// </summary>
    public required int Holder { get; init; }

    /// <inheritdoc cref="Holder"/>
    public required int Faction { get; init; }

    /// <inheritdoc cref="Holder"/>
    public required int Town { get; init; }

    /// <summary>
    /// The leader's <see cref="RaidLeader.Key"/>.
    /// </summary>
    public required string Leader { get; init; }

    /// <summary>
    /// The stand-off spot, the gate the runner cries at (the outpost's edge on the way to the spot) and the far spot the band starts from.
    /// </summary>
    public required Vector2 Stand { get; init; }

    /// <inheritdoc cref="Stand"/>
    public required Vector2 Gate { get; init; }

    /// <inheritdoc cref="Stand"/>
    public required Vector2 Far { get; init; }

    /// <summary>
    /// Where it stands.
    /// </summary>
    public StagePhase Phase { get; set; }

    /// <summary>
    /// The runner's platoon and the band's; -1 for none.
    /// </summary>
    public int Runner { get; set; } = -1;

    /// <inheritdoc cref="Runner"/>
    public int Band { get; set; } = -1;

    /// <summary>
    /// The game hour the phase began, and the one the runner left the gate (infinity while he has not).
    /// </summary>
    public double Since { get; set; }

    /// <inheritdoc cref="Since"/>
    public double RunnerLeft { get; set; } = double.PositiveInfinity;

    /// <summary>
    /// The speech chains on show (<see cref="DialogueSystem.StartChain"/>): not saved, as chains are not, so a load moves the talk on.
    /// </summary>
    public int HeraldChain { get; set; }

    /// <inheritdoc cref="HeraldChain"/>
    public int TalkChain { get; set; }

    /// <summary>
    /// The game hour the band was last given orders; not saved.
    /// </summary>
    public double Ordered { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The game hour the runner was last given orders; not saved. Apart from the band's: sharing one, the runner's orders as he fled took every
    /// turn, and the band went unordered while it talked.
    /// </summary>
    public double RunnerOrdered { get; set; } = double.NegativeInfinity;
}

/// <summary>
/// Puts a raid leader's raid on stage (docs/open-arms.md "Raid leaders"): a runner of the <see cref="Heralds"/> runs to the outpost's gate and cries
/// that the raid is coming, then runs off and is gone; the leader's band walks to its stand-off spot (<see cref="StandOff"/>), out of the turrets'
/// reach, and talks there (<see cref="Arrival.Talk"/>); then the raid is asked for and the band, led by the leader, attacks. An outpost nobody is at
/// gets the raid straight away: nothing of the stage loads there.
/// </summary>
/// <param name="mod">The mod's id, in whose name the runner and the band are held.</param>
/// <param name="population">The population's data.</param>
/// <param name="log">Where the band's size sum goes (<see cref="ReckoningSize"/>).</param>
public sealed class RaidStage(string mod, Func<PopulationData?> population, Action<string>? log = null)
{
    /// <summary>
    /// Game seconds the runner's and the band's platoons get to load before the raid comes without its stage.
    /// </summary>
    public const double LoadSeconds = 240;

    /// <summary>
    /// Game seconds the runner takes to reach the gate, the band its spot, and the talk, before the stage moves on anyway.
    /// </summary>
    public const double WalkSeconds = 300, TalkSeconds = 240;

    /// <summary>
    /// Game seconds the runner runs off for before he is gone, and between orders to a walking platoon.
    /// </summary>
    public const double LeaveSeconds = 90, OrderSeconds = 8;

    /// <summary>
    /// How near the runner comes to the gate and the leader to his spot before they stop, how far past the spot the runner starts and the band
    /// starts, and how far apart the band's men stand, in world units.
    /// </summary>
    public const float Near = 150, RunnerStart = 400, BandStart = 1500, Spread = 60;

    /// <summary>
    /// The pause after each line of a stage's speech, in game seconds.
    /// </summary>
    const float Pause = 0.8f;

    /// <summary>
    /// Sets a raid on stage for <paramref name="holder"/>'s standing with <paramref name="faction"/> at outpost <paramref name="town"/>: finds the
    /// spot and sends the runner. Null when it can't be staged (no runner, no outpost, no home for the band or no spot): the raid comes at once.
    /// </summary>
    public Staging? Begin(World world, RaidLeader leader, int holder, int faction, int town)
    {
        if (leader.Arrival is null || population() is not { } data || Population(world) is not { } system) return null;
        if (world.Buildings.FindTown(town) is not { } outpost) return null;
        var centre = Flat(outpost.Position);
        if (Home(data, leader, faction, centre) is not { } home) return null;
        int runners = data.FactionIndex(Heralds.Faction);
        if (runners < 0) return null;

        var stand = StandOff.Find(centre, outpost.Radius, Turrets(world, town), Flat(home.Position), p => world.Walkability.IsWalkable(p.X, p.Y));
        if (stand is not { } spot) return null;

        var way = Vector2.Normalize(spot - centre);
        int runner = system.SpawnPlatoon(world, runners, Heralds.Squad, home.Index, spot + way * RunnerStart, 0, 200);
        if (runner < 0) return null;

        PopulationSystem.HoldPlatoon(world, runner, mod, true);
        var staging = new Staging
        {
            Holder = holder, Faction = faction, Town = town, Leader = leader.Key, Stand = spot, Gate = centre + way * outpost.Radius,
            Far = spot + way * BandStart, Runner = runner, Since = world.GameHours,
        };
        Pin(world, data, staging);
        return staging;
    }

    /// <summary>
    /// Moves a staging on; true once its raid is due (<see cref="Launch"/>).
    /// </summary>
    public bool Step(World world, Staging s)
    {
        if (population() is not { } data || Population(world) is not { } system || Leader(s) is not { Arrival: { } arrival } leader) return true;

        Pin(world, data, s);
        Dismiss(world, system, s);
        return s.Phase switch
        {
            StagePhase.Runner => Run(world, system, data, leader, arrival, s),
            StagePhase.Approach => Approach(world, leader, arrival, s),
            _ => Talked(world, s),
        };
    }

    /// <summary>
    /// Ends a staging: lets its band go (the raid takes it over) and sends off a runner still about.
    /// </summary>
    public void Launch(World world, Staging s)
    {
        if (s.Band >= 0) PopulationSystem.HoldPlatoon(world, s.Band, mod, false);
        if (s.Runner >= 0) Population(world)?.DespawnPlatoon(world, s.Runner);
        s.Runner = -1;
    }

    #region Phases

    /// <summary>
    /// The runner's phase: walks him to the gate, where he cries the raid and the band sets out. One that never loads (nobody at the outpost) or
    /// never arrives lets the raid come at once.
    /// </summary>
    bool Run(World world, PopulationSystem system, PopulationData data, RaidLeader leader, Arrival arrival, Staging s)
    {
        var runner = Members(world, s.Runner).FirstOrDefault();
        double seconds = Seconds(world, s.Since);
        if (runner.IsNone) return seconds > LoadSeconds;

        if (Distance(world, runner, s.Gate) > Near && seconds <= LoadSeconds + WalkSeconds)
        {
            OrderRunner(world, s, runner, s.Gate);
            return false;
        }

        s.HeraldChain = Dialogue(world)?.StartChain(world, [.. arrival.Herald.Select(line => Turn(runner, line, large: true))], Chained) ?? 0;
        s.RunnerLeft = world.GameHours;
        var (template, cap) = BandFor(world, system, data, leader, s);
        var centre = world.Buildings.FindTown(s.Town) is { } outpost ? Flat(outpost.Position) : s.Stand;
        s.Band = system.SpawnPlatoon(world, s.Faction, template, Home(data, leader, s.Faction, centre)?.Index ?? -1, s.Far, 0, 300, 0, cap);
        if (s.Band < 0) return true;

        PopulationSystem.HoldPlatoon(world, s.Band, mod, true);
        Next(world, s, StagePhase.Approach);
        return false;
    }

    /// <summary>
    /// The band to spawn and its member cap (0: none): the band as made, or its scaled band capped at <see cref="ReckoningSize.Men"/> where the
    /// outpost's defenders call for more. Logs the sum.
    /// </summary>
    (string Template, int Cap) BandFor(World world, PopulationSystem system, PopulationData data, RaidLeader leader, Staging s)
    {
        float squadSize = system.Settings.SquadSizeMultiplier;
        int asMade = ReckoningSize.AsMade(leader, squadSize);
        if (world.Buildings.FindTown(s.Town) is not { } outpost) return (leader.Band, 0);

        int defenders = ReckoningSize.Defenders(world, data, s.Holder, s.Faction, Flat(outpost.Position), outpost.Radius);
        int men = ReckoningSize.Men(defenders, squadSize, asMade);
        log?.Invoke(ReckoningSize.Sum(leader.Key, outpost.Name, defenders, squadSize, asMade, men));
        return men > asMade && leader.Recruits is not null ? (leader.ScaledBand, men) : (leader.Band, 0);
    }

    /// <summary>
    /// The bands already priced, by platoon: pricing again gives the same stats, so after a load a band is priced once more.
    /// </summary>
    readonly HashSet<int> _priced = [];

    /// <summary>
    /// Prices the band once it has loaded (<see cref="ReckoningPoints"/>): each man's stats set so his gear makes him worth his part, and each
    /// logged.
    /// </summary>
    void Price(World world, RaidLeader leader, Staging s, List<CharacterId> men)
    {
        if (!_priced.Add(s.Band) || population() is not { } data) return;

        string[] elites = [leader.Character, .. leader.Fellows.Select((_, i) => leader.FellowId(i))];
        foreach (var man in men)
        {
            if (!world.Characters.TryResolveNext(man, out int slot) || world.Characters.Cold(slot) is not { } c) continue;

            double points = ReckoningPoints.For(elites.Contains(c.RecordId));
            var kit = Strength.GearScore.KitOf(c, data.Combat, 0);
            double stats = Strength.GearScore.StatsFor(kit, points);
            Strength.GearScore.Set(c, stats);
            log?.Invoke(ReckoningPoints.Line(leader.Key, world.Characters.NameOf(man), kit, stats, Strength.GearScore.Worth(kit, stats)));
        }
    }

    /// <summary>
    /// The band's walk to its spot; the talk starts once its leader is there. A band that never loads or never arrives attacks at once.
    /// </summary>
    bool Approach(World world, RaidLeader leader, Arrival arrival, Staging s)
    {
        var men = Members(world, s.Band);
        double seconds = Seconds(world, s.Since);
        if (men.Count == 0) return seconds > LoadSeconds;

        Price(world, leader, s, men);
        if (Fighting(world, men)) return true;
        var head = Speaker(world, men, leader, 0);
        if (head.IsNone || seconds > LoadSeconds + WalkSeconds) return true;
        if (Distance(world, head, s.Stand) > Near)
        {
            OrderBand(world, s, men);
            return false;
        }

        s.TalkChain = Dialogue(world)?.StartChain(world, Talk(world, men, leader, arrival), Chained) ?? 0;
        Next(world, s, StagePhase.Talk);
        return s.TalkChain == 0;
    }

    /// <summary>
    /// The talk's end: its chain is done (or was lost to a load) or it ran out of time. Until then the band is held at its spot: a held band's own
    /// AI walks it home, so once any man has strayed from the spot the whole band is ordered back to it.
    /// </summary>
    bool Talked(World world, Staging s)
    {
        if (Dialogue(world)?.ChainStatus(s.TalkChain).State != SpeechChainState.Running || Seconds(world, s.Since) > TalkSeconds) return true;

        var men = Members(world, s.Band);
        if (Fighting(world, men)) return true;
        if (Strayed(men.Select((m, i) => Distance(world, m, Place(s.Stand, i))))) OrderBand(world, s, men);
        return false;
    }

    /// <summary>
    /// Whether any man of the band is in a fight: then the raid starts at once, as ordering a fighting band back to its spot kept it fighting
    /// outside until the raid timed out.
    /// </summary>
    static bool Fighting(World world, List<CharacterId> men) => AnyFighting(men.Select(m =>
        world.Characters.TryResolveNext(m, out int slot) && world.Characters.Cold(slot) is { InCombat: true }));

    /// <summary>
    /// Whether any of the men, by whether each is in a fight, is in one.
    /// </summary>
    public static bool AnyFighting(IEnumerable<bool> inCombat) => inCombat.Any(f => f);

    /// <summary>
    /// Whether any man, at <paramref name="distances"/> from his own place round the spot (<see cref="Place"/>), has walked off it: further than
    /// twice <see cref="Spread"/>. Measured from the spot itself with room for the whole spread, a man walked a long way home before he was called back.
    /// </summary>
    public static bool Strayed(IEnumerable<float> distances) => distances.Any(d => d > 2 * Spread);

    /// <summary>
    /// Sends the runner off once he has cried the raid, and takes him out of the world once he has run long enough.
    /// </summary>
    void Dismiss(World world, PopulationSystem system, Staging s)
    {
        if (s.Runner < 0 || !double.IsFinite(s.RunnerLeft)) return;

        var runner = Members(world, s.Runner).FirstOrDefault();
        bool crying = Dialogue(world)?.ChainStatus(s.HeraldChain).State == SpeechChainState.Running;
        if (!runner.IsNone && crying) return;

        if (!runner.IsNone && Seconds(world, s.RunnerLeft) <= LeaveSeconds)
        {
            OrderRunner(world, s, runner, s.Far);
            return;
        }

        system.DespawnPlatoon(world, s.Runner);
        s.Runner = -1;
    }

    /// <summary>
    /// Moves a staging to <paramref name="phase"/>.
    /// </summary>
    static void Next(World world, Staging s, StagePhase phase)
    {
        s.Phase = phase;
        s.Since = world.GameHours;
        s.Ordered = double.NegativeInfinity;
        s.RunnerOrdered = double.NegativeInfinity;
    }

    #endregion

    #region Speech

    /// <summary>
    /// The chains' way with a speaker who can't speak: his turn is skipped after a short wait.
    /// </summary>
    static readonly SpeechChainOptions Chained = new() { OnDropout = SpeechChainDropout.Skip, WaitSeconds = 3 };

    /// <summary>
    /// The band's talk: each turn said by its speaker, facing the one who spoke last; a turn whose speaker is not with the band is left out.
    /// </summary>
    static List<SpeechTurn> Talk(World world, List<CharacterId> men, RaidLeader leader, Arrival arrival)
    {
        var turns = new List<SpeechTurn>();
        var last = CharacterId.None;
        foreach (var turn in arrival.Talk)
        {
            var speaker = Speaker(world, men, leader, turn.Speaker);
            if (speaker.IsNone) continue;

            turns.Add(Turn(speaker, turn.Text, large: false, facing: last == speaker ? CharacterId.None : last));
            last = speaker;
        }
        return turns;
    }

    /// <summary>
    /// One line of a stage's speech: shown as the game's interrupting lines are, so it carries to the outpost, and written to the dialogue log.
    /// </summary>
    static SpeechTurn Turn(CharacterId speaker, string text, bool large, CharacterId? facing = null) =>
        new(speaker, ModText.Get(text))
        {
            Options = new SpeechOptions { Large = large, Interrupting = true, Logged = true, Facing = facing ?? CharacterId.None },
            PauseAfter = Pause,
        };

    /// <summary>
    /// The member of <paramref name="men"/> who is speaker <paramref name="index"/> of the talk (0 the leader, then his fellows); none when he is not
    /// with the band.
    /// </summary>
    static CharacterId Speaker(World world, List<CharacterId> men, RaidLeader leader, int index)
    {
        string record = index == 0 ? leader.Character : index <= leader.Fellows.Length ? leader.FellowId(index - 1) : "";
        foreach (var man in men)
            if (world.Characters.TryResolveNext(man, out int slot) && world.Characters.Cold(slot)?.RecordId == record) return man;

        return CharacterId.None;
    }

    #endregion

    #region World

    /// <summary>
    /// Keeps the runners' faction at peace with the holder and the player, whatever happened to him: no turret or guard takes him for a raider.
    /// </summary>
    static void Pin(World world, PopulationData data, Staging s)
    {
        int runners = data.FactionIndex(Heralds.Faction);
        if (runners < 0) return;

        foreach (int side in (int[])[s.Holder, world.Player.Faction])
        {
            if (side < 0 || side == runners) continue;

            data.Relations.SetWar(runners, side, false);
            data.Relations.Set(runners, side, 0);
        }
    }

    /// <summary>
    /// Orders the band's men to their places round its spot (<see cref="Place"/>), once every few seconds.
    /// </summary>
    static void OrderBand(World world, Staging s, IReadOnlyList<CharacterId> men)
    {
        if (Seconds(world, s.Ordered) < OrderSeconds) return;

        s.Ordered = world.GameHours;
        for (int i = 0; i < men.Count; i++) Walk(world, men[i], Place(s.Stand, i));
    }

    /// <summary>
    /// Orders the runner to <paramref name="to"/>, once every few seconds.
    /// </summary>
    static void OrderRunner(World world, Staging s, CharacterId runner, Vector2 to)
    {
        if (Seconds(world, s.RunnerOrdered) < OrderSeconds) return;

        s.RunnerOrdered = world.GameHours;
        Walk(world, runner, to);
    }

    /// <summary>
    /// The place of the band's <paramref name="index"/>th man round its spot <paramref name="spot"/>: the leader on it, the rest spread round it.
    /// </summary>
    public static Vector2 Place(Vector2 spot, int index)
    {
        if (index == 0) return spot;

        float a = index * 2.4f;
        return spot + new Vector2(MathF.Cos(a), MathF.Sin(a)) * Spread * (1 + index / 6);
    }

    /// <summary>
    /// Orders a character to walk to a point on the ground.
    /// </summary>
    static void Walk(World world, CharacterId man, Vector2 at) =>
        world.GiveOrder(man, TaskType.MoveCusOrdered, point: new Vector3(at.X, world.Walkability.GroundHeight(at.X, at.Y), at.Y));

    /// <summary>
    /// The living members of a loaded platoon, its leader first; none while it is not loaded.
    /// </summary>
    static List<CharacterId> Members(World world, int platoon)
    {
        if (platoon < 0 || world.Platoons.Find(platoon) is not { State: PlatoonState.Loaded, SquadId: >= 0 } p) return [];
        if (world.Squads.Find(p.SquadId) is not { } squad) return [];

        return [.. squad.Members.Where(world.Characters.IsAlive).OrderBy(m => m == squad.Leader ? 0 : 1)];
    }

    /// <summary>
    /// The turrets of outpost <paramref name="town"/> with their ranges.
    /// </summary>
    static List<(Vector2 At, float Range)> Turrets(World world, int town)
    {
        var turrets = new List<(Vector2, float)>();
        if (world.SystemOf<CombatSystem>() is not { } combat) return turrets;

        foreach (var site in world.Buildings.All)
            if (site.Town == town && site.Complete && combat.TurretPanelOf(world, site.Id) is { } panel) turrets.Add((Flat(site.Position), panel.Range));

        return turrets;
    }

    /// <summary>
    /// The town the leader's band comes from and is homed at: his <see cref="RaidLeader.Home"/>, or for one with none (the hunt captains) the town
    /// of <paramref name="faction"/> nearest <paramref name="near"/>; null when the game has none such.
    /// </summary>
    public static TownSite? Home(PopulationData data, RaidLeader leader, int faction, Vector2 near) =>
        leader.Home is { } home
            ? data.Sites.FirstOrDefault(s => s.Record.Id == home)
            : data.Sites.Where(s => data.FactionOfSite(s.Index) == faction)
                .OrderBy(s => Vector2.DistanceSquared(Flat(s.Position), near)).ThenBy(s => s.Index).FirstOrDefault();

    /// <summary>
    /// The leader a staging was made for.
    /// </summary>
    static RaidLeader? Leader(Staging s) => RaidLeaders.Find(s.Leader);

    /// <summary>
    /// How far a character stands from a point on the ground; infinity when it is not in the world.
    /// </summary>
    static float Distance(World world, CharacterId who, Vector2 at) =>
        world.Characters.TryResolveNext(who, out int slot) ? Vector2.Distance(Flat(world.Characters.Next[slot].Position), at) : float.PositiveInfinity;

    /// <summary>
    /// Game seconds since game hour <paramref name="hours"/>.
    /// </summary>
    static double Seconds(World world, double hours) => (world.GameHours - hours) * World.SecondsPerGameHour;

    /// <summary>
    /// A point on the ground.
    /// </summary>
    static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    /// <summary>
    /// The population and dialogue systems of <paramref name="world"/>.
    /// </summary>
    static PopulationSystem? Population(World world) => world.SystemOf<PopulationSystem>();

    /// <inheritdoc cref="Population"/>
    static DialogueSystem? Dialogue(World world) => world.SystemOf<DialogueSystem>();

    #endregion
}
