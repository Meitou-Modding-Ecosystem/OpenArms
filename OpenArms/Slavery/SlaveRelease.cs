using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;

namespace OpenArms.Slavery;

/// <summary>
/// What becomes of a captive that has just left its cage or pole (docs/open-arms.md "Enslaving and gear").
/// </summary>
public enum ReleaseOutcome : byte
{
    /// <summary>
    /// Nothing changes: not the player's slave, a player character, or running away.
    /// </summary>
    None,

    /// <summary>
    /// Let out to work: its leg irons are still locked on.
    /// </summary>
    LetOut,

    /// <summary>
    /// Goes free: let out without locked irons.
    /// </summary>
    Freed,
}

/// <summary>
/// Lets the player's slaves out of their cages and frees the ones let out without locked irons, each with a head start before anyone fights it
/// (docs/open-arms.md "Enslaving and gear"). It hears every character leaving a cage or pole, then decides in the next slow world.
/// </summary>
public sealed class SlaveRelease : ITickSystem, IHeldStateObserver, ICombatEngageFilter
{
    #region Releasing

    /// <summary>
    /// The game's slave states: 1 slave, 2 escaping.
    /// </summary>
    const byte SlaveStateValue = 1, EscapingState = 2;

    /// <summary>
    /// Characters that left a cage or pole since the last slow world.
    /// </summary>
    readonly List<CharacterId> _left = [];

    /// <summary>
    /// What happens to a captive that just left its cage: <paramref name="slaveState"/> is its slave state, <paramref name="ownedByPlayer"/> whether
    /// the player's faction owns it, <paramref name="lockedIrons"/> whether it wears locked shackles.
    /// </summary>
    public static ReleaseOutcome Decide(bool isPlayer, byte slaveState, bool ownedByPlayer, bool lockedIrons)
    {
        if (isPlayer || slaveState == EscapingState || slaveState != SlaveStateValue || !ownedByPlayer) return ReleaseOutcome.None;

        return lockedIrons ? ReleaseOutcome.LetOut : ReleaseOutcome.Freed;
    }

    /// <summary>
    /// Notes a character leaving a cage or pole; the world can't change here.
    /// </summary>
    public void HeldStateChanged(World world, in HeldStateChange change)
    {
        if (change.Before == HeldState.Imprisoned && change.After != HeldState.Imprisoned) _left.Add(change.Character);
    }

    /// <summary>
    /// Gives the slaves let out in locked irons a master, frees the ones let out without, frees recruits, and forgets head starts that ran out.
    /// </summary>
    public void SlowWorld(World world)
    {
        HeadStarts.Expire(world.GameHours);
        foreach (var character in _left) Release(world, character);
        _left.Clear();
        FreeRecruits(world);
    }

    /// <summary>
    /// Whether a character is a recruit to free: one of the player's characters still in slave state (slave or escaping) with the player's own
    /// faction as its owner. The game's recruit keeps the slave state, so a slave the player recruited stayed a slave of its own side: its
    /// shackles were locked again, it was put back in its cage and it got the Obedient Slave job back, as a player character enslaved elsewhere.
    /// </summary>
    public static bool FreedOnJoining(bool isPlayer, byte slaveState, bool ownedByPlayer) => isPlayer && slaveState != 0 && ownedByPlayer;

    /// <summary>
    /// Frees every recruit still a slave of the player's (<see cref="FreedOnJoining"/>) as the game's "remove slave status" does: its slave state
    /// and Obedient Slave job go and its shackles' lock breaks, so they come off. A recruit made before this fix is freed on its first look.
    /// </summary>
    static void FreeRecruits(World world)
    {
        int player = world.Player.Faction;
        if (player < 0) return;

        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { } c) continue;
            if (FreedOnJoining(c.IsPlayer, c.SlaveState, c.SlaveOwner == player)) FixtureRegistry.FreeSlave(world, slot, c);
        }
    }

    /// <summary>
    /// One character that left a cage.
    /// </summary>
    void Release(World world, CharacterId character)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(character, out int slot) || table.Cold(slot) is not { } c) return;

        bool owned = world.Player.Faction >= 0 && c.SlaveOwner == world.Player.Faction;
        var outcome = Decide(c.IsPlayer, c.SlaveState, owned, LockSystem.WornShackles(c) is not null);
        if (outcome == ReleaseOutcome.LetOut) SlaveMasters.Hold(world, c, SlaveMasters.NearestPlayerSquad(world, table.Next[slot].Position));
        if (outcome != ReleaseOutcome.Freed) return;

        FixtureRegistry.FreeSlave(world, slot, c);
        HeadStarts.Give(character, world.GameHours);
    }

    #endregion

    #region Head start

    /// <summary>
    /// Freed slaves and when their head start ends.
    /// </summary>
    public HeadStarts HeadStarts { get; } = new();

    /// <summary>
    /// No fight starts with a freed slave, on either side, during its head start.
    /// </summary>
    public bool Allows(World world, in EngageAsk ask) =>
        !HeadStarts.Running(ask.Attacker, world.GameHours) && !HeadStarts.Running(ask.Target, world.GameHours);

    #endregion
}

/// <summary>
/// Freed slaves' head starts: ten game seconds in which nobody fights them and they fight nobody. Read from any thread; changed only in the slow
/// world.
/// </summary>
public sealed class HeadStarts
{
    /// <summary>
    /// The head start in game hours: ten game seconds.
    /// </summary>
    public const double Hours = 10 / World.SecondsPerGameHour;

    /// <summary>
    /// Each freed slave and the game hour its head start ends.
    /// </summary>
    readonly Dictionary<CharacterId, double> _until = [];

    /// <summary>
    /// How many head starts are running.
    /// </summary>
    public int Count => _until.Count;

    /// <summary>
    /// Starts a head start at <paramref name="now"/>.
    /// </summary>
    public void Give(CharacterId character, double now) => _until[character] = now + Hours;

    /// <summary>
    /// Whether the character's head start is running at <paramref name="now"/>.
    /// </summary>
    public bool Running(CharacterId character, double now) => _until.TryGetValue(character, out double until) && now < until;

    /// <summary>
    /// Forgets the head starts that ended by <paramref name="now"/>.
    /// </summary>
    public void Expire(double now)
    {
        foreach (var character in _until.Where(u => now >= u.Value).Select(u => u.Key).ToList()) _until.Remove(character);
    }
}
