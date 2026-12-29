using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace OpenArms.Slavery;

/// <summary>
/// Names the character a slave answers to (docs/open-arms.md "Owner on the road"): the game takes a slave far from its owner outside a town for
/// escaped, and without an owner character it measures from the master squad's leader. A caravan slave's owner is its overseer, a lent one's its
/// borrower, so the trip does not tag it escaped. Uses the engine's slave owner character (<c>FixtureRegistry.SetSlaveOwner</c>,
/// <c>SlaveOwnerOf</c>) where the running game has it, found by reflection.
/// </summary>
public static class SlaveOwners
{
    /// <summary>
    /// The engine's setter, null on a game without it.
    /// </summary>
    static readonly MethodInfo? Setter = typeof(FixtureRegistry).GetMethod("SetSlaveOwner", BindingFlags.Public | BindingFlags.Static,
        [typeof(World), typeof(CharacterCold), typeof(CharacterId)]);

    /// <summary>
    /// The engine's getter, null on a game without it.
    /// </summary>
    static readonly MethodInfo? Getter = typeof(FixtureRegistry).GetMethod("SlaveOwnerOf", BindingFlags.Public | BindingFlags.Static,
        [typeof(World), typeof(CharacterCold)]);

    /// <summary>
    /// Whether the running game lets a mod name a slave's owner character.
    /// </summary>
    public static bool Available => Setter is not null && Getter is not null;

    /// <summary>
    /// The owner a slave should answer to: <paramref name="leader"/> while it follows one, else its master squad's leader (the game's own
    /// stand-in, <paramref name="masterLeader"/>).
    /// </summary>
    public static CharacterId Wanted(CharacterId? leader, CharacterId masterLeader) => leader ?? masterLeader;

    /// <summary>
    /// Makes <paramref name="leader"/> the slave's owner while it follows one, and gives the owner back to its master squad's leader once it does
    /// not; nothing when it already answers to the right one, or on a game without the owner character.
    /// </summary>
    public static void Keep(World world, CharacterId slave, CharacterId? leader)
    {
        if (!Available || !world.Characters.TryResolveNext(slave, out int slot) || world.Characters.Cold(slot) is not { SlaveState: 1 } c) return;

        var masterLeader = world.Squads.Find(c.SlaveMaster)?.Leader ?? CharacterId.None;
        if (OwnerOf(world, c) == Wanted(leader, masterLeader)) return;

        Setter!.Invoke(null, [world, c, leader ?? CharacterId.None]);
    }

    /// <summary>
    /// The character the slave answers to now, by the engine's getter.
    /// </summary>
    static CharacterId OwnerOf(World world, CharacterCold c) => (CharacterId)Getter!.Invoke(null, [world, c])!;

    /// <summary>
    /// The character the game measures a slave's escape from: its owner character where the running game has one, else its master squad's
    /// leader (none when it has no master squad).
    /// </summary>
    public static CharacterId Answerer(World world, CharacterCold c)
    {
        var leader = world.Squads.Find(c.SlaveMaster)?.Leader ?? CharacterId.None;
        if (!Available) return leader;

        var owner = OwnerOf(world, c);
        return owner.IsNone ? leader : owner;
    }
}
