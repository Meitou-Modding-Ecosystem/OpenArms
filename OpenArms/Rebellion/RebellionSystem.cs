using System.Numerics;
using System.Text;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;
using OpenArms.Slavery;

namespace OpenArms.Rebellion;

/// <summary>
/// One slave rebelling: how it rose, the rising it belongs to, and its tries at its locks.
/// </summary>
public sealed class Rebel
{
    /// <summary>
    /// How it rose; a rebel that gave up fighting flees by <see cref="Way.SneakOut"/>.
    /// </summary>
    public Way Way { get; set; }

    /// <summary>
    /// The rising it belongs to (its game hour, floored).
    /// </summary>
    public long Rising { get; set; }

    /// <summary>
    /// Tries at a lock so far.
    /// </summary>
    public int Tries { get; set; }

    /// <summary>
    /// The game hour of its next try at a lock, or of its next order.
    /// </summary>
    public double Next { get; set; }

    /// <summary>
    /// Whether it was found while it sneaked off (<see cref="Sneaking.Found"/>): it runs from then on.
    /// </summary>
    public bool Seen { get; set; }
}

/// <summary>
/// Slave rebellions (docs/open-arms.md "Rebellion"): each evening every slave of the player's above 25 volatility may plot one, which it whispers that
/// night and rises at a random hour the next day; slaves near the rebels, or that met one that day, may join; each rebel rises its own way through
/// the game's orders; knocking out one of the player's people makes it a success and the fighters flee. Saved with the game.
/// </summary>
/// <param name="ledger">The captive ledger of the world running now.</param>
/// <param name="spotted">Whether an overseer spotted a sneaking runaway (<see cref="Overseeing.OverseerLookout.Spotted"/>).</param>
public sealed class RebellionSystem(Func<CaptiveLedger> ledger, Func<CharacterId, bool>? spotted = null) : ITickSystem, IModSaveData, IKnockoutObserver
{
    #region State

    /// <summary>
    /// How near one of the player's people a fighter must be to go for them: 100 m; and how near another slave: 50 m.
    /// </summary>
    public const float AttackReach = 1000, SlaveReach = 500;

    /// <summary>
    /// How near a knocked out person of the player's a fighting rebel must be for the rebellion to succeed: 15 m.
    /// </summary>
    public const float SuccessReach = 150;

    /// <summary>
    /// How near its old faction's people must be to come for a rebel: 300 m.
    /// </summary>
    public const float RescueReach = 3000;

    /// <summary>
    /// How far a fleeing rebel walks from the player's people: 800 m; past 600 m it has got away.
    /// </summary>
    public const float FleeDistance = 8000, AwayDistance = 6000;

    /// <summary>
    /// Game hours between tries at a lock, and between a fighter's orders.
    /// </summary>
    public const double TryHours = 0.25, OrderHours = 0.05;

    /// <summary>
    /// The plots: each plotter's lasting id and the game hour it rises.
    /// </summary>
    readonly SortedDictionary<ulong, double> _plots = [];

    /// <summary>
    /// The rebels by lasting id.
    /// </summary>
    readonly SortedDictionary<ulong, Rebel> _rebels = [];

    /// <summary>
    /// The rebels this system set sneaking, by lasting id, so their sneak order is taken off once they are found, taken back or gone.
    /// </summary>
    readonly SortedSet<ulong> _sneakers = [];

    /// <summary>
    /// Player characters knocked out since the last slow world.
    /// </summary>
    readonly List<CharacterId> _downed = [];

    /// <summary>
    /// The game hour of the last step; NaN before the first.
    /// </summary>
    double _last = double.NaN;

    /// <summary>
    /// What each slave in unrest is doing, for the desk's window, replaced whole.
    /// </summary>
    volatile IReadOnlyDictionary<ulong, string> _unrest = new Dictionary<ulong, string>();

    /// <summary>
    /// The plots: each plotter's lasting id and the game hour it rises.
    /// </summary>
    public IReadOnlyDictionary<ulong, double> Plots => _plots;

    /// <summary>
    /// The rebels by lasting id.
    /// </summary>
    public IReadOnlyDictionary<ulong, Rebel> Rebels => _rebels;

    /// <summary>
    /// The rebels this system set sneaking, by lasting id.
    /// </summary>
    public IReadOnlySet<ulong> Sneakers => _sneakers;

    /// <summary>
    /// What a slave in unrest is doing ("Whispering with the others", "Rebelling"), or null.
    /// </summary>
    public string? Unrest(ulong slave) => _unrest.GetValueOrDefault(slave);

    /// <summary>
    /// Ends a slave's plot before it rises, as when an overseer overhears it, or its rising, as when an overseer catches it at its cage's locks
    /// (docs/open-arms.md "Overseer desk"); false when it had neither.
    /// </summary>
    public bool Quell(ulong slave) => _plots.Remove(slave) | _rebels.Remove(slave);

    #endregion

    #region Ticking

    /// <summary>
    /// The evening's plots, the risings due, and every rebel's step.
    /// </summary>
    public void SlowWorld(World world)
    {
        double now = world.GameHours;
        if (!double.IsNaN(_last) && Crossed(_last, now)) Plot(world, (long)Math.Floor((now - RebellionRules.PlotHour) / 24));
        _last = now;

        foreach (var (slave, at) in _plots.Where(p => p.Value <= now).ToList()) Rise(world, slave, (long)Math.Floor(at));
        Succeed(world);
        foreach (var (slave, rebel) in _rebels.ToList()) Step(world, slave, rebel);
        Unhide(world);

        _unrest = Publish();
    }

    /// <summary>
    /// Notes a player character knocked out, for the slow world.
    /// </summary>
    public void KnockoutChanged(World world, in KnockoutChange change)
    {
        if (!change.Unconscious || _rebels.Count == 0) return;
        if (world.Characters.TryResolveNext(change.Character, out int slot) && world.Characters.Cold(slot) is { IsPlayer: true })
            _downed.Add(change.Character);
    }

    /// <summary>
    /// Whether the evening's plot hour lies in (last, now].
    /// </summary>
    public static bool Crossed(double last, double now) =>
        Math.Floor((now - RebellionRules.PlotHour) / 24) > Math.Floor((last - RebellionRules.PlotHour) / 24);

    #endregion

    #region Plotting

    /// <summary>
    /// Each slave of the player's not already in unrest rolls its plot for the day; a plotter whispers at once.
    /// </summary>
    void Plot(World world, long day)
    {
        foreach (var (id, record) in ledger().Records)
        {
            if (record.Bond != Bond.OwnedByPlayer || _plots.ContainsKey(id) || _rebels.ContainsKey(id)) continue;
            if (!RebellionRules.Plots(id, day, record.Volatility) || Slave(world, id) is not { } who) continue;

            _plots[id] = RebellionRules.RiseAt(id, day);
            world.Bark(who.Id, ModText.Get(Pick(Lines.RebelWhisper, id)));
        }
    }

    /// <summary>
    /// A plot rises: the plotter rebels, and every other slave near the rebels or that met one today may join.
    /// </summary>
    void Rise(World world, ulong plotter, long rising)
    {
        _plots.Remove(plotter);
        if (Slave(world, plotter) is null) return;

        var risen = new List<ulong> { plotter };
        risen.AddRange(Joiners(world, plotter, rising));
        foreach (ulong id in risen) Start(world, id, rising);
    }

    /// <summary>
    /// The slaves of the player's that join a rising: within <see cref="RebellionRules.JoinReach"/> of the plotter, or met by it today, each
    /// rolling once.
    /// </summary>
    IEnumerable<ulong> Joiners(World world, ulong plotter, long rising)
    {
        var records = ledger().Records;
        var at = Slave(world, plotter)!.Value.At;
        var met = records.GetValueOrDefault(plotter)?.MetToday ?? [];
        foreach (var (id, record) in records)
        {
            if (id == plotter || record.Bond != Bond.OwnedByPlayer || _rebels.ContainsKey(id) || Slave(world, id) is not { } who) continue;

            bool asked = Vector3.Distance(who.At, at) <= RebellionRules.JoinReach || met.Contains(id) || record.MetToday.Contains(plotter);
            if (asked && RebellionRules.Joins(id, rising)) yield return id;
        }
    }

    /// <summary>
    /// A slave rises: the game takes it for an escaping slave, it calls out, and it starts its way.
    /// </summary>
    void Start(World world, ulong id, long rising)
    {
        if (Slave(world, id) is not { } who || world.Characters.Cold(who.Slot) is not { } c) return;

        _plots.Remove(id);
        FixtureRegistry.TagEscaped(world, c);
        var rebel = new Rebel { Way = RebellionRules.WayOf(id, rising, c.IsImprisoned), Rising = rising, Next = world.GameHours };
        _rebels[id] = rebel;
        world.Bark(who.Id, ModText.Get(Pick(Lines.RebelRise, id)));
        if (rebel.Way == Way.Rescue) CallRescue(world, who, c);
    }

    #endregion

    #region Rebels

    /// <summary>
    /// One rebel's step: dropped once it is gone, taken back (no longer escaping) or away from all the player's people; else its way goes on.
    /// </summary>
    void Step(World world, ulong id, Rebel rebel)
    {
        if (world.LastingIds.Find(new LastingId(id)) is not { IsNone: false } who || !world.Characters.TryResolveNext(who, out int slot)
            || !world.Characters.Next[slot].Alive || world.Characters.Cold(slot) is not { SlaveState: Escaping } c)
        {
            _rebels.Remove(id);
            return;
        }

        Watch(world, id, rebel, slot, c);
        if (c.Medical is { Unconscious: true } || world.GameHours < rebel.Next) return;

        var at = world.Characters.Next[slot].Position;
        if (!c.IsImprisoned && NearestPlayer(world, at, AwayDistance) is null)
        {
            _rebels.Remove(id);
            return;
        }

        rebel.Next = world.GameHours + OrderHours;
        Act(world, id, rebel, who, slot, c);
    }

    /// <summary>
    /// The rebel's way: a caged one or one in locked irons works its locks; the rest flee or fight.
    /// </summary>
    void Act(World world, ulong id, Rebel rebel, CharacterId who, int slot, CharacterCold c)
    {
        if (c.IsImprisoned || rebel.Way == Way.PickLocks && LockSystem.WornShackles(c) is not null)
        {
            TryLocks(world, id, rebel, who, c);
            return;
        }

        switch (rebel.Way)
        {
            case Way.Arm when !Armed(c): Order(world, who, TaskType.FindWeapon); break;
            case Way.Arm or Way.AttackPlayer:
                Fight(world, id, rebel, who, slot, c, NearestPlayer(world, world.Characters.Next[slot].Position, AttackReach)?.Id);
                break;
            case Way.AttackSlave: Fight(world, id, rebel, who, slot, c, NearestSlave(world, who, world.Characters.Next[slot].Position)); break;
            default: SneakOff(world, id, rebel, who, slot, c); break;
        }
    }

    /// <summary>
    /// One try at the rebel's locks: its shackles first, then its cage, which it leaves once open.
    /// </summary>
    void TryLocks(World world, ulong id, Rebel rebel, CharacterId who, CharacterCold c)
    {
        rebel.Next = world.GameHours + TryHours;
        double skill = c.Stats is { } stats ? stats[StatsEnumerated.Lockpicking] : 0;
        var cage = c.InWhat is { } fixture ? world.Fixtures.Find(fixture) : null;
        var lockState = LockSystem.WornShackles(c)?.Lock ?? (cage?.Lock is { Locked: true, Broken: false } held ? held : null);
        if (lockState is not null && !RebellionRules.Picks(id, rebel.Rising * 1000 + rebel.Tries++, skill, lockState.Level)) return;

        if (lockState is not null && cage?.Lock != lockState) lockState.Locked = false;
        else if (cage is not null) world.Fixtures.SetLocked(cage, false);

        if (c.IsImprisoned && cage?.Lock is not { Locked: true }) world.Fixtures.Release(world, who, c.Faction);
        if (!c.IsImprisoned && LockSystem.WornShackles(c) is null && rebel.Way == Way.PickLocks) rebel.Way = Way.SneakOut;
    }

    /// <summary>
    /// Attacks a target, or flees when there is none.
    /// </summary>
    void Fight(World world, ulong id, Rebel rebel, CharacterId who, int slot, CharacterCold c, CharacterId? target)
    {
        if (target is not { } t)
        {
            rebel.Way = Way.SneakOut;
            SneakOff(world, id, rebel, who, slot, c);
            return;
        }

        bool attacking = world.Characters.Cold(slot)?.Running is { Row: TaskType.UnprovokedFocusedMeleeAttack or TaskType.FocusedMeleeAttack };
        if (!attacking) world.GiveOrder(who, TaskType.UnprovokedFocusedMeleeAttack, t);
    }

    /// <summary>
    /// Flees, sneaking until it is found (<see cref="Watch"/>).
    /// </summary>
    void SneakOff(World world, ulong id, Rebel rebel, CharacterId who, int slot, CharacterCold c)
    {
        if (!rebel.Seen)
        {
            Sneaking.Hide(c, true);
            _sneakers.Add(id);
        }

        Flee(world, who, slot);
    }

    /// <summary>
    /// A sneaking rebel that was found stops sneaking and runs, and acts again at once.
    /// </summary>
    void Watch(World world, ulong id, Rebel rebel, int slot, CharacterCold c)
    {
        if (rebel.Seen || !_sneakers.Contains(id) || !Sneaking.Found(world, slot, spotted)) return;

        rebel.Seen = true;
        rebel.Next = world.GameHours;
        Sneaking.Hide(c, false);
        _sneakers.Remove(id);
    }

    /// <summary>
    /// Takes the sneak order off every character this system set sneaking that no longer sneaks off as a rebel: found, taken back, quelled or gone.
    /// </summary>
    void Unhide(World world)
    {
        foreach (ulong id in _sneakers.ToList())
        {
            if (_rebels.TryGetValue(id, out var rebel) && !rebel.Seen && RebellionRules.Fleeing(rebel.Way)) continue;

            _sneakers.Remove(id);
            var who = world.LastingIds.Find(new LastingId(id));
            if (!who.IsNone && world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { } c) Sneaking.Hide(c, false);
        }
    }

    /// <summary>
    /// Walks away from the nearest of the player's people.
    /// </summary>
    static void Flee(World world, CharacterId who, int slot)
    {
        if (world.Characters.Cold(slot)?.Running is { Row: TaskType.MoveCusOrdered }) return;

        var at = world.Characters.Next[slot].Position;
        var from = NearestPlayer(world, at, float.MaxValue)?.At ?? at - Vector3.UnitX;
        var away = new Vector3(at.X - from.X, 0, at.Z - from.Z);
        away = away.LengthSquared() < 1 ? Vector3.UnitX : Vector3.Normalize(away);
        world.GiveOrder(who, TaskType.MoveCusOrdered, point: at + away * FleeDistance);
    }

    /// <summary>
    /// Gives an order unless the rebel already runs it.
    /// </summary>
    static void Order(World world, CharacterId who, TaskType row)
    {
        if (world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot)?.Running?.Row == row) return;

        world.GiveOrder(who, row);
    }

    /// <summary>
    /// Whether a character holds a weapon.
    /// </summary>
    static bool Armed(CharacterCold c) => c.Inventory?.Items.Any(i => i.Section is "weapon" or "weapon1" or "weapon2" or "sword") == true;

    /// <summary>
    /// The rebel's old faction's nearest people come for it, attacking the player's nearest person.
    /// </summary>
    static void CallRescue(World world, (CharacterId Id, int Slot, Vector3 At) rebel, CharacterCold c)
    {
        if (NearestPlayer(world, rebel.At, AttackReach) is not { } guard) return;

        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: false, SlaveState: 0, IsImprisoned: false } friend) continue;
            if (friend.Faction != c.Faction || Played.Faction(world, friend.Faction)) continue;
            if (Vector3.Distance(table.Next[slot].Position, rebel.At) > RescueReach) continue;

            world.GiveOrder(table.IdOf(slot), TaskType.UnprovokedFocusedMeleeAttack, guard.Id);
        }
    }

    #endregion

    #region Success

    /// <summary>
    /// A person of the player's knocked out near a fighting rebel makes the rebellion a success: every rebel still fighting flees.
    /// </summary>
    void Succeed(World world)
    {
        if (_downed.Count == 0) return;

        bool won = _downed.Any(d => world.Characters.TryResolveNext(d, out int slot) && FighterNear(world, world.Characters.Next[slot].Position));
        _downed.Clear();
        if (!won) return;

        foreach (var (id, rebel) in _rebels.Where(r => !RebellionRules.Fleeing(r.Value.Way)))
        {
            rebel.Way = Way.SneakOut;
            rebel.Next = world.GameHours;
            if (Slave(world, id, any: true) is { } who) world.Bark(who.Id, ModText.Get(Pick(Lines.RebelFlee, id)));
        }
    }

    /// <summary>
    /// Whether a fighting rebel stands within <see cref="SuccessReach"/> of a point.
    /// </summary>
    bool FighterNear(World world, Vector3 at) => _rebels.Any(r => !RebellionRules.Fleeing(r.Value.Way)
        && Slave(world, r.Key, any: true) is { } who && Vector3.Distance(who.At, at) <= SuccessReach);

    #endregion

    #region Reading

    /// <summary>
    /// The game's escaping slave state.
    /// </summary>
    const byte Escaping = 2;

    /// <summary>
    /// A living slave of the player's by lasting id (with <paramref name="any"/>, also one escaping), awake or not.
    /// </summary>
    static (CharacterId Id, int Slot, Vector3 At)? Slave(World world, ulong id, bool any = false)
    {
        var who = world.LastingIds.Find(new LastingId(id));
        var table = world.Characters;
        if (who.IsNone || !table.TryResolveNext(who, out int slot) || !table.Next[slot].Alive) return null;
        if (table.Cold(slot) is not { IsPlayer: false } c || !Played.Faction(world, c.SlaveOwner)) return null;

        return c.SlaveState == 1 || any && c.SlaveState == Escaping ? (who, slot, table.Next[slot].Position) : null;
    }

    /// <summary>
    /// The player's living, awake character nearest a point within <paramref name="reach"/>.
    /// </summary>
    static (CharacterId Id, Vector3 At, float Distance)? NearestPlayer(World world, Vector3 at, float reach)
    {
        var table = world.Characters;
        (CharacterId, Vector3, float)? best = null;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true } c || c.Medical is { Unconscious: true }) continue;

            float distance = Vector3.Distance(table.Next[slot].Position, at);
            if (distance <= reach && (best is null || distance < best.Value.Item3)) best = (table.IdOf(slot), table.Next[slot].Position, distance);
        }

        return best;
    }

    /// <summary>
    /// The nearest other slave of the player's within <see cref="SlaveReach"/>.
    /// </summary>
    static CharacterId? NearestSlave(World world, CharacterId self, Vector3 at)
    {
        var table = world.Characters;
        CharacterId? best = null;
        float nearest = SlaveReach;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: false, SlaveState: 1 } c || !Played.Faction(world, c.SlaveOwner)) continue;

            float distance = Vector3.Distance(table.Next[slot].Position, at);
            if (distance > nearest || table.IdOf(slot) == self) continue;

            (best, nearest) = (table.IdOf(slot), distance);
        }

        return best;
    }

    /// <summary>
    /// What each slave in unrest is doing.
    /// </summary>
    Dictionary<ulong, string> Publish()
    {
        var unrest = new Dictionary<ulong, string>();
        foreach (ulong id in _plots.Keys) unrest[id] = Whispering;
        foreach (ulong id in _rebels.Keys) unrest[id] = Rebelling;
        return unrest;
    }

    /// <summary>
    /// The desk's statuses of a plotter and a rebel.
    /// </summary>
    public const string Whispering = "Whispering with the others", Rebelling = "Rebelling";

    /// <summary>
    /// One of a few lines, picked by the slave.
    /// </summary>
    static string Pick(string[] lines, ulong id) => lines[(int)(id % (ulong)lines.Length)];

    #endregion

    #region Saving

    /// <summary>
    /// The layout written.
    /// </summary>
    const int SaveVersion = 2;

    /// <summary>
    /// The first layout, without <see cref="Rebel.Seen"/> and the sneakers; still read.
    /// </summary>
    const int FirstVersion = 1;

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(_last);
        w.Write(_plots.Count);
        foreach (var (id, at) in _plots)
        {
            w.Write(id);
            w.Write(at);
        }

        w.Write(_rebels.Count);
        foreach (var (id, rebel) in _rebels)
        {
            w.Write(id);
            w.Write((byte)rebel.Way);
            w.Write(rebel.Rising);
            w.Write(rebel.Tries);
            w.Write(rebel.Seen);
        }

        w.Write(_sneakers.Count);
        foreach (ulong id in _sneakers) w.Write(id);
    }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote, or the first layout; another layout reads as no unrest.
    /// </summary>
    public void Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        _plots.Clear();
        _rebels.Clear();
        _sneakers.Clear();
        _last = double.NaN;
        int version = r.ReadInt32();
        if (version is not (SaveVersion or FirstVersion)) return;

        _last = r.ReadDouble();
        int plots = r.ReadInt32();
        for (int i = 0; i < plots; i++) _plots[r.ReadUInt64()] = r.ReadDouble();

        int rebels = r.ReadInt32();
        for (int i = 0; i < rebels; i++) _rebels[r.ReadUInt64()] = ReadRebel(r, version);
        if (version == FirstVersion) return;

        int sneakers = r.ReadInt32();
        for (int i = 0; i < sneakers; i++) _sneakers.Add(r.ReadUInt64());
    }

    /// <summary>
    /// One rebel as <see cref="Write"/> wrote it in <paramref name="version"/>.
    /// </summary>
    static Rebel ReadRebel(BinaryReader r, int version)
    {
        var rebel = new Rebel { Way = (Way)r.ReadByte(), Rising = r.ReadInt64(), Tries = r.ReadInt32() };
        if (version != FirstVersion) rebel.Seen = r.ReadBoolean();
        return rebel;
    }

    #endregion
}
