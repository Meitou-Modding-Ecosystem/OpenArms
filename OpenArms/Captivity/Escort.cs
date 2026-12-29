using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Locks;

namespace OpenArms.Captivity;

/// <summary>
/// Sold on (docs/open-arms.md "Sold on"): the morning after the first day a slaver escort walks the player in irons town by town to Eyesocket, or to
/// Rebirth for the Holy Nation, which buys no slaves; each evening it cages the player in the town it reached. At Eyesocket it walks the player to
/// the nearest slaver, who buys it as the overseer's market trip's slaves are bought; at Rebirth the Holy Nation keeps it. Where the place holding the player is the last slave trading place, the player is bought there.
/// Then the new owner welcomes its slaves and the daily work begins.
/// </summary>
/// <param name="crew">What the steps share.</param>
public sealed class Escort(CaptivityCrew crew)
{
    #region Fields

    /// <summary>
    /// How near a town's centre a cage for the night or the end of the road must be: 300 m.
    /// </summary>
    public const float TownCageReach = 3000;

    /// <summary>
    /// The hour from which the escort stops for the night at the town it reaches.
    /// </summary>
    public const double EveningHour = 14;

    /// <summary>
    /// Game hours the escort has to arrive before the player counts as loose.
    /// </summary>
    public const double ArriveHours = 0.5;

    /// <summary>
    /// How near the player the escort keeps on the road: 10 m.
    /// </summary>
    public const float Close = 100;

    /// <summary>
    /// Game hours between orders on the road.
    /// </summary>
    public const double OrderHours = 0.25;

    #endregion

    #region Setting out

    /// <summary>
    /// The captive's last stop (<see cref="CaptivityRules.Destination"/>), -1 when it is there already or there is nowhere else to go. A captive held
    /// at Rebirth is the Holy Nation's to keep, whatever the owner's faction is called.
    /// </summary>
    public static int Destination(CaptiveWorld cw, PlayerCaptive captive, int owner)
    {
        var towns = cw.Towns();
        bool holyNation = HolyNationKeeps(cw, captive, owner, towns);
        return CaptivityRules.Destination(holyNation, new Vector2(captive.Place.X, captive.Place.Z), towns, captive.Town);
    }

    /// <summary>
    /// Whether the Holy Nation keeps the captive (<see cref="CaptivityRules.HolyNationKeeps"/>).
    /// </summary>
    public static bool HolyNationKeeps(
        CaptiveWorld cw, PlayerCaptive captive, int owner, List<(int Site, string Name, Vector2 At, bool Trades)>? towns = null)
    {
        string? here = (towns ?? cw.Towns()).Where(t => t.Site == captive.Town).Select(t => t.Name).FirstOrDefault();
        return CaptivityRules.HolyNationKeeps(cw.IsHolyNation(owner), here);
    }

    /// <summary>
    /// Sale day: the escort comes for the player and they set out; with nowhere else to go the player is bought where it is.
    /// </summary>
    public void Start(CaptiveWorld cw, Held held)
    {
        var captive = held.Captive;
        int destination = Destination(cw, captive, held.Owner);
        if (destination < 0 || Guards.Spawn(cw, Guards.EscortTag(held.Id), captive, held.Owner) is not { } escort)
        {
            Arrive(cw, held, captive.Town);
            return;
        }

        captive.Destination = destination;
        captive.NextStop = Next(cw, held.Who.At, destination);
        CaptivityBook.Enter(captive, Stage.Travelling, cw.Now);
        crew.EndOuting(held.Id);
    }

    /// <summary>
    /// The next town on the road from a point.
    /// </summary>
    static int Next(CaptiveWorld cw, Vector3 at, int destination) =>
        CaptivityRules.NextStop(new Vector2(at.X, at.Z), destination, [.. cw.Towns().Select(t => (t.Site, t.At))]);

    #endregion

    #region The road

    /// <summary>
    /// One step on the road: the morning start, the walk, the night stop and the end of the road. False when the escort is gone and the player
    /// is loose.
    /// </summary>
    public bool Step(CaptiveWorld cw, Held held)
    {
        var escort = Guards.Members(cw, Guards.EscortTag(held.Id));
        if (escort.Count == 0) return cw.Now - held.Captive.Since < ArriveHours;

        var outing = crew.OutingOf(held.Id);
        if (double.IsNaN(outing.Began))
        {
            SetOut(cw, held, escort, outing);
            return true;
        }

        if (outing.Site == CampSite && !held.Who.Cold.IsImprisoned && CaptiveWorld.Down(held.Who.Cold))
        {
            Tend(cw, held, escort, outing);
            return true;
        }

        if (held.Who.Cold.IsImprisoned || outing.Site == CampSite)
        {
            Morning(cw, held, escort, outing);
            return true;
        }

        if (outing.Opened is false)
        {
            SetOut(cw, held, escort, outing);
            return true;
        }

        if (CaptiveWorld.Down(held.Who.Cold))
        {
            Tend(cw, held, escort, outing);
            return true;
        }

        if (Bleeds(held.Who.Cold.Medical?.Bleeding ?? 0) && Bandage(cw, held, escort)) return true;

        Walk(cw, held, escort, outing);
        return true;
    }

    /// <summary>
    /// The outing site that marks a night camped on the road.
    /// </summary>
    const string CampSite = "camp";

    /// <summary>
    /// Nightfall between towns: the escort camps round the player where it stands.
    /// </summary>
    void Camp(CaptiveWorld cw, Held held, Outing outing)
    {
        crew.Say(cw, held, CaptivityLines.EscortNight);
        outing.Begin(cw.Now);
        outing.Site = CampSite;
        cw.Walk(held.Who.Id, held.Who.At);
    }

    /// <summary>
    /// The escort comes to the player's cell, takes the gear and the player out of it and they set off.
    /// </summary>
    void SetOut(CaptiveWorld cw, Held held, List<Found> escort, Outing outing)
    {
        var carrier = CaptiveWorld.Nearest(escort, held.Who.At)!.Value;
        if (Vector3.Distance(carrier.At, held.Who.At) > Close * 2)
        {
            CaptivityCrew.Surround(cw, escort, held.Who.At, Close);
            return;
        }

        if (held.Who.Cold.IsImprisoned) cw.LetOut(held.Who.Id);
        FixtureRegistry.Enslave(cw.World, held.Who.Cold, held.Owner, carrier.Cold.SquadId);
        Gear.Pack(cw, held.Id, held.Captive, carrier);
        crew.Say(cw, held, CaptivityLines.EscortSetsOut);
        outing.Begin(cw.Now);
        outing.Opened = true;
    }

    /// <summary>
    /// Whether the captive's escort has come for it and set out: until then the place's guards stay its master.
    /// </summary>
    public bool Here(ulong id) => crew.Began(id);

    /// <summary>
    /// Caged or camped for the night: at roll call the escort sets out again.
    /// </summary>
    void Morning(CaptiveWorld cw, Held held, List<Found> escort, Outing outing)
    {
        CaptivityCrew.Surround(cw, escort, held.Who.At, Close);
        if (!CaptivityRules.Reached(outing.Began, cw.Now, CaptivityRules.RollCallHour)) return;

        outing.Site = null;
        outing.Opened = false;
        SetOut(cw, held, escort, outing);
    }

    /// <summary>
    /// The walk to the next town, the escort round the player; at the town it goes on, stops for the night or ends the road.
    /// </summary>
    void Walk(CaptiveWorld cw, Held held, List<Found> escort, Outing outing)
    {
        var captive = held.Captive;
        if (cw.TownAt(captive.NextStop) is not { } town)
        {
            Arrive(cw, held, captive.Town);
            return;
        }

        if (Vector3.Distance(held.Who.At, town) <= CaptivityRules.TownArrival)
        {
            Reached(cw, held, escort, outing, town);
            return;
        }

        if (!CaptivityRules.WorkHours(cw.HourOfDay))
        {
            Camp(cw, held, outing);
            return;
        }

        Lead(cw, held, escort, outing, town);
    }

    /// <summary>
    /// How far the escort's guide goes ahead of the player before it stops for it: 8 m.
    /// </summary>
    public const float GuideLead = 80;

    /// <summary>
    /// The captives whose guide stopped to wait for them.
    /// </summary>
    readonly HashSet<ulong> _waiting = [];

    /// <summary>
    /// The way on to <paramref name="to"/>: the escort's guide (<see cref="Guide"/>) walks there and the player follows it, as the game walks its
    /// own slaves, the rest of the escort following the player (<see cref="Keep"/>); the guide stops while it is more than <see cref="GuideLead"/>
    /// ahead. The player's follow order is given again every quarter hour, at once when it stands idle. A player walked to the town itself, its
    /// owner behind it, walked away from its owner by the game's test (a move order's point far from the owner, the slave not heading for it), and
    /// every Reaver who saw it took it for a runaway.
    /// </summary>
    void Lead(CaptiveWorld cw, Held held, List<Found> escort, Outing outing, Vector3 to)
    {
        var guide = Guide(cw, escort, held.Who.At);
        Keep(cw, [.. escort.Where(m => m.Id != guide?.Id)], held.Who);
        if (guide is not { } g || CaptiveWorld.Down(held.Who.Cold)) return;

        bool due = cw.Now >= outing.Next;
        if (due || held.Who.Cold.Running is null)
        {
            outing.Next = cw.Now + OrderHours;
            if (!Minder.Following(held.Who.Cold.Running, g.Id) || due) cw.Follow(held.Who.Id, g.Id);
        }

        if (!Goes(Vector3.Distance(g.At, held.Who.At)))
        {
            if (_waiting.Add(held.Id)) cw.Halt(g);
            return;
        }

        if (_waiting.Remove(held.Id) || due || !cw.OurOrder(g.Id, g.Cold)) cw.Walk(g.Id, to);
    }

    /// <summary>
    /// Whether the escort's guide walks on with the player <paramref name="apart"/> from it: not while it is more than <see cref="GuideLead"/>
    /// ahead.
    /// </summary>
    public static bool Goes(float apart) => apart <= GuideLead;

    /// <summary>
    /// The escort member who leads the way: its squad's leader while it is on its feet and not fighting, else the one nearest the player that is;
    /// null for none.
    /// </summary>
    static Found? Guide(CaptiveWorld cw, List<Found> escort, Vector3 player)
    {
        var able = escort.Where(m => !CaptiveWorld.Down(m.Cold) && !m.Cold.InCombat).ToList();
        if (able.Count == 0) return null;

        var leader = cw.LeaderOf(able[0].Cold.SquadId);
        return able.Where(m => m.Id == leader).Cast<Found?>().FirstOrDefault() ?? CaptiveWorld.Nearest(able, player);
    }

    /// <summary>
    /// Keeps the escort with the player on the road: each member on its feet and not fighting follows the player (the game's staying close), given
    /// again whenever its squad's own AI took it off (patrols, going home to bed, tending or carrying its wounded). Walks to where the player was a
    /// quarter hour before left it hundreds of metres behind, and the game then tagged the player escaping.
    /// </summary>
    static void Keep(CaptiveWorld cw, List<Found> escort, Found player)
    {
        foreach (var member in escort)
        {
            bool following = Minder.Following(member.Cold.Running, player.Id) && cw.OurOrder(member.Id, member.Cold);
            if (Follows(CaptiveWorld.Down(member.Cold), member.Cold.InCombat, following)) cw.Follow(member.Id, player.Id);
        }
    }

    /// <summary>
    /// The player down on the road (knocked out or crawling): the nearest escort member on its feet gives it first aid, and the rest stay by it
    /// until it is up. Left lying in the wilds with nobody by it, a player knocked out by animals bled to death.
    /// </summary>
    static void Tend(CaptiveWorld cw, Held held, List<Found> escort, Outing outing)
    {
        var standing = escort.Where(m => !CaptiveWorld.Down(m.Cold)).ToList();
        var medic = CaptiveWorld.Nearest(standing, held.Who.At);
        Keep(cw, [.. standing.Where(m => m.Id != medic?.Id)], held.Who);
        if (medic is not { } m || Treating(m.Cold.Running, held.Who.Id) || cw.Now < outing.Next) return;

        outing.Next = cw.Now + OrderHours;
        var row = held.Who.Cold.Race is { IsRobot: true } ? TaskType.FirstAidRobot : TaskType.FirstAidOrder;
        if (!cw.World.GiveOrder(m.Id, row, held.Who.Id).CanRun) cw.Follow(m.Id, held.Who.Id);
    }

    /// <summary>
    /// When the escort next tries to bandage each bleeding captive.
    /// </summary>
    readonly Dictionary<ulong, double> _bandageNext = [];

    /// <summary>
    /// The player bleeding on its feet: the nearest escort member on its feet and not fighting gives it first aid while the player stands; true
    /// while it does. Tended only once down, a slave walked on bleeding bled to death on its feet. Tried again every quarter hour when the
    /// order cannot start, the march going on meanwhile.
    /// </summary>
    bool Bandage(CaptiveWorld cw, Held held, List<Found> escort)
    {
        var able = escort.Where(m => !CaptiveWorld.Down(m.Cold) && !m.Cold.InCombat);
        if (CaptiveWorld.Nearest(able, held.Who.At) is not { } medic) return false;

        if (!Treating(medic.Cold.Running, held.Who.Id))
        {
            if (cw.Now < _bandageNext.GetValueOrDefault(held.Id, double.NegativeInfinity)) return false;

            _bandageNext[held.Id] = cw.Now + OrderHours;
            var row = held.Who.Cold.Race is { IsRobot: true } ? TaskType.FirstAidRobot : TaskType.FirstAidOrder;
            if (!cw.World.GiveOrder(medic.Id, row, held.Who.Id).CanRun) return false;
        }

        cw.Halt(held.Who);
        return true;
    }

    /// <summary>
    /// Whether a player losing <paramref name="rate"/> blood a second is bleeding.
    /// </summary>
    public static bool Bleeds(float rate) => rate > 0;

    /// <summary>
    /// Whether an escort member is giving the player first aid now.
    /// </summary>
    public static bool Treating(RunningTask? running, CharacterId patient) =>
        running is { Row: TaskType.FirstAidOrder or TaskType.FirstAidRobot } r && r.Target == patient;

    /// <summary>
    /// The escort member the player answers to on the road (the game's owner character, <see cref="Slavery.SlaveOwners"/>): the nearest on its
    /// feet, so the game's walk-away test (a slave 354 m or more from its owner outside a town is escaping) measures to whoever is beside it, not
    /// to the escort's leader wherever it wandered. Null before the escort set out, in a cell or with none standing.
    /// </summary>
    public CharacterId? OwnerFor(CaptiveWorld cw, Held held)
    {
        if (!Owns(held.Captive.Stage == Stage.Travelling, Here(held.Id), held.Who.Cold.IsImprisoned)) return null;

        var standing = Guards.Members(cw, Guards.EscortTag(held.Id)).Where(m => !CaptiveWorld.Down(m.Cold));
        return CaptiveWorld.Nearest(standing, held.Who.At)?.Id;
    }

    /// <summary>
    /// Whether an escort member is the player's owner character: on the road, once the escort set out, out of a cell.
    /// </summary>
    public static bool Owns(bool travelling, bool setOut, bool caged) => travelling && setOut && !caged;

    /// <summary>
    /// Whether an escort member is told to follow the player now: on its feet, not fighting, and not following it on our order already.
    /// </summary>
    public static bool Follows(bool down, bool fighting, bool following) => !down && !fighting && !following;

    /// <summary>
    /// At a town on the road: the end of it, a cell for the night in the evening, else on to the next.
    /// </summary>
    void Reached(CaptiveWorld cw, Held held, List<Found> escort, Outing outing, Vector3 town)
    {
        var captive = held.Captive;
        captive.Town = captive.NextStop;
        if (captive.NextStop == captive.Destination)
        {
            Sell(cw, held, escort, outing, captive.Destination, town);
            return;
        }

        captive.NextStop = Next(cw, held.Who.At, captive.Destination);
        if (cw.HourOfDay >= EveningHour) Night(cw, held, escort, outing, town);
    }

    /// <summary>
    /// The night stop: a cell in the town's prison or pen, the gear locked by it; with no free cell the escort camps round the player.
    /// </summary>
    void Night(CaptiveWorld cw, Held held, List<Found> escort, Outing outing, Vector3 town)
    {
        crew.Say(cw, held, CaptivityLines.EscortNight);
        outing.Begin(cw.Now);
        if (cw.FreeCage(town, TownCageReach, held.Who.Id) is not { } cage || !cw.Cage(held.Who.Id, cage))
        {
            outing.Site = CampSite;
            cw.Walk(held.Who.Id, held.Who.At);
            return;
        }

        held.Captive.Place = cage.Position;
        held.Captive.Cage = cage.Id;
        if (CaptiveWorld.Nearest(escort, held.Who.At) is { } carrier) Gear.Unpack(cw, held.Id, held.Captive, held.Owner, carrier);
    }

    #endregion

    #region The end of the road

    /// <summary>
    /// How far round the end of the road the escort looks for a slaver to sell the player to: 300 m from the town's centre.
    /// </summary>
    public const float SlaverReach = TownCageReach;

    /// <summary>
    /// At the last stop the escort sells the player as the overseer's market trip sells slaves (<see cref="Slavery.SlaveSale.SellCaptive"/>): it
    /// walks the player to the town's nearest slaver, who buys it once it stands within <see cref="Slavery.SlaveSale.Reach"/>. The Holy Nation keeps
    /// its own, and a town with no slaver there takes the player as its own faction's.
    /// </summary>
    void Sell(CaptiveWorld cw, Held held, List<Found> escort, Outing outing, int site, Vector3 town)
    {
        if (NewOwner(cw, held.Owner, site) == held.Owner || SlaverAt(cw, held, town) is not { } slaver)
        {
            Arrive(cw, held, site);
            return;
        }

        if (Vector3.Distance(slaver.At, held.Who.At) <= SaleDistance)
        {
            Arrive(cw, held, site, slaver.Id);
            return;
        }

        Lead(cw, held, escort, outing, slaver.At);
    }

    /// <summary>
    /// How near the slaver the player is walked before the sale: well inside the sale's reach, so a slaver who steps about still buys.
    /// </summary>
    public const float SaleDistance = Slavery.SlaveSale.Reach / 2;

    /// <summary>
    /// The slaver nearest the player within <see cref="SlaverReach"/> of the town's centre: a free character no human plays, not the seller's,
    /// whose dialogue buys slaves (<see cref="Slavery.SlaveSale.Buys"/>); null for none.
    /// </summary>
    static Found? SlaverAt(CaptiveWorld cw, Held held, Vector3 town)
    {
        var slavers = cw.All()
            .Where(f => f.Cold is { IsPlayer: false, SlaveState: 0, IsImprisoned: false } c && c.Faction >= 0 && c.Faction != held.Owner)
            .Where(f => Vector3.Distance(f.At, town) <= SlaverReach && !Played.Faction(cw.World, f.Cold.Faction))
            .Where(f => Slavery.SlaveSale.Buys(cw.World, cw.Population, f.Cold, f.Slot));
        return CaptiveWorld.Nearest(slavers, held.Who.At);
    }

    /// <summary>
    /// The end of the road at <paramref name="site"/>: sold to <paramref name="slaver"/> when the escort found one (its faction the new owner), else
    /// to the town's slavers unless the Holy Nation keeps the player; caged there, the gear locked by the cell, the place's guards come, and the new
    /// owner's welcome.
    /// </summary>
    public void Arrive(CaptiveWorld cw, Held held, int site, CharacterId? slaver = null)
    {
        var captive = held.Captive;
        int owner = slaver is { } buyer && Bought(cw, held, buyer) is >= 0 and var faction ? faction : NewOwner(cw, held.Owner, site);
        LetGo(cw, held, owner);
        Settle(cw, held, site);
        if (owner != held.Owner) CaptivityBook.Sold(captive, cw.FactionId(owner));
        else CaptivityBook.Moved(captive);

        var settled = held with { Owner = owner };
        var escort = Guards.Members(cw, Guards.EscortTag(held.Id));
        if (CaptiveWorld.Nearest(escort, held.Who.At) is { } carrier) Gear.Unpack(cw, held.Id, captive, owner, carrier);

        int master = Guards.Reinforce(cw, captive, owner)?.SquadId ?? -1;
        FixtureRegistry.Enslave(cw.World, held.Who.Cold, owner, master);
        Welcome(cw, settled);
        CaptivityBook.Enter(captive, Stage.Working, cw.Now);
        crew.EndOuting(held.Id);
    }

    /// <summary>
    /// The escort lets go of the player it handed over: one of another faction than <paramref name="owner"/> carrying it puts it down, and every
    /// member on an order of ours stops where it stands. Sold while an escort member carried it, the player was carried off as the escort left, and
    /// the game took it for a runaway from its new owner.
    /// </summary>
    static void LetGo(CaptiveWorld cw, Held held, int owner)
    {
        if (cw.Resolve(held.Who.Cold.CarriedBy) is { } carrier && PutsDown(carrier.Cold.Faction, owner))
            Overseeing.SlaveCarry.PutDown(cw.World, carrier.Slot, held.Who.Slot);

        foreach (var member in Guards.Members(cw, Guards.EscortTag(held.Id))) cw.Halt(member);
    }

    /// <summary>
    /// Whether the player's carrier of <paramref name="carrier"/>'s faction puts it down as it changes hands to <paramref name="owner"/>.
    /// </summary>
    public static bool PutsDown(int carrier, int owner) => carrier != owner;

    /// <summary>
    /// A runaway on the road taken by another faction's slavers at the end of the road (the game's own catchers at Eyesocket): that is its sale.
    /// It works for its new owner there as if the escort had sold it, instead of going back to the start of the road. False, changing nothing,
    /// anywhere else or by its own owner.
    /// </summary>
    public bool Taken(CaptiveWorld cw, Held held)
    {
        var captive = held.Captive;
        int owner = held.Who.Cold.SlaveOwner;
        float apart = cw.TownAt(captive.Destination) is { } end ? Vector3.Distance(held.Who.At, end) : float.PositiveInfinity;
        if (owner < 0 || owner == held.Owner || !EndOfRoad(captive.Stage == Stage.Travelling, apart)) return false;

        captive.Escaped = false;
        captive.Lost = false;
        Settle(cw, held, captive.Destination);
        CaptivityBook.Sold(captive, cw.FactionId(owner));
        int master = Guards.Reinforce(cw, captive, owner)?.SquadId ?? -1;
        if (master >= 0) FixtureRegistry.Enslave(cw.World, held.Who.Cold, owner, master);
        Welcome(cw, held with { Owner = owner });
        CaptivityBook.Enter(captive, Stage.Working, cw.Now);
        crew.EndOuting(held.Id);
        return true;
    }

    /// <summary>
    /// Whether a runaway taken by new slavers <paramref name="apart"/> from its last stop's centre is at the end of the road: on the road and
    /// within <see cref="TownCageReach"/> of it.
    /// </summary>
    public static bool EndOfRoad(bool travelling, float apart) => travelling && apart <= TownCageReach;

    /// <summary>
    /// The slaver buys the player: answers its faction, -1 when it could not buy.
    /// </summary>
    static int Bought(CaptiveWorld cw, Held held, CharacterId slaver)
    {
        if (Slavery.SlaveSale.SellCaptive(cw.World, held.Who.Slot, slaver, held.Owner) == 0) return -1;

        return cw.Resolve(slaver) is { } found ? found.Cold.Faction : -1;
    }

    /// <summary>
    /// Who owns the player at the end of the road: the Holy Nation keeps its own; anyone else's goes to the town's slavers, or stays theirs
    /// where the town's faction trades no slaves.
    /// </summary>
    static int NewOwner(CaptiveWorld cw, int owner, int site)
    {
        if (cw.IsHolyNation(owner)) return owner;

        int town = cw.TownFaction(site);
        return town >= 0 && cw.TradesSlaves(town) ? town : owner;
    }

    /// <summary>
    /// The player's cell at the end of the road: a free cage by the town, else the town's centre.
    /// </summary>
    static void Settle(CaptiveWorld cw, Held held, int site)
    {
        var captive = held.Captive;
        var town = cw.TownAt(site) ?? held.Who.At;
        captive.Town = site;
        captive.Place = town;
        captive.Cage = "";
        if (held.Who.Cold.IsImprisoned && cw.CageOf(held.Who.Cold) is { } current)
        {
            captive.Place = current.Position;
            captive.Cage = current.Id;
            return;
        }

        if (cw.FreeCage(town, TownCageReach, held.Who.Id) is not { } cage) return;

        captive.Place = cage.Position;
        captive.Cage = cage.Id;
    }

    /// <summary>
    /// The new owner gathers its new slaves and addresses them: said by its nearest person there.
    /// </summary>
    void Welcome(CaptiveWorld cw, Held held)
    {
        var speaker = CaptiveWorld.Nearest(cw.Guards(held.Owner, held.Captive.Place, CaptivityRules.WorkReach), held.Who.At);
        if (speaker is not { } who) return;

        crew.SpeechOf(held.Id).Say(cw.Now, [who.Id], CaptivityLines.Bought);
    }

    #endregion
}
