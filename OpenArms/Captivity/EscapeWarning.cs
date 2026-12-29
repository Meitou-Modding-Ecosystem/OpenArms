using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using OpenArms.Slavery;

namespace OpenArms.Captivity;

/// <summary>
/// The warning before an escape (docs/open-arms.md "The warning"): when the game takes an enslaved player character for escaping, or its minder finds
/// it far off, a guard calls to it first and it has <see cref="GraceHours"/> to stop or get back to its Obedient Slave work. Still walking off then,
/// it is escaping and the guards go for it; walking off again within <see cref="RepeatHours"/> of a warning, it is escaping at once. Meanwhile the
/// owner's people start no fight with it (<see cref="CaptivityCrew.Allows"/>).
/// </summary>
/// <param name="crew">What the steps share.</param>
public sealed class EscapeWarning(CaptivityCrew crew)
{
    #region State

    /// <summary>
    /// How long a warned slave has to stop or get back to work, in game hours: about 5 seconds.
    /// </summary>
    public const double GraceHours = 0.05;

    /// <summary>
    /// How soon after a warning walking off again is an escape without one, in game hours: about 25 seconds.
    /// </summary>
    public const double RepeatHours = 0.25;

    /// <summary>
    /// How long a warned captive that was down or carried has, once on its feet again, to get up and back to its work, in game hours (about
    /// 10 seconds): its grace waits while it is down.
    /// </summary>
    public const double RecoverHours = 0.1;

    /// <summary>
    /// The game hour each warned captive's grace ends.
    /// </summary>
    readonly Dictionary<ulong, double> _graceEnds = [];

    /// <summary>
    /// The game hour each captive was last warned.
    /// </summary>
    readonly Dictionary<ulong, double> _warned = [];

    /// <summary>
    /// How far each captive was from the one it answers to when last warned, <see cref="float.NaN"/> when not known.
    /// </summary>
    readonly Dictionary<ulong, float> _warnedApart = [];

    #endregion

    #region Steps

    /// <summary>
    /// Whether a captive is in its grace after a warning.
    /// </summary>
    public bool OnGrace(ulong id) => _graceEnds.ContainsKey(id);

    /// <summary>
    /// The game took a captive for escaping (not its guards): unless it is caged or rising, it is its owner's obeying slave again, and it is warned
    /// (a slave off on a search, or one already warned, quietly). Fighting the owner's people (<see cref="FightsOwner"/>), or walking off again so
    /// soon, it is escaping at once.
    /// </summary>
    public void Tagged(CaptiveWorld cw, Held held, int master, bool searching)
    {
        var c = held.Who.Cold;
        if (!Takes(c.IsImprisoned, held.Captive.Rising.Count > 0)) return;

        FixtureRegistry.Enslave(cw.World, c, held.Owner, master);
        c.RecentlyWanted = 0;
        if (Ignores(searching, OnGrace(held.Id), Helpless(CaptiveWorld.Down(c), !c.CarriedBy.IsNone), cw.OurOrder(held.Who.Id, c))) return;

        if (FightsOwner(c.InCombat, TargetFaction(cw, c), held.Owner))
        {
            Escape(cw, held, Caller(cw, held));
            return;
        }

        var owner = cw.Resolve(SlaveOwners.Answerer(cw.World, c));
        float apart = owner is { } o ? Vector3.Distance(o.At, held.Who.At) : float.NaN;
        if (NoFault(owner is null || CaptiveWorld.Down(owner.Value.Cold), apart)) return;

        Warn(cw, held, Caller(cw, held), apart);
    }

    /// <summary>
    /// How far from the one it answers to a slave the game took for escaping is taken back as nobody's fault, in world units (300 m): the game
    /// tags a slave about 354 m from it outside towns, so that tag means the owner walked off; a slave that ran is warned and chased by its
    /// leash, measured from its guards.
    /// </summary>
    public const float OwnerAway = 3000;

    /// <summary>
    /// Whether a tag is nobody's fault and the slave is only taken back: the one it answers to (its owner character, else its master squad's
    /// leader) gone or down (the game frees a slave whose escort was beaten), or <see cref="OwnerAway"/> or more from it (the owner walked off).
    /// </summary>
    public static bool NoFault(bool ownerDown, float apart) => ownerDown || apart >= OwnerAway;

    /// <summary>
    /// How much farther from the one it answers to a slave tagged again within <see cref="RepeatHours"/> of a warning must be to be escaping, in
    /// world units (5 m): a burst of tags while it stays where it was (a fight round it, the game's walk-away test firing again) is one incident.
    /// </summary>
    public const float BurstSlack = 50;

    /// <summary>
    /// Whether a slave <paramref name="apart"/> from the one it answers to, warned at <paramref name="warnedApart"/>, has gone on away from it;
    /// unknown on either side counts as gone on (a minder's warning).
    /// </summary>
    public static bool WentOn(float warnedApart, float apart) => float.IsNaN(warnedApart) || float.IsNaN(apart) || apart > warnedApart + BurstSlack;

    /// <summary>
    /// Whether a slave the game took for escaping is only taken back, with no warning and nothing counted against it: off on a search, still on
    /// the grace of a warning, down or carried, or walking where its guards sent it (an order of ours: following its escort's guide, to work, to
    /// roll call). The game's walk-away test now and then takes such a walk for running off; counted as a walk-off, two of those within a quarter
    /// hour made it a runaway, chased and its standing lost though it did as it was told.
    /// </summary>
    public static bool Ignores(bool searching, bool onGrace, bool helpless, bool ourOrder) => searching || onGrace || helpless || ourOrder;

    /// <summary>
    /// Whether a slave is fighting its owner's people: in a fight whose target is one of the owner's. A slave fighting for its master (the game's
    /// own slave goal, against raiders of the owner's camp) is not: taken for a runaway at once, every raid on the camp turned its slaves into runaways.
    /// </summary>
    public static bool FightsOwner(bool inCombat, int targetFaction, int owner) => inCombat && targetFaction >= 0 && targetFaction == owner;

    /// <summary>
    /// The faction of the character a fighter's task is aimed at, -1 for none.
    /// </summary>
    static int TargetFaction(CaptiveWorld cw, CharacterCold c) =>
        c.Running is { } running && cw.Resolve(running.Target) is { } target ? target.Cold.Faction : -1;

    /// <summary>
    /// Whether a captive can't be running: down or carried (one a guard carried back to its cell was taken for escaping and chased on its shoulder).
    /// </summary>
    public static bool Helpless(bool down, bool carried) => down || carried;

    /// <summary>
    /// Whether the warning takes back a captive the game took for escaping: not in a cell (the game's own) and not in a revolt.
    /// </summary>
    public static bool Takes(bool caged, bool rising) => !caged && !rising;

    /// <summary>
    /// A guard calls to a slave walking off and its grace begins; walking off again so soon after a warning, it is escaping at once.
    /// </summary>
    public void Warn(CaptiveWorld cw, Held held, Found? caller, float apart = float.NaN)
    {
        if (Repeats(_warned.GetValueOrDefault(held.Id, double.NegativeInfinity), cw.Now))
        {
            if (WentOn(_warnedApart.GetValueOrDefault(held.Id, float.NaN), apart)) Escape(cw, held, caller);
            else _graceEnds[held.Id] = cw.Now + GraceHours;
            return;
        }

        _warned[held.Id] = cw.Now;
        _warnedApart[held.Id] = apart;
        _graceEnds[held.Id] = cw.Now + GraceHours;
        CaptivityBook.CalledBack(held.Captive);
        if (caller is { } guard) cw.Bark(guard.Id, CaptiveWorld.Pick(CaptivityLines.EscapeWarning, (ulong)cw.World.Tick));
    }

    /// <summary>
    /// Whether a walk-off at <paramref name="now"/> after a warning at <paramref name="warned"/> is escaping at once (a load that put the clock back
    /// forgets the warning).
    /// </summary>
    public static bool Repeats(double warned, double now) => now >= warned && now - warned < RepeatHours;

    /// <summary>
    /// A warned captive's step: when its grace is over it is let be if it stopped or is back at its work (or off on a search), else it is escaping.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held, bool searching)
    {
        if (!_graceEnds.TryGetValue(held.Id, out double ends) || !Over(ends, cw.Now)) return;

        var c = held.Who.Cold;
        if (Helpless(CaptiveWorld.Down(c), !c.CarriedBy.IsNone))
        {
            _graceEnds[held.Id] = cw.Now + RecoverHours;
            return;
        }

        _graceEnds.Remove(held.Id);
        if (Minder.Obeying(cw, held.Who) || searching || c.IsImprisoned) return;

        Escape(cw, held, Caller(cw, held));
    }

    /// <summary>
    /// Whether a grace ending at <paramref name="ends"/> is over at <paramref name="now"/>: it has come, or the clock went back (a load).
    /// </summary>
    public static bool Over(double ends, double now) => now >= ends || ends - now > Math.Max(GraceHours, RecoverHours);

    /// <summary>
    /// A captive out of the book.
    /// </summary>
    public void Forget(ulong id)
    {
        _graceEnds.Remove(id);
        _warned.Remove(id);
        _warnedApart.Remove(id);
    }

    /// <summary>
    /// The captive is escaping: the guard who saw it and its guards go for it; with nobody there it is simply loose, and stops where its guards sent
    /// it (left on its walk, a slave lost by its escort walked on alone to the next town).
    /// </summary>
    void Escape(CaptiveWorld cw, Held held, Found? caller)
    {
        _graceEnds.Remove(held.Id);
        if (caller is { } guard)
        {
            crew.Raise(cw, held, guard, CaptivityLines.MinderAlarm);
            return;
        }

        FixtureRegistry.TagEscaped(cw.World, held.Who.Cold);
        held.Captive.Escaped = true;
        cw.Halt(held.Who);
    }

    /// <summary>
    /// Who calls to the captive: its minder, else the owner's nearest person within <see cref="CaptivityRules.GuardReach"/>; null for nobody.
    /// </summary>
    static Found? Caller(CaptiveWorld cw, Held held) =>
        Minder.Standing(cw, held) ?? CaptiveWorld.Nearest(cw.Guards(held.Owner, held.Who.At, CaptivityRules.GuardReach), held.Who.At);

    #endregion
}
