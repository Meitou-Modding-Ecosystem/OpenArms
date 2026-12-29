using System.Collections.Frozen;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;

namespace OpenArms.Captivity;

/// <summary>
/// What the steps of playing as a slave share (docs/open-arms.md "Playing as a slave"): each captive's speech and day out, who guards it, the leash,
/// breakfast, and putting a runaway back in its cage.
/// </summary>
public sealed class CaptivityCrew
{
    #region Speech and outings

    /// <summary>
    /// Each captive's speech.
    /// </summary>
    readonly Dictionary<ulong, Speech> _speech = [];

    /// <summary>
    /// Each captive's day out.
    /// </summary>
    readonly Dictionary<ulong, Outing> _outings = [];

    /// <summary>
    /// A captive's speech.
    /// </summary>
    public Speech SpeechOf(ulong id) => _speech.TryGetValue(id, out var speech) ? speech : _speech[id] = new Speech();

    /// <summary>
    /// A captive's day out.
    /// </summary>
    public Outing OutingOf(ulong id) => _outings.TryGetValue(id, out var outing) ? outing : _outings[id] = new Outing();

    /// <summary>
    /// Whether a captive's day out has begun (without starting one).
    /// </summary>
    public bool Began(ulong id) => _outings.TryGetValue(id, out var outing) && !double.IsNaN(outing.Began);

    /// <summary>
    /// Ends a captive's day out.
    /// </summary>
    public void EndOuting(ulong id) => _outings.Remove(id);

    /// <summary>
    /// Forgets a captive; its last lines are still said.
    /// </summary>
    public void Forget(ulong id)
    {
        _outings.Remove(id);
        _chased.Remove(id);
        _returning.Remove(id);
        _rationed.Remove(id);
    }

    /// <summary>
    /// Says the due lines of every speech.
    /// </summary>
    public void Speak(CaptiveWorld cw)
    {
        foreach (var speech in _speech.Values) speech.Step(cw);
    }

    /// <summary>
    /// Queues lines said by the nearest of the captive's guards, or the two nearest taking turns.
    /// </summary>
    public void Say(CaptiveWorld cw, Held held, IEnumerable<string> lines, int speakers = 1)
    {
        var who = GuardsOf(cw, held)
            .OrderBy(g => Vector3.DistanceSquared(g.At, held.Who.At))
            .Take(speakers)
            .Select(g => g.Id)
            .ToList();
        SpeechOf(held.Id).Say(cw.Now, who, lines);
    }

    #endregion

    #region Guards

    /// <summary>
    /// Everyone who keeps the captive on its leash: its guards and any of the owner's people within twice the chase distance.
    /// </summary>
    public static List<Found> Watchers(CaptiveWorld cw, Held held)
    {
        var watchers = GuardsOf(cw, held);
        var near = cw.Guards(held.Owner, held.Who.At, CaptivityRules.LeashChase * 2);
        watchers.AddRange(near.Where(n => watchers.All(w => w.Id != n.Id)));
        return watchers;
    }

    /// <summary>
    /// The captive's guards: its escort on the road, else every guard of its place.
    /// </summary>
    public static List<Found> GuardsOf(CaptiveWorld cw, Held held) => held.Captive.Stage == Stage.Travelling
        ? Guards.Members(cw, Guards.EscortTag(held.Id))
        : Guards.At(cw, held.Captive, held.Owner);

    /// <summary>
    /// Walks the guards round a point, those further than <paramref name="reach"/> from it and not on their way already.
    /// </summary>
    public static void Surround(CaptiveWorld cw, IEnumerable<Found> guards, Vector3 at, float reach)
    {
        int i = 0;
        foreach (var guard in guards)
        {
            var spot = at + Ring(i++, reach * 0.5f);
            if (Vector3.Distance(guard.At, at) > reach && !CaptiveWorld.Down(guard.Cold) && !Walking(guard)) cw.Walk(guard.Id, spot);
        }
    }

    /// <summary>
    /// Whether a character is on its way somewhere already (an order given again each step would restart its path).
    /// </summary>
    public static bool Walking(Found who) => who.Cold.Running?.Row == Meitou.Data.Gameplay.Ai.TaskType.MoveCusOrdered;

    /// <summary>
    /// The <paramref name="i"/>th spot of eight round a point.
    /// </summary>
    public static Vector3 Ring(int i, float radius)
    {
        float angle = i % 8 * MathF.PI / 4;
        return new Vector3(MathF.Cos(angle) * radius, 0, MathF.Sin(angle) * radius);
    }

    #endregion

    #region Leash

    /// <summary>
    /// How long a guard has to carry a downed runaway back to its cage before it is put straight in, in game hours: about a minute and a half.
    /// </summary>
    public const double ReturnHours = 0.8;

    /// <summary>
    /// How long the guards keep after a runaway, in game hours: about two minutes. One they could not reach (below the camp's cliff) had a fresh
    /// guard sent after it every few seconds until the whole camp was out.
    /// </summary>
    public const double ChaseHours = 1;

    /// <summary>
    /// The captives the guards chase now: the guards sent and the game hour the chase began.
    /// </summary>
    readonly Dictionary<ulong, (HashSet<CharacterId> Chasers, double Since)> _chased = [];

    /// <summary>
    /// The captives being carried back: the cage and the game hour the carry began. Not saved: after a load a captive still out is let be.
    /// </summary>
    readonly Dictionary<ulong, (string Cage, double Since)> _returning = [];

    /// <summary>
    /// The captives the owner's people start no fight with, by character with their owner's index: those not chased, escaped, rising or caged.
    /// Read by the engagement filter on any thread.
    /// </summary>
    volatile FrozenDictionary<CharacterId, int> _spared = FrozenDictionary<CharacterId, int>.Empty;

    /// <summary>
    /// Whether the guards chase a captive.
    /// </summary>
    public bool Chased(ulong id) => _chased.ContainsKey(id);

    /// <summary>
    /// Publishes the spared captives for the engagement filter.
    /// </summary>
    public void Spare(IEnumerable<KeyValuePair<CharacterId, int>> spared) => _spared = spared.ToFrozenDictionary();

    /// <summary>
    /// Whether a captive is spared: not chased, escaped, rising or in a cell.
    /// </summary>
    public bool Spared(ulong id, PlayerCaptive captive, CharacterCold c) =>
        Spared(Chased(id), captive.Escaped, captive.Rising.Count > 0, c.IsImprisoned);

    /// <summary>
    /// Whether a captive is spared, from whether it is chased, escaped, rising or in a cell.
    /// </summary>
    public static bool Spared(bool chased, bool escaped, bool rising, bool caged) => !chased && !escaped && !rising && !caged;

    /// <summary>
    /// Whether a fight may start: the owner's people start none with a spared captive (one the game took for escaping is warned first,
    /// <see cref="EscapeWarning"/>), unless the player ordered it or it is a defence.
    /// </summary>
    public bool Allows(World world, in EngageAsk ask)
    {
        if (ask.Picked || ask.Defensive || !_spared.TryGetValue(ask.Target, out int owner)) return true;

        bool byOwner = world.Characters.TryResolveNext(ask.Attacker, out int slot) && world.Characters.Cold(slot) is { } a && a.Faction == owner;
        return !Refuses(ask.Picked, ask.Defensive, spared: true, byOwner);
    }

    /// <summary>
    /// Whether a fight is refused, from whether the player ordered it, it is a defence, its target is spared and its attacker is one of the owner's.
    /// </summary>
    public static bool Refuses(bool picked, bool defensive, bool spared, bool byOwner) => !picked && !defensive && spared && byOwner;

    /// <summary>
    /// The leash on a captive out under guard: a warning at <see cref="CaptivityRules.LeashWarning"/> from the nearest guard, a chase at
    /// <see cref="CaptivityRules.LeashChase"/>, measured from the way to the work it was <paramref name="sentTo"/> when that is nearer
    /// (<see cref="CaptivityRules.LeashDistance"/>). False when it has no guard left.
    /// </summary>
    public bool Leash(CaptiveWorld cw, Held held, Vector3? sentTo = null)
    {
        var guards = Watchers(cw, held);
        if (guards.Count == 0) return false;

        var nearest = CaptiveWorld.Nearest(guards, held.Who.At)!.Value;
        var from = sentTo is null ? (Vector3?)null : held.Captive.Place;
        float off = CaptivityRules.LeashDistance(Vector3.Distance(nearest.At, held.Who.At), held.Who.At, from, sentTo);
        switch (CaptivityRules.Leash(off))
        {
            case 0:
                held.Captive.Warned = false;
                break;
            case 1 when !held.Captive.Warned:
                held.Captive.Warned = true;
                cw.Bark(nearest.Id, CaptiveWorld.Pick(CaptivityLines.LeashWarning, (ulong)cw.World.Tick));
                break;
            case 2:
                Chase(cw, held, guards, nearest);
                break;
        }

        return true;
    }

    /// <summary>
    /// A guard (a minder) finds the captive gone: it is an escaping slave, and that guard and its place's guards go for it.
    /// </summary>
    public void Raise(CaptiveWorld cw, Held held, Found caller, string[] lines)
    {
        Chase(cw, held, GuardsOf(cw, held), caller, lines);
    }

    /// <summary>
    /// The captive ran: it is an escaping slave and its guards go for it.
    /// </summary>
    void Chase(CaptiveWorld cw, Held held, List<Found> guards, Found caller, string[]? lines = null)
    {
        FixtureRegistry.TagEscaped(cw.World, held.Who.Cold);
        held.Captive.Escaped = true;
        if (_spared.ContainsKey(held.Who.Id)) _spared = _spared.Where(s => s.Key != held.Who.Id).ToFrozenDictionary();
        cw.Bark(caller.Id, CaptiveWorld.Pick(lines ?? CaptivityLines.LeashChase, (ulong)cw.World.Tick));
        var chasers = Chasers(guards.Where(g => g.Id != caller.Id).Prepend(caller).ToList(), held.Who.At);
        _chased[held.Id] = ([.. chasers.Select(g => g.Id)], cw.Now);
        foreach (var guard in chasers) cw.Attack(guard.Id, held.Who.Id);
    }

    /// <summary>
    /// The guards who go for a captive: the first (the caller, when it leads the list) and the nearest others, <see cref="CaptivityRules.Chasers"/>
    /// in all. Every guard of a place ordered at once sent a whole Reaver town after one slave.
    /// </summary>
    public static List<Found> Chasers(IReadOnlyList<Found> guards, Vector3 at)
    {
        if (guards.Count == 0) return [];

        var rest = guards.Skip(1).ToList();
        var nearest = CaptivityRules.NearestOf([.. rest.Select(g => g.At)], at, CaptivityRules.Chasers - 1);
        return [guards[0], .. nearest.Select(i => rest[i])];
    }

    /// <summary>
    /// A chased captive: the guards sent keep after it (no others: <see cref="ChaseHours"/>), and once it is down it is a slave again, its standing
    /// gone, and the nearest guard carries it back to its cage. With none of them left standing, or past <see cref="ChaseHours"/>, they give up and
    /// it is loose.
    /// </summary>
    /// <param name="onRoad">The captive is on the road with its escort: a captive caught there stays with it, and is not carried back to the cell it
    /// left (which sent it back to the start of the road, day after day).</param>
    public void Pursue(CaptiveWorld cw, Held held, int master, bool onRoad = false)
    {
        if (!_chased.TryGetValue(held.Id, out var chase)) return;

        if (!CaptiveWorld.Down(held.Who.Cold))
        {
            var chasers = chase.Chasers.Select(cw.Resolve).OfType<Found>().Where(g => !CaptiveWorld.Down(g.Cold)).ToList();
            if (GivesUp(chase.Since, cw.Now, chasers.Count))
            {
                _chased.Remove(held.Id);
                return;
            }

            foreach (var guard in chasers.Where(g => g.Cold.Running?.Target != held.Who.Id)) cw.Attack(guard.Id, held.Who.Id);
            return;
        }

        FixtureRegistry.Enslave(cw.World, held.Who.Cold, held.Owner, master);
        held.Captive.Escaped = false;
        _chased.Remove(held.Id);
        CaptivityBook.Disgraced(held.Captive);
        if (!CarriedBack(onRoad) || cw.World.Fixtures.Find(held.Captive.Cage) is not { } cage) return;

        var chasers = chase.Chasers.Select(cw.Resolve).OfType<Found>();
        CarryBack(cw, held, cage, [.. chasers, .. GuardsOf(cw, held)]);
    }

    /// <summary>
    /// Whether a captive caught is carried back to its cell: not on the road, where its escort takes it on.
    /// </summary>
    public static bool CarriedBack(bool onRoad) => !onRoad;

    /// <summary>
    /// Whether the guards give up a chase begun at <paramref name="since"/>: none of them is left standing, or it has gone on
    /// <see cref="ChaseHours"/> (a load that put the clock back ends it).
    /// </summary>
    public static bool GivesUp(double since, double now, int standing) => standing == 0 || now - since >= ChaseHours || now < since;

    /// <summary>
    /// The nearest standing guard, its chasers first among them, picks the downed captive up and carries it to its cage; with none who can, it is put
    /// straight in only when that cage is near (<see cref="PutsStraightIn"/>), else left where it fell as its owner's slave.
    /// </summary>
    void CarryBack(CaptiveWorld cw, Held held, Fixture cage, IEnumerable<Found> guards)
    {
        var standing = guards.Where(g => !CaptiveWorld.Down(g.Cold));
        if (CaptiveWorld.Nearest(standing, held.Who.At) is { } carrier && cw.Carry(carrier.Id, held.Who.Id, cage))
        {
            _returning[held.Id] = (cage.Id, cw.Now);
            return;
        }

        if (PutsStraightIn(Vector3.Distance(held.Who.At, cage.Position))) cw.Cage(held.Who.Id, cage);
    }

    /// <summary>
    /// How far from its cage a caught captive no guard can carry may still be put straight in, in world units (100 m). Put in from anywhere, a slave
    /// caught 5.6 km away was in its old cell within minutes.
    /// </summary>
    public const float StraightInReach = 1000;

    /// <summary>
    /// Whether a caught captive no guard can carry is put straight into its cage <paramref name="apart"/> away.
    /// </summary>
    public static bool PutsStraightIn(float apart) => apart <= StraightInReach;

    /// <summary>
    /// A captive being carried back to its cage: true until it is in (the cage is locked then). Still not in after <see cref="ReturnHours"/> (twice
    /// that while it is carried), it is put straight in; up on its own feet, it is let be.
    /// </summary>
    public bool Returning(CaptiveWorld cw, Held held)
    {
        if (!_returning.TryGetValue(held.Id, out var back)) return false;

        var c = held.Who.Cold;
        var cage = cw.World.Fixtures.Find(back.Cage);
        if (c.IsImprisoned || cage is null || !CaptiveWorld.Down(c) && c.CarriedBy.IsNone)
        {
            _returning.Remove(held.Id);
            if (c.IsImprisoned && cw.CageOf(c) is { } inside) cw.World.Fixtures.SetLocked(inside, true);
            return false;
        }

        bool carried = !c.CarriedBy.IsNone;
        if (!ReturnOver(back.Since, cw.Now, carried)) return true;

        _returning.Remove(held.Id);
        cw.Cage(held.Who.Id, cage);
        return false;
    }

    /// <summary>
    /// Whether a carry back begun at <paramref name="since"/> has run out at <paramref name="now"/>: after <see cref="ReturnHours"/>, twice that while
    /// the captive is <paramref name="carried"/>; a load that put the clock back ends it.
    /// </summary>
    public static bool ReturnOver(double since, double now, bool carried) => now - since >= ReturnHours * (carried ? 2 : 1) || now < since;

    #endregion

    #region Breakfast

    /// <summary>
    /// Feeds the hungry among the captive and the slaves with it: under 150 nutrition each gets 30.
    /// </summary>
    public static void Breakfast(CaptiveWorld cw, Found player, IEnumerable<CharacterId> slaves)
    {
        Feed(player.Cold);
        foreach (var slave in slaves)
        {
            if (cw.Resolve(slave) is { } found) Feed(found.Cold);
        }
    }

    /// <summary>
    /// The game day each captive last got its ration (<see cref="Ration"/>). Not saved: after a load a hungry captive may get one more.
    /// </summary>
    readonly Dictionary<ulong, long> _rationed = [];

    /// <summary>
    /// The morning ration of a captive whose stage has no breakfast of its own (<see cref="CaptivityRules.Rationed"/>): fed as at breakfast once a
    /// game day from roll call on. Without it a captive held in its cell, waiting or on the road was never fed and starved into knockouts.
    /// </summary>
    public void Ration(CaptiveWorld cw, Held held)
    {
        long? last = _rationed.TryGetValue(held.Id, out long day) ? day : null;
        if (!CaptivityRules.RationDue(last, cw.Today, cw.HourOfDay)) return;

        _rationed[held.Id] = cw.Today;
        Feed(held.Who.Cold);
    }

    /// <summary>
    /// Feeds one when hungry.
    /// </summary>
    static void Feed(CharacterCold c)
    {
        if (c.Medical is { } medical) medical.Hunger = CaptivityRules.Fed(medical.Hunger);
    }

    #endregion
}
