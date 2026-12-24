using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using OpenArms.Slavery;

namespace OpenArms.Overseeing;

/// <summary>
/// What a travel pole's panel offers: putting a slave of the caravan near it on it, and taking off the caravan's slave it holds.
/// </summary>
public readonly record struct PoleOffer(bool CanPole, bool Holds);

/// <summary>
/// Travel poles on the road (docs/open-arms.md "Caravan"): the player puts a slave of an overseer's caravan near one on it, to keep it safe a while,
/// and takes it off again to follow on. The slave's own cage stays its home.
/// </summary>
public sealed class TravelPoles
{
    #region State

    /// <summary>
    /// How near a travel pole a slave of the caravan must be to be put on it: 30 m.
    /// </summary>
    public const float Reach = 300;

    /// <summary>
    /// What each travel pole of the player's offers now, by site id, replaced whole.
    /// </summary>
    volatile IReadOnlyDictionary<string, PoleOffer> _offers = new Dictionary<string, PoleOffer>();

    /// <summary>
    /// What each travel pole of the player's offers now, by site id: only poles that offer something.
    /// </summary>
    public IReadOnlyDictionary<string, PoleOffer> Offers => _offers;

    #endregion

    /// <summary>
    /// Whether a building record is the travel pole: by its id, so a mod renaming it changes nothing.
    /// </summary>
    public static bool IsTravelPole(string record) => record == SlaveGear.TravelPoleRecord;

    #region Offers

    /// <summary>
    /// Works out what each travel pole offers.
    /// </summary>
    public void Publish(World world, OverseerBoard board, IReadOnlySet<string> reserved)
    {
        var offers = new Dictionary<string, PoleOffer>();
        var pens = board.Desks.Values.SelectMany(d => d.Pens).ToList();
        var away = pens.Where(p => p.Away).ToList();
        foreach (var pole in Poles(world))
        {
            bool holds = Held(world, pole, pens) is not null;
            bool can = away.Count > 0 && Open(world, pole, reserved) && Nearest(world, pole, away) is not null;
            if (holds || can) offers[pole.Building] = new PoleOffer(can, holds);
        }

        _offers = offers;
    }

    /// <summary>
    /// Puts the caravan's slave nearest the pole on it, unless a pen keeps the pole for its slave.
    /// </summary>
    public void Pole(World world, OverseerBoard board, string site, IReadOnlySet<string> reserved)
    {
        var away = board.Desks.Values.SelectMany(d => d.Pens).Where(p => p.Away).ToList();
        if (Poles(world).FirstOrDefault(p => p.Building == site && Open(world, p, reserved)) is not { } pole) return;
        if (Nearest(world, pole, away) is not { } who) return;

        world.Fixtures.Imprison(world, who, pole);
    }

    /// <summary>
    /// Whether a pole can take a slave: free, and no pen keeps it for its slave who is out.
    /// </summary>
    static bool Open(World world, Fixture pole, IReadOnlySet<string> reserved) =>
        FixtureRegistry.IsFree(world.Characters, pole) && !reserved.Contains(pole.Id);

    /// <summary>
    /// Takes the caravan's slave off the pole, to follow on.
    /// </summary>
    public void Unpole(World world, OverseerBoard board, string site)
    {
        var pens = board.Desks.Values.SelectMany(d => d.Pens).ToList();
        foreach (var pole in Poles(world).Where(p => p.Building == site))
        {
            if (Held(world, pole, pens) is { } who) world.Fixtures.Release(world, who, pole.Owner);
        }
    }

    #endregion

    #region Reading

    /// <summary>
    /// The player's slave of a pen, on a pole or in a cage of the player's that is not the pen's own; none else.
    /// </summary>
    public static CharacterId Poled(World world, Pen pen)
    {
        if (pen.Slave == 0) return CharacterId.None;

        var who = world.LastingIds.Find(new LastingId(pen.Slave));
        var table = world.Characters;
        if (who.IsNone || !table.TryResolveNext(who, out int slot) || !table.Next[slot].Alive) return CharacterId.None;
        if (table.Cold(slot) is not { IsImprisoned: true, InWhat: { } holder } c || holder == pen.Cage || !PenSight.IsPlayersSlave(world, c))
            return CharacterId.None;

        return world.Fixtures.Find(holder) is { } fixture && Played.Faction(world, fixture.Owner) ? who : CharacterId.None;
    }

    /// <summary>
    /// The player's travel poles.
    /// </summary>
    IEnumerable<Fixture> Poles(World world)
    {
        foreach (var spot in world.Fixtures.CageSpots(world.Characters))
        {
            if (!Played.Faction(world, spot.Owner) || !IsTravelPole(spot.Record)) continue;
            if (world.Fixtures.Find(spot.Id) is { } pole) yield return pole;
        }
    }

    /// <summary>
    /// The pen slave the pole holds, if any.
    /// </summary>
    static CharacterId? Held(World world, Fixture pole, List<Pen> pens)
    {
        foreach (var pen in pens)
        {
            var who = Poled(world, pen);
            if (!who.IsNone && world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot)?.InWhat == pole.Id) return who;
        }

        return null;
    }

    /// <summary>
    /// The caravan's slave nearest the pole within <see cref="Reach"/>, out and following, of the pole's owner: in a shared game a clan's pole never
    /// takes another player's slave.
    /// </summary>
    static CharacterId? Nearest(World world, Fixture pole, List<Pen> away)
    {
        CharacterId? best = null;
        float nearest = Reach;
        foreach (var pen in away)
        {
            var who = pen.Slave == 0 ? CharacterId.None : world.LastingIds.Find(new LastingId(pen.Slave));
            if (who.IsNone || !world.Characters.TryResolveNext(who, out int slot)) continue;
            if (world.Characters.Cold(slot) is not { IsImprisoned: false } c || !PenSight.IsSlaveOf(world, c, pole.Owner)) continue;

            float distance = Vector3.Distance(world.Characters.Next[slot].Position, pole.Position);
            if (distance <= nearest) (best, nearest) = (who, distance);
        }

        return best;
    }

    #endregion
}
