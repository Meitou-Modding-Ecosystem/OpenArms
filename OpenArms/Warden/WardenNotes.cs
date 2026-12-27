using System.Runtime.CompilerServices;
using Meitou.Simulation;

namespace OpenArms.Warden;

/// <summary>
/// The prisoners sold or turned in since <see cref="WardenSystem"/> last took them: the sale and the jail add one as they hand a prisoner over,
/// wherever they run, and the system credits them.
/// </summary>
public static class WardenNotes
{
    /// <summary>
    /// The notes not yet taken, per world.
    /// </summary>
    static readonly ConditionalWeakTable<World, List<(int Holder, int Faction, double Points)>> Pending = [];

    /// <summary>
    /// Notes that <paramref name="holder"/> handed over a prisoner of <paramref name="faction"/> worth <paramref name="points"/>; nothing for no
    /// faction, a played prisoner or no points.
    /// </summary>
    public static void Add(World world, int holder, int faction, double points)
    {
        if (holder < 0 || faction < 0 || points <= 0 || Played.Faction(world, faction)) return;

        var list = Pending.GetOrCreateValue(world);
        lock (list) list.Add((holder, faction, points));
    }

    /// <summary>
    /// Notes the hand-over of <paramref name="prisoner"/> by <paramref name="holder"/>, its faction and points read now.
    /// </summary>
    public static void Add(World world, int holder, CharacterCold prisoner) =>
        Add(world, holder, prisoner.Faction, Strength.CharacterScore.Value(prisoner));

    /// <summary>
    /// The notes made in <paramref name="world"/> since the last take, oldest first; they are forgotten here.
    /// </summary>
    public static List<(int Holder, int Faction, double Points)> Take(World world)
    {
        if (!Pending.TryGetValue(world, out var list)) return [];

        lock (list)
        {
            var taken = list.ToList();
            list.Clear();
            return taken;
        }
    }
}
