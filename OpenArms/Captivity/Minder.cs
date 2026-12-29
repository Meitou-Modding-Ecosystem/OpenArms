using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Population;

namespace OpenArms.Captivity;

/// <summary>
/// A captive's minder (docs/open-arms.md "The minder"): one of the owner's guards who follows the slave whenever it is out of a cell and is its
/// owner character (its master squad on a game without one), so the game measures a walk away from it and not from a squad leader across the camp. Now and then it steps away for a moment,
/// the slave's chance to slip off; a slave it finds far off and not obeying is escaping, and its guards go for it.
/// </summary>
public sealed class Minder
{
    #region State

    /// <summary>
    /// How far from the slave the minder lets it get before walking back to it: 6 m.
    /// </summary>
    public const float Follow = 60;

    /// <summary>
    /// How close the minder comes: 3 m.
    /// </summary>
    public const float Beside = 30;

    /// <summary>
    /// How far from its minder, outside a break, a slave that is not obeying is escaping: 40 m.
    /// </summary>
    public const float Reach = 400;

    /// <summary>
    /// How far the minder walks off on a break: 25 m.
    /// </summary>
    public const float BreakAway = 250;

    /// <summary>
    /// How long a break lasts in game hours: about 45 seconds.
    /// </summary>
    public const double BreakHours = 0.4;

    /// <summary>
    /// The game hours between breaks: from 1.5 to 3 (about 3 to 5 minutes).
    /// </summary>
    public const double MinGap = 1.5, MaxGap = 3;

    /// <summary>
    /// How far from the slave the minder is spawned: 20 to 40 m.
    /// </summary>
    public const float SpawnNear = 200, SpawnFar = 400;

    /// <summary>
    /// How long a minder squad may stay unloaded or without anyone standing before another is sent in its place, in game hours: about 20 seconds.
    /// </summary>
    public const double MissingHours = 0.2;

    /// <summary>
    /// Each captive's minder: its next break, the end of the break it is on, and whether it has reached the slave since it came or last walked off.
    /// </summary>
    readonly Dictionary<ulong, Watch> _watches = [];

    /// <summary>
    /// One minder's state.
    /// </summary>
    sealed class Watch
    {
        /// <summary>
        /// The game hour of the next break; NaN until set.
        /// </summary>
        public double NextBreak { get; set; } = double.NaN;

        /// <summary>
        /// The game hour the break ends; NaN off a break.
        /// </summary>
        public double BreakEnds { get; set; } = double.NaN;

        /// <summary>
        /// Whether the minder has reached the slave since it came or came back from a break.
        /// </summary>
        public bool Arrived { get; set; }

        /// <summary>
        /// Whether the minder standing now has been put in its plate.
        /// </summary>
        public bool Dressed { get; set; }

        /// <summary>
        /// The game hour since which the minder squad is there but no minder of it stands (unloaded, down or gone); NaN while one stands.
        /// </summary>
        public double Missing { get; set; } = double.NaN;

        /// <summary>
        /// Whether the minder was beaten (knocked out or killed) since the slave last was in a cell.
        /// </summary>
        public bool Beaten { get; set; }
    }

    /// <summary>
    /// The tag of a captive's minder.
    /// </summary>
    public static string Tag(ulong captive) => "minder " + captive;

    #endregion

    #region Steps

    /// <summary>
    /// Whether a captive in <paramref name="stage"/> keeps a minder: everywhere but on the road, whose escort minds it.
    /// </summary>
    public static bool Needed(Stage stage) => stage != Stage.Travelling;

    /// <summary>
    /// The minder's squad, once loaded; -1 while it is still to come or the slave is in a cell (its place's guards keep it then).
    /// </summary>
    public static int SquadOf(CaptiveWorld cw, Held held) =>
        held.Who.Cold.IsImprisoned || !Needed(held.Captive.Stage) || !Serves(cw, held) ? -1 : Guards.SquadOf(cw, Tag(held.Id));

    /// <summary>
    /// A step of an obeying captive's minder: sent for when there is none (after a load too), and while the slave is out of a cell it keeps by it,
    /// takes its breaks and warns when the slave got away (<see cref="EscapeWarning"/>). A slave off on a search (<paramref name="searching"/>) is
    /// let go.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held, EscapeWarning warning, bool searching)
    {
        if (!Needed(held.Captive.Stage)) return;

        var watch = WatchOf(held.Id);
        if (Standing(cw, held) is not { } minder)
        {
            Send(cw, held, watch);
            return;
        }

        watch.Missing = double.NaN;
        watch.Beaten = false;
        if (!watch.Dressed) watch.Dressed = Dress(cw, minder);
        if (held.Who.Cold.IsImprisoned)
        {
            watch.Arrived = false;
            if (Follows(minder, held.Who.Id)) cw.Walk(minder.Id, minder.At + CaptivityCrew.Ring((int)(held.Id % 8), Beside));
            return;
        }

        if (OnBreak(cw, held, minder, watch)) return;

        float apart = Vector3.Distance(minder.At, held.Who.At);
        if (watch.Arrived && !warning.OnGrace(held.Id) && Escaping(apart, Obeying(cw, held.Who) || searching))
        {
            warning.Warn(cw, held, minder, apart);
            return;
        }

        Keep(cw, held, minder, watch, apart);
    }

    /// <summary>
    /// The character the slave answers to (<see cref="Slavery.SlaveOwners"/>): its minder while the slave is out of a cell and the minder stands,
    /// else null (its master squad's leader).
    /// </summary>
    public static CharacterId? OwnerFor(CaptiveWorld cw, Held held) => SquadOf(cw, held) >= 0 ? Standing(cw, held)?.Id : null;

    /// <summary>
    /// The captive's minder that stands, or null: none while its squad is unloaded, down or gone, or belongs to a faction that no longer owns the
    /// slave.
    /// </summary>
    public static Found? Standing(CaptiveWorld cw, Held held) =>
        Serves(cw, held) ? Guards.Members(cw, Tag(held.Id)).Where(m => !CaptiveWorld.Down(m.Cold)).Cast<Found?>().FirstOrDefault() : null;

    /// <summary>
    /// Whether the captive's minder squad belongs to its owner (false without one): a slave the game handed to another faction keeps no minder of
    /// the old one.
    /// </summary>
    static bool Serves(CaptiveWorld cw, Held held) => cw.World.Platoons.FindByTag(cw.ModId, Tag(held.Id)) is { } p && p.Faction == held.Owner;

    /// <summary>
    /// What happens when no minder of the owner's stands (<see cref="Decide"/>).
    /// </summary>
    public enum Call
    {
        /// <summary>
        /// Nothing yet.
        /// </summary>
        Wait,

        /// <summary>
        /// A minder is spawned.
        /// </summary>
        Spawn,

        /// <summary>
        /// The squad there is relieved (it walks off and despawns) and none is sent.
        /// </summary>
        Relieve,

        /// <summary>
        /// The squad there is relieved and another is sent.
        /// </summary>
        Replace,
    }

    /// <summary>
    /// No minder of the owner's stands. A slave in a cell gets none (its place's guards keep it): a squad of another owner's, one beaten (loaded
    /// with nobody standing) or one unloaded for <see cref="MissingHours"/> is only relieved. Out of a cell, a squad of another owner's is replaced
    /// at once, an unloaded one after <see cref="MissingHours"/>, and a beaten one not at all, nor one gone after it was beaten
    /// (<paramref name="beaten"/>): knocking out or killing the minder is the slave's chance, and the next minder comes once it is back in a cell
    /// and out again.
    /// </summary>
    public static Call Decide(bool caged, bool squad, bool owners, bool loaded, bool overdue, bool beaten)
    {
        if (caged) return squad && (!owners || loaded || overdue) ? Call.Relieve : Call.Wait;
        if (squad && !owners) return Call.Replace;
        if (beaten || loaded) return Call.Wait;
        if (!squad) return Call.Spawn;

        return overdue ? Call.Replace : Call.Wait;
    }

    /// <summary>
    /// No minder of the owner's stands: does what <see cref="Decide"/> calls for.
    /// </summary>
    static void Send(CaptiveWorld cw, Held held, Watch watch)
    {
        watch.Arrived = false;
        watch.Dressed = false;
        var platoon = cw.World.Platoons.FindByTag(cw.ModId, Tag(held.Id));
        bool loaded = platoon is { SquadId: >= 0 } && cw.World.Squads.Find(platoon.SquadId) is { Members.Count: > 0 };
        if (platoon is null || loaded) watch.Missing = double.NaN;
        else if (double.IsNaN(watch.Missing) || cw.Now < watch.Missing) watch.Missing = cw.Now;

        bool caged = held.Who.Cold.IsImprisoned;
        bool owners = platoon?.Faction == held.Owner;
        if (caged) watch.Beaten = false;
        else if (loaded && owners) watch.Beaten = true;

        bool overdue = !double.IsNaN(watch.Missing) && Relieved(watch.Missing, cw.Now);
        var call = Decide(caged, platoon is not null, owners, loaded, overdue, watch.Beaten);
        if (call is Call.Relieve or Call.Replace)
        {
            platoon!.ModTags[cw.ModId] = Tag(held.Id) + " relieved";
            watch.Missing = double.NaN;
        }

        if (call is Call.Spawn or Call.Replace) Spawn(cw, held);
    }

    /// <summary>
    /// Whether a minder squad missing since <paramref name="since"/> is relieved at <paramref name="now"/>.
    /// </summary>
    public static bool Relieved(double since, double now) => now - since >= MissingHours;

    /// <summary>
    /// A captive out of the book.
    /// </summary>
    public void Forget(ulong id) => _watches.Remove(id);

    /// <summary>
    /// The minder state of a captive.
    /// </summary>
    Watch WatchOf(ulong id)
    {
        if (!_watches.TryGetValue(id, out var watch)) _watches[id] = watch = new Watch();
        return watch;
    }

    /// <summary>
    /// Spawns a minder of the owner's: one guard of the squad nearest the slave, homed at the town it is in.
    /// </summary>
    static void Spawn(CaptiveWorld cw, Held held)
    {
        if (Guards.Population(cw.World) is not { } population || Guards.Template(cw, held.Who.At, held.Owner) is not { } template) return;

        int home = cw.NearestTown(held.Who.At);
        if (home < 0) return;

        var around = new Vector2(held.Who.At.X, held.Who.At.Z);
        int id = population.SpawnPlatoon(cw.World, held.Owner, template, home, around, SpawnNear, SpawnFar, 0, 1);
        if (cw.World.Platoons.Find(id) is not { } platoon) return;

        platoon.ModTags[cw.ModId] = Tag(held.Id);
        PopulationSystem.HoldPlatoon(cw.World, id, cw.ModId, true);
    }

    /// <summary>
    /// The minder follows the slave (the game's Staying close, which keeps up with it as it moves); where the game won't give the follow it walks
    /// back to the slave once more than <see cref="Follow"/> away. Within <see cref="Follow"/> it has arrived.
    /// </summary>
    static void Keep(CaptiveWorld cw, Held held, Found minder, Watch watch, float apart)
    {
        if (apart <= Follow) watch.Arrived = true;
        if (Follows(minder, held.Who.Id) || cw.Follow(minder.Id, held.Who.Id) || apart <= Follow) return;

        if (!CaptivityCrew.Walking(minder) || apart > Reach / 2) cw.Walk(minder.Id, held.Who.At + CaptivityCrew.Ring((int)(held.Id % 8), Beside));
    }

    /// <summary>
    /// Whether the minder is following the slave.
    /// </summary>
    static bool Follows(Found minder, CharacterId slave) => Following(minder.Cold.Running, slave);

    /// <summary>
    /// Whether a running task is a follow (row 31 Staying close) of <paramref name="slave"/>.
    /// </summary>
    public static bool Following(RunningTask? running, CharacterId slave) => running is { Row: TaskType.StayCloseToTarget } r && r.Target == slave;

    /// <summary>
    /// The break: when one is due the minder says so and walks off; true while it is away. Back, it walks over to find the slave.
    /// </summary>
    bool OnBreak(CaptiveWorld cw, Held held, Found minder, Watch watch)
    {
        if (double.IsNaN(watch.NextBreak) || watch.NextBreak - cw.Now > MaxGap) watch.NextBreak = cw.Now + Gap(cw.Draw(held.Id));
        if (!double.IsNaN(watch.BreakEnds))
        {
            if (cw.Now < watch.BreakEnds) return true;

            watch.BreakEnds = double.NaN;
            watch.NextBreak = cw.Now + Gap(cw.Draw(held.Id));
            return false;
        }

        if (cw.Now < watch.NextBreak || !watch.Arrived) return false;

        watch.BreakEnds = cw.Now + BreakHours;
        cw.Bark(minder.Id, CaptiveWorld.Pick(CaptivityLines.MinderBreak, (ulong)cw.World.Tick));
        cw.Walk(minder.Id, minder.At + CaptivityCrew.Ring((int)(cw.World.Tick % 8), BreakAway));
        return true;
    }

    /// <summary>
    /// The game hours to the next break for a draw in [0, 1).
    /// </summary>
    public static double Gap(double draw) => MinGap + draw * (MaxGap - MinGap);

    /// <summary>
    /// Whether a slave is obeying: in slave state 1, not sneaking, holding its Obedient Slave job and not walking a player's order (a walk its guards
    /// ordered, to roll call, to work or to town, is obeying: counted as the player's, every slave sent off was warned and chased).
    /// </summary>
    public static bool Obeying(CaptiveWorld cw, Found slave) => Obeys(ObedientSlave.Obeys(slave.Cold), ObedientSlave.HasJob(slave.Cold),
        CaptivityOrders.PlayersOrder(slave.Cold.Running is { Source: TaskSource.Order }, cw.OurOrder(slave.Id, slave.Cold)));

    /// <summary>
    /// Whether a slave is obeying, from its state and job and whether it walks a player's order.
    /// </summary>
    public static bool Obeys(bool obeysState, bool hasJob, bool ordered) => obeysState && hasJob && !ordered;

    /// <summary>
    /// Whether a slave <paramref name="apart"/> from its minder off a break is escaping: farther than <see cref="Reach"/> and not obeying. An obeying
    /// slave walked off by its job is only caught up with.
    /// </summary>
    public static bool Escaping(float apart, bool obeying) => apart > Reach && !obeying;

    #endregion

    #region Plate

    /// <summary>
    /// The name the minder's armour starts with: the vanilla mercenary plate set.
    /// </summary>
    public const string PlateName = "Mercenary Plate";

    /// <summary>
    /// The grade quality of the minder's plate: high quality (grade 4).
    /// </summary>
    public const float PlateQuality = 80;

    /// <summary>
    /// Puts the minder in mercenary plate, each piece in place of what it wore there; true once done (also with no such records).
    /// </summary>
    static bool Dress(CaptiveWorld cw, Found minder)
    {
        if (minder.Cold.Inventory is not { } inventory) return false;

        var records = cw.Population.Items.Db.OfType(FcsRecordType.Armour).Select(r => (r.StringId, r.Name));
        bool changed = false;
        foreach (string record in Plate(records)) changed |= Wear(cw, minder.Cold, inventory, record);

        if (changed) CharacterRefresh.Refresh(cw.Population, minder.Cold, CharacterRefreshKind.Equipment);
        return true;
    }

    /// <summary>
    /// The plate's records: one of each name that starts with <see cref="PlateName"/>, by id.
    /// </summary>
    public static List<string> Plate(IEnumerable<(string Id, string Name)> armour) =>
    [
        .. armour
            .Where(a => a.Name.StartsWith(PlateName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .DistinctBy(a => a.Name)
            .Select(a => a.Id),
    ];

    /// <summary>
    /// Puts one piece on in place of what is worn in its slot (back on when it does not fit); false when nothing changed.
    /// </summary>
    static bool Wear(CaptiveWorld cw, CharacterCold c, Inventory inventory, string record)
    {
        if (inventory.Items.Any(i => i.Record == record && InventoryCommands.IsEquipmentSection(i.Section))) return false;
        if (cw.Population.Items.Create(record, 1, PlateQuality) is not { EquipmentSection.Length: > 0 } piece) return false;

        var worn = inventory.Items.Where(i => i.Section == piece.EquipmentSection).ToList();
        foreach (var item in worn) inventory.Remove(item);
        if (InventoryCommands.TryEquip(inventory, piece, c)) return true;

        foreach (var item in worn) InventoryCommands.TryEquip(inventory, item, c);
        return false;
    }

    #endregion
}
