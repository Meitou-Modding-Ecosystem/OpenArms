using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Slavery;

/// <summary>
/// Feeds the <see cref="SlaveLedger"/> from the world (docs/open-arms.md "Slavery") and saves it. Every quarter game hour it looks for the slaves
/// the player is involved with: player characters of slave state 1 or 2 (the player enslaved) and characters of those states whose owner is the
/// player's faction (the player's slaves). Each gets its lasting id the first time, so the ledger follows it across saves.
/// </summary>
public sealed class SlaverySystem(SlaveLedger ledger) : ITickSystem, IModSaveData
{
    /// <summary>
    /// Game hours between looks.
    /// </summary>
    public const double LookHours = 0.25;

    /// <summary>
    /// The game hour of the last look; minus infinity before the first.
    /// </summary>
    double _lastLook = double.NegativeInfinity;

    /// <summary>
    /// The ledger's rows as text after the last look, for the F10 row (which must not touch the world).
    /// </summary>
    public IReadOnlyList<string> Report { get; private set; } = [];

    /// <summary>
    /// Looks every <see cref="LookHours"/>.
    /// </summary>
    public void SlowWorld(World world)
    {
        if (world.GameHours - _lastLook < LookHours) return;

        _lastLook = world.GameHours;
        ledger.Step(world.GameHours, Seen(world));
        Report = Rows(world);
    }

    public void Write(Stream stream) => ledger.Write(stream);

    public void Read(Stream stream) => ledger.Read(stream);

    /// <summary>
    /// The slaves the player is involved with, alive in the world now.
    /// </summary>
    static List<SlaveSeen> Seen(World world)
    {
        var table = world.Characters;
        var seen = new List<SlaveSeen>();
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { Medical.Dead: false } c) continue;
            if (BondOf(world, c) is not { } bond) continue;

            var id = world.LastingIds.GetOrGive(table.IdOf(s));
            seen.Add(new SlaveSeen(id.Value, bond, c.SlaveState == EscapingState));
        }
        return seen;
    }

    /// <summary>
    /// The game's slave states: 1 slave, 2 escaping.
    /// </summary>
    const byte SlaveStateValue = 1, EscapingState = 2;

    /// <summary>
    /// The player's side for an enslaved character, or null when the player has no part in it.
    /// </summary>
    static Bond? BondOf(World world, CharacterCold c)
    {
        if (c.SlaveState is not (SlaveStateValue or EscapingState)) return null;
        if (c.IsPlayer) return Bond.PlayerIsSlave;

        return c.SlaveOwner >= 0 && c.SlaveOwner == world.Player.Faction ? Bond.OwnedByPlayer : null;
    }

    /// <summary>
    /// One line per slave: its name, side and numbers.
    /// </summary>
    IReadOnlyList<string> Rows(World world) => [.. ledger.Records.Select(r =>
    {
        var who = world.LastingIds.Find(new LastingId(r.Key));
        string name = world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Cold(slot)?.Name ?? "?" : "?";
        var v = r.Value;
        return $"{name}: {v.Bond}, {v.Hours:0} h, obedience {v.Obedience:0}, hope {v.Hope:0}, escapes {v.Escapes}";
    })];
}
