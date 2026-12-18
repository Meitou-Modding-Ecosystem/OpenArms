using Meitou.Simulation;

namespace OpenArms;

/// <summary>
/// Who plays (docs/open-arms.md "Multiplayer"): in a shared game every clan is a faction of its own (the engine's <c>PlayerRoster</c>), so "the
/// player's" cage, slave or desk is one of any faction a human plays, and money goes to that faction, never only to the host's.
/// </summary>
public static class Played
{
    /// <summary>
    /// Whether a human plays <paramref name="faction"/>: the host's faction or any clan's.
    /// </summary>
    public static bool Faction(World world, int faction) =>
        faction >= 0 && (faction == world.Player.Faction || world.Players.Of(faction) is not null);

    /// <summary>
    /// Every faction a human plays: the host's and each clan's.
    /// </summary>
    public static IEnumerable<int> All(World world)
    {
        if (world.Player.Faction >= 0) yield return world.Player.Faction;
        foreach (var played in world.Players.Factions)
            if (played.Index >= 0 && played.Index != world.Player.Faction) yield return played.Index;
    }

    /// <summary>
    /// The played faction of a character (its own, else -1 for a character no human plays).
    /// </summary>
    public static int FactionOf(World world, CharacterId character) =>
        world.Characters.TryResolveNext(character, out int slot) && world.Characters.Cold(slot) is { } c && Faction(world, c.Faction) ? c.Faction : -1;

    /// <summary>
    /// The played faction of a character, else the host's: the faction an overseer, capturer or other worker acts for.
    /// </summary>
    public static int Of(World world, CharacterId character) => FactionOf(world, character) is >= 0 and var f ? f : world.Player.Faction;

    /// <summary>
    /// The played faction of whichever of two characters a human plays (the first one's when both are), else -1: the player's side of a
    /// conversation.
    /// </summary>
    public static int SideOf(World world, CharacterId a, CharacterId b) => FactionOf(world, a) is >= 0 and var f ? f : FactionOf(world, b);

    /// <summary>
    /// The money of a played faction.
    /// </summary>
    public static long Money(World world, int faction) =>
        world.Players.Of(faction) is { } played ? played.Money : faction == world.Player.Faction ? world.Player.Money : 0;

    /// <summary>
    /// Pays <paramref name="cats"/> to a played faction (a negative amount takes them); nothing for a faction no human plays.
    /// </summary>
    public static void Pay(World world, int faction, long cats)
    {
        if (world.Players.Of(faction) is { } played) played.Money += cats;
        else if (faction >= 0 && faction == world.Player.Faction) world.Player.Money += cats;
    }
}
