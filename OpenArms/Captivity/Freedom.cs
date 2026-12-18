using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;

namespace OpenArms.Captivity;

/// <summary>
/// Earned freedom (docs/open-arms.md "Earned freedom"): at 100 standing a slave asks a guard for its master, the guard sends for the master (its
/// master squad's leader, else the owner's nearest squad leader), the master walks over and speaks in its group's voice, and once the slave thanks it
/// the master frees it: the irons come off, the gear stays locked away, and the owner's relation with the player rises. The Holy Nation casts out a
/// slave who isn't human.
/// </summary>
/// <param name="crew">What the steps share.</param>
public sealed class Freedom(CaptivityCrew crew)
{
    #region Fields

    /// <summary>
    /// How near the slave the master comes to speak: 3 m.
    /// </summary>
    public const float Reach = 30;

    /// <summary>
    /// Game hours after the master spoke that the slave thanks it on its own.
    /// </summary>
    public const double ThanksHours = 0.5;

    /// <summary>
    /// The game hour each summoned master spoke (not saved: after a load the master speaks again).
    /// </summary>
    readonly Dictionary<ulong, double> _spoke = [];

    #endregion

    #region Asking

    /// <summary>
    /// The slave asks a guard for its master: the guard answers in its group's voice and sends for the master.
    /// </summary>
    public void Ask(CaptiveWorld cw, Held held, Found guard)
    {
        if (!CaptivityRules.MayAsk(held.Captive.Standing) || held.Captive.Summoned) return;

        cw.Bark(guard.Id, CaptivityLines.Freedom[Group(cw, held.Owner)].Guard);
        var master = MasterOf(cw, held, guard);
        held.Captive.Summoned = true;
        held.Captive.Master = cw.Lasting(master.Id);
    }

    /// <summary>
    /// The master: the leader of the slave's master squad, else of the owner's squad nearest the place, else the guard asked.
    /// </summary>
    static Found MasterOf(CaptiveWorld cw, Held held, Found guard)
    {
        if (cw.Resolve(cw.LeaderOf(held.Who.Cold.SlaveMaster)) is { } leader && leader.Cold.Faction == held.Owner) return leader;

        var near = cw.Guards(held.Owner, held.Captive.Place, CaptivityRules.WorkReach)
            .Select(g => cw.Resolve(cw.LeaderOf(g.Cold.SquadId)))
            .OfType<Found>();
        return CaptiveWorld.Nearest(near, held.Captive.Place) ?? guard;
    }

    /// <summary>
    /// The owner faction's group, for its voice.
    /// </summary>
    public static OwnerGroup Group(CaptiveWorld cw, int owner)
    {
        if (owner < 0 || owner >= cw.Population.Factions.Count) return OwnerGroup.Other;

        var faction = cw.Population.Factions[owner];
        return CaptivityRules.GroupOf(faction.Name, faction.FundamentalType, false, false);
    }

    #endregion

    #region The master

    /// <summary>
    /// The master sent for walks over and speaks; once thanked, or a while after speaking, it frees the slave. Null while it goes on; the master
    /// gone, the summons lapses.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held)
    {
        var captive = held.Captive;
        if (!captive.Summoned) return;
        if (cw.ByLasting(captive.Master) is not { } master || CaptiveWorld.Down(master.Cold))
        {
            Lapse(held);
            return;
        }

        if (Vector3.Distance(master.At, held.Who.At) > Reach)
        {
            if (!CaptivityCrew.Walking(master)) cw.Walk(master.Id, held.Who.At);
            return;
        }

        if (!_spoke.TryGetValue(held.Id, out double spoke))
        {
            Speak(cw, held, master);
            return;
        }

        if (cw.Now - spoke >= ThanksHours && !crew.SpeechOf(held.Id).Busy) Free(cw, held, master);
    }

    /// <summary>
    /// The master's words: pleased with the slave's work, it has come to see it as one of its own; the Holy Nation casts out one who isn't human.
    /// </summary>
    void Speak(CaptiveWorld cw, Held held, Found master)
    {
        _spoke[held.Id] = cw.Now;
        var lines = CastOut(cw, held) ? CaptivityLines.CastOut[..2] : [CaptivityLines.Freedom[Group(cw, held.Owner)].Master];
        crew.SpeechOf(held.Id).Say(cw.Now, [master.Id], lines);
    }

    /// <summary>
    /// Whether the Holy Nation casts the slave out: it isn't a Greenlander or Scorchlander.
    /// </summary>
    static bool CastOut(CaptiveWorld cw, Held held) => cw.IsHolyNation(held.Owner) && !CaptivityRules.IsHuman(held.Who.Cold.Race?.Name);

    /// <summary>
    /// The slave thanks the master and the master frees it.
    /// </summary>
    public void Free(CaptiveWorld cw, Held held, Found master)
    {
        string thanks = cw.IsHolyNation(held.Owner) ? CaptivityLines.ThanksHolyNation : CaptivityLines.Thanks;
        string release = CastOut(cw, held) ? CaptivityLines.CastOut[2] : CaptivityLines.Freedom[Group(cw, held.Owner)].Release;
        crew.SpeechOf(held.Id).Say(cw.Now, [held.Who.Id, master.Id], [thanks, release]);

        Unchain(cw, held);
        Befriend(cw, held.Owner, held.Who.Cold.Faction);
        cw.Notice(CaptivityLines.FreedNotice);
        Lapse(held);
    }

    /// <summary>
    /// The game's own release (DA 53): out of any cage, the slave state gone and the irons off.
    /// </summary>
    static void Unchain(CaptiveWorld cw, Held held)
    {
        if (held.Who.Cold.IsImprisoned) cw.LetOut(held.Who.Id);
        FixtureRegistry.FreeSlave(cw.World, held.Who.Slot, held.Who.Cold);
        if (LockSystem.ShackleSlot(held.Who.Cold) is { } irons && held.Who.Cold.Inventory is { } inventory) inventory.Remove(irons);
        CharacterRefresh.Refresh(cw.Population, held.Who.Cold, CharacterRefreshKind.Equipment);
    }

    /// <summary>
    /// The owner's relation with the freed player character's faction (<paramref name="player"/>) after a release: below 0 goes to 0, else it
    /// rises by 20.
    /// </summary>
    static void Befriend(CaptiveWorld cw, int owner, int player)
    {
        if (owner < 0 || player < 0) return;

        var relations = cw.Population.Relations;
        relations.Set(owner, player, CaptivityRules.RelationAfterRelease(relations.Get(owner, player)));
    }

    /// <summary>
    /// The summons ends.
    /// </summary>
    void Lapse(Held held)
    {
        held.Captive.Summoned = false;
        held.Captive.Master = 0;
        _spoke.Remove(held.Id);
    }

    #endregion
}
